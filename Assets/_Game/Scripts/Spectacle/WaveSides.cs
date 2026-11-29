using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Combat;
using GlorifiedBody.Destruction;

namespace GlorifiedBody.Spectacle
{
    /// <summary>
    /// mk_warspite as a pressure wave, to the sides (Bruno, 2026-11-25, item 5: "it'll cause objects on either side of the
    /// blast up to a radius to be damaged and be shaken out of place"). The wave of 2026-11-15 pushes what is in its 0.75 m
    /// corridor. This adds, out to SideRadius on both sides of her line, from her to the end of the wave:
    /// - every intact breakable takes damage, SideDamage at the line down to a third at the edge (tables, chairs, carts,
    ///   plaster patches, the lamps up to the ceiling);
    /// - every movable thing (a crate, a box, a piece of debris, a thing on a table, a dead body) is thrown away from the
    ///   line, slower farther out;
    /// - every imported prop that stands (a heavy one with no body) is shaken out of place: it jolts and ends a few
    ///   centimetres away from the line, turned a few degrees;
    /// - the walls and columns beside the line are scoured (WallDamage), and dust runs out along the floor.
    /// The living are not pushed (the blast is for the target, the rule of 2026-11-15). Numbers PROPOSED.
    /// </summary>
    public static class WaveSides
    {
        public const float SideRadius = 2.5f;      // m to each side of her line
        public const float SideDamage = 45f;        // at the line, at a full circle; half at a part charge
        public const float SideTop = 3.4f;          // m over her feet: up to the ceiling lamps
        public const float ShakeMin = 0.04f, ShakeMax = 0.16f; // m a standing prop moves
        public const float ShakeTurn = 7f;          // degrees at most

        public static int Damaged { get; private set; }
        public static int Thrown { get; private set; }
        public static int Shaken { get; private set; }
        public static int Scoured { get; private set; }
        // A mark lands at once or in a later frame (WallDamage.HitSoon, round 547): it counts when it lands.
        private static readonly System.Action<int> CountScour = stage => { if (stage >= 0) Scoured++; };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Damaged = Thrown = Shaken = Scoured = 0;

        /// <summary>The side wave from "from" along dir for length metres. speed: the corridor's push speed. Returns the things moved.</summary>
        /// <summary>The tests (round 519): when set, each side wave keeps the time of its parts in LastParts.</summary>
        public static bool TimeParts;
        public static string LastParts { get; private set; } = "";

        public static int Apply(Vector3 from, Vector3 dir, float length, float floorY, float speed, float charge, GameObject target)
            => Apply(from, dir, length, floorY, speed, charge, target, SideRadius);

        /// <summary>The side wave out to radius metres on each side (an agent's wave is wider than hers: round 445, AgentPower).</summary>
        public static int Apply(Vector3 from, Vector3 dir, float length, float floorY, float speed, float charge, GameObject target, float radius)
        {
            if (!SpectacleFx.Enabled || length < 0.5f) return 0;
            Vector3 to = from + dir * length;
            float damage = SideDamage * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(charge));
            int moved = 0;

            // Where a point sits: its distance along the line and to the side; false: out of the side wave.
            bool Place(Vector3 at, out float along, out Vector3 aside)
            {
                Vector3 rel = Vector3.ProjectOnPlane(at - from, Vector3.up);
                along = Vector3.Dot(rel, dir);
                aside = rel - dir * along;
                return along >= 0.2f && along <= length + 0.6f && aside.magnitude <= radius && at.y >= floorY - 0.3f && at.y <= floorY + SideTop;
            }
            float Fall(Vector3 aside) => Mathf.Lerp(1f, 0.33f, Mathf.Clamp01(aside.magnitude / radius));
            Vector3 Out(Vector3 aside) => aside.sqrMagnitude > 0.0004f ? aside.normalized : Vector3.Cross(Vector3.up, dir).normalized * (Random.value < 0.5f ? 1f : -1f);

            System.Diagnostics.Stopwatch lap = TimeParts ? System.Diagnostics.Stopwatch.StartNew() : null;
            int damaged0 = Damaged, broken0 = Breakable.TotalBroken;
            double tDamage = 0, tThrow = 0, tShake = 0;
            // 1. The breakables: damage. The cover where the wave ended took its own hit (the old rule).
            foreach (Breakable b in new List<Breakable>(Breakable.All))
            {
                if (b == null || b.IsBroken) continue;
                Vector3 near = b.Bounds.ClosestPoint(new Vector3(b.Bounds.center.x, Mathf.Clamp(floorY + 1.2f, b.Bounds.min.y, b.Bounds.max.y), b.Bounds.center.z));
                Vector3 closest = b.Bounds.ClosestPoint(ClosestOnLine(b.Bounds.center, from, to));
                if (Vector3.Distance(b.Bounds.ClosestPoint(to), to) < 0.35f) continue;
                if (!Place(closest, out _, out Vector3 aside) && !Place(near, out _, out aside)) continue;
                float f = Fall(aside);
                b.Damage(damage * f, DamageType.PsychicBlast, closest, (Out(aside) + dir * 0.5f).normalized);
                Damaged++;
            }

            if (lap != null) { tDamage = lap.Elapsed.TotalMilliseconds; lap.Restart(); }
            int broken1 = Breakable.TotalBroken;
            // 2. Movable things: thrown away from the line. The corridor (0.75 m) is the old wave's.
            Vector3 centre = from + dir * (length * 0.5f);
            centre.y = floorY + SideTop * 0.5f;
            var half = new Vector3(radius, SideTop * 0.5f, length * 0.5f + 0.6f);
            var done = new HashSet<Rigidbody>();
            foreach (Collider c in Physics.OverlapBox(centre, half, Quaternion.LookRotation(dir), ~LayerMask.GetMask("Player"), QueryTriggerInteraction.Ignore))
            {
                Rigidbody body = c.attachedRigidbody;
                if (body == null || body.isKinematic || !done.Add(body)) continue;
                if (target != null && c.transform.IsChildOf(target.transform)) continue;
                GlorifiedBody.Core.Health health = c.GetComponentInParent<GlorifiedBody.Core.Health>();
                if (health != null && !health.IsDead) continue; // the living: the blast is for the target
                if (c.GetComponentInParent<Greeble>() != null) continue;
                if (!Place(c.bounds.center, out _, out Vector3 aside) || aside.magnitude < 0.75f && health == null) continue;
                float f = Fall(aside);
                body.WakeUp();
                body.linearVelocity += (Out(aside) * 0.85f + dir * 0.45f + Vector3.up * 0.35f).normalized * speed * 0.75f * f;
                body.angularVelocity += Random.insideUnitSphere * speed * f;
                Thrown++;
                moved++;
            }
            foreach (Greeble g in new List<Greeble>(Greeble.All))
            {
                if (g == null || g.Moving) continue;
                if (!Place(g.transform.position, out _, out Vector3 aside) || aside.magnitude < 0.75f) continue;
                g.Disturb(g.transform.position - Out(aside) * 0.5f, speed * 0.6f * Fall(aside));
                Thrown++;
                moved++;
            }

            if (lap != null) { tThrow = lap.Elapsed.TotalMilliseconds; lap.Restart(); }
            // 3. The standing imported props: shaken out of place.
            foreach (Breakable b in PropBreakables.Made)
            {
                if (b == null || b.IsBroken || !b.isActiveAndEnabled || b is PropShatter) continue; // a movable prop is thrown above
                Vector3 closest = b.Bounds.ClosestPoint(ClosestOnLine(b.Bounds.center, from, to));
                if (!Place(closest, out _, out Vector3 aside)) continue;
                if (!PropShake.Shake(b.transform, Out(aside) * Mathf.Lerp(ShakeMax, ShakeMin, aside.magnitude / radius), Random.Range(-ShakeTurn, ShakeTurn) * Fall(aside))) continue;
                Shaken++;
                moved++;
            }

            if (lap != null) { tShake = lap.Elapsed.TotalMilliseconds; lap.Restart(); }
            int scoured0 = Scoured;
            double pock0 = WallDamage.PockMs, chunk0 = WallDamage.ChunkMs, tear0 = WallDamage.TearMs, over0 = Attachments.OverlapMs, index0 = Attachments.IndexMs;
            // 4. The walls and the columns beside the line: scoured. Dust runs out along the floor.
            for (float k = 0.6f; k <= length; k += 0.9f)
            {
                Vector3 p = from + dir * k;
                p.y = floorY + Random.Range(0.8f, 1.8f);
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                foreach (Vector3 ray in new[] { side, -side, (side + dir).normalized, (-side + dir).normalized, dir })
                {
                    // Straight on, only to the next step: a column on the line is hit once on its face, not from far back.
                    float reach = ray == dir ? 0.95f : radius;
                    if (!Physics.Raycast(p, ray, out RaycastHit h, reach, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) continue;
                    WallDamage.HitSoon(h.collider, h.point, h.normal, Mathf.RoundToInt(Mathf.Lerp(4f, 2f, h.distance / radius)), CountScour);
                }
                SpectacleRig rig = SpectacleRig.Get();
                Vector3 floor = new Vector3(p.x, floorY + 0.15f, p.z);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 o = (side * (i % 2 == 0 ? 1f : -1f) + dir * 0.4f).normalized;
                    SpectacleRig.Emit(rig.Dust, floor, o * Random.Range(3f, 6f), Random.Range(0.3f, 0.6f), Random.Range(1.2f, 2.4f), new Color(0.95f, 0.93f, 0.88f, 0.6f), Random.Range(0f, 360f));
                }
            }
            SpectacleFx.Haze(to + Vector3.up * 0.5f, 1.4f);
            if (lap != null)
                LastParts = $"damage {tDamage:0.0} ({Damaged - damaged0} props, {broken1 - broken0} broken, of {Breakable.All.Count}), throw {tThrow:0.0}, shake {tShake:0.0}, scour {lap.Elapsed.TotalMilliseconds:0.0} ({Scoured - scoured0} marks now, {WallDamage.Queued} later, {length:0.0} m: pocks {WallDamage.PockMs - pock0:0.0}, chunks {WallDamage.ChunkMs - chunk0:0.0}, tears {WallDamage.TearMs - tear0:0.0} of which overlaps {Attachments.OverlapMs - over0:0.0}, index {(Attachments.IndexMs != index0 ? Attachments.IndexMs : 0):0.0} of {Attachments.Indexed} things, {Attachments.Moving} can move)";
            return moved;
        }

        private static Vector3 ClosestOnLine(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return a + ab * t;
        }
    }

    /// <summary>A standing prop jolts for a quarter of a second and ends moved (WaveSides).</summary>
    public sealed class PropShake : MonoBehaviour
    {
        public const float Seconds = 0.28f;
        public Vector3 TotalMove { get; private set; }

        /// <summary>False: a static-batched model would not show the move, so it stays (StaticBatched counts it).</summary>
        public static bool Shake(Transform prop, Vector3 move, float turnDeg)
        {
            foreach (MeshRenderer r in prop.GetComponentsInChildren<MeshRenderer>())
                if (r.isPartOfStaticBatch) { StaticBatched++; return false; }
            PropShake s = prop.GetComponent<PropShake>() ?? prop.gameObject.AddComponent<PropShake>();
            s.StopAllCoroutines();
            s.StartCoroutine(s.Run(move, turnDeg));
            return true;
        }

        public static int StaticBatched { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => StaticBatched = 0;

        private IEnumerator Run(Vector3 move, float turnDeg)
        {
            Vector3 start = transform.position;
            Quaternion turn0 = transform.rotation;
            Vector3 end = start + new Vector3(move.x, 0f, move.z);
            Quaternion turn1 = Quaternion.Euler(0f, turnDeg, 0f) * turn0;
            float t = 0f;
            while (t < Seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / Seconds);
                float jitter = (1f - k) * 0.025f;
                transform.SetPositionAndRotation(Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, k)) + Random.insideUnitSphere * jitter,
                    Quaternion.Slerp(turn0, turn1, k) * Quaternion.Euler(Random.insideUnitSphere * 6f * (1f - k)));
                yield return null;
            }
            transform.SetPositionAndRotation(end, turn1);
            TotalMove += end - start;
        }
    }
}
