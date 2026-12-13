using System;
using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// One arm of a humanoid rig, with the frames of its T-pose: the elbow's hinge, the elbow's crease, the hand's fingers and
    /// palm (Bruno, 2026-12-13: "some animations of the soldier covering the civilian away have it twisted the extended arm in
    /// unnatural ways"). Measure reads the arm's joints against human limits (the pose audit); Reach puts the hand on a point
    /// inside those limits (the escort's free hand, CivilianEscort). The old free hand was a plain two-bone reach: the hand
    /// went to any point (straight back past the shoulder, across the back), the elbow took a fixed hint, the upper arm kept
    /// the clip's roll, so the elbow bent sideways off its hinge, and the hand kept the gun grip's turn.
    /// </summary>
    public sealed class HumanArm
    {
        // ── The human limits (degrees), PROPOSED (2026-12-13, from the usual joint ranges) ──
        public const float MinBend = -5f;        // the elbow bends one way: no more than this past straight
        public const float MaxBend = 150f;
        public const float MaxOffHinge = 20f;    // the forearm off the elbow's hinge plane (a hinge has none; the carry angle is ~15)
        public const float MaxForearmRoll = 95f; // the hand's roll about the forearm from the T-pose's (palm down = mid-prone)
        public const float MaxShoulderTwist = 100f; // the upper arm's roll about its line, from the hanging arm's swing
        public const float MaxBack = 60f;        // the upper arm behind the chest's plane
        public const float MaxAcrossBack = 0.3f; // the upper arm toward the body's middle while behind it (of its length)
        public const float MaxWristBend = 75f;

        // ── The reach's own limits: inside the human ones, PROPOSED ──
        public const float ReachBack = 45f;      // the hand's line from the shoulder behind the chest's plane at most
        public const float ReachRise = 15f;      // the hand's line above the shoulder's level at most, behind the chest's plane
        public const float ReachMost = 0.96f, ReachLeast = 0.45f; // of the arm's length from the shoulder
        public const float InwardTurn = 25f;     // the upper arm's inward roll of the reach (the elbow out to the side)
        public const float HandBendMost = 40f;   // the wrist's bend of the reach
        public const float HandRollMost = 80f;   // the hand's roll of the reach

        public readonly bool left;
        public readonly Transform upper, lower, hand, knuckle, hips, neck, otherUpper;
        private readonly Vector3 axisU, creaseU, hingeU, axisL, fingersH, palmH, palmL;
        private readonly Quaternion lowerRest;

        private HumanArm(bool left, Transform upper, Transform lower, Transform hand, Transform knuckle, Transform hips, Transform neck, Transform otherUpper,
            Vector3 creaseU, Vector3 fingersH, Vector3 palmH, Quaternion lowerRest, Quaternion handRest)
        {
            this.left = left; this.upper = upper; this.lower = lower; this.hand = hand; this.knuckle = knuckle; this.hips = hips; this.neck = neck; this.otherUpper = otherUpper;
            axisU = lower.localPosition.normalized;
            axisL = hand.localPosition.normalized;
            this.creaseU = Vector3.ProjectOnPlane(creaseU, axisU).normalized;
            hingeU = Vector3.Cross(axisU, this.creaseU).normalized;
            this.fingersH = fingersH;
            this.palmH = palmH;
            this.lowerRest = lowerRest;
            palmL = handRest * palmH; // the palm in the forearm's space with the wrist and the forearm at their middle
        }

        /// <summary>Why the last Of gave null, or the frames it found (the test's log).</summary>
        public static string Why = "";

        /// <summary>
        /// The arm with its joint frames, or null (no human avatar, or a bone missing). The frames come from Unity's own muscle
        /// space (HumanPoseHandler): the elbow's crease is the side the forearm goes to when the Forearm Stretch muscle bends
        /// it, the palm the side the fingers go to when the Hand Down-Up muscle bends the wrist, the forearm's rest its turn
        /// at the stretch with no forearm twist. The pose of the figure is put back at once.
        /// </summary>
        public static HumanArm Of(Animator a, bool left)
        {
            if (a == null || a.avatar == null || !a.isHuman) { Why = "no human avatar"; return null; }
            Transform u = a.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform l = a.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform h = a.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform k = a.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            Transform o = a.GetBoneTransform(left ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            Transform hips = a.GetBoneTransform(HumanBodyBones.Hips);
            Transform neck = a.GetBoneTransform(HumanBodyBones.Neck);
            if (neck == null) neck = a.GetBoneTransform(HumanBodyBones.Head);
            if (k != null && k.parent != h) k = null;
            if (u == null || l == null || h == null || o == null || hips == null || neck == null || l.parent != u || h.parent != l)
            {
                Why = $"bones: upper {u != null}, lower {l != null} (child {l != null && l.parent == u}), hand {h != null} (child {h != null && h.parent == l}), other {o != null}, hips {hips != null}, neck {neck != null}";
                return null;
            }
            if (k == null && h.childCount == 0) { Why = "no finger bone under the hand"; return null; }
            string side = left ? "Left " : "Right ";
            int stretch = Array.IndexOf(HumanTrait.MuscleName, side + "Forearm Stretch");
            int wrist = Array.IndexOf(HumanTrait.MuscleName, side + "Hand Down-Up");
            if (stretch < 0 || wrist < 0) { Why = "no forearm or hand muscle"; return null; }
            Transform[] all = a.transform.GetComponentsInChildren<Transform>(true);
            var keepR = new Quaternion[all.Length];
            var keepP = new Vector3[all.Length];
            for (int i = 0; i < all.Length; i++) { keepR[i] = all[i].localRotation; keepP[i] = all[i].localPosition; }
            Vector3 crease, palm, fingersH;
            Quaternion lowerRest, handRest;
            float upDot, palmDot;
            try
            {
                var handler = new HumanPoseHandler(a.avatar, a.transform);
                var pose = new HumanPose();
                handler.GetHumanPose(ref pose);
                int n = pose.muscles.Length;
                void Set(int muscle, float value)
                {
                    pose.muscles = new float[n];
                    if (muscle >= 0) pose.muscles[muscle] = value;
                    handler.SetHumanPose(ref pose);
                }
                Vector3 Fore() => u.InverseTransformDirection(h.position - l.position).normalized;
                Vector3 Fingers() => l.InverseTransformDirection((k != null ? k.position : h.position + h.rotation * h.GetChild(0).localPosition) - h.position).normalized;
                Set(stretch, 1f);
                Vector3 straight = Fore();
                lowerRest = l.localRotation;
                Set(stretch, -1f);
                Vector3 bent = Fore();
                crease = bent - straight;
                Set(-1, 0f);
                // The crease of the zero pose (arms out to the sides) faces ahead, the palm down: the muscles' signs do not matter.
                upDot = Vector3.Dot(u.TransformDirection(crease), a.transform.forward);
                if (upDot < 0f) crease = -crease;
                handRest = h.localRotation;
                fingersH = k != null ? k.localPosition.normalized : h.GetChild(0).localPosition.normalized;
                Set(wrist, -1f);
                Vector3 down = Fingers();
                Set(wrist, 1f);
                Vector3 upF = Fingers();
                Set(-1, 0f);
                palm = Quaternion.Inverse(handRest) * (down - upF);
                palm = Vector3.ProjectOnPlane(palm, fingersH).normalized;
                palmDot = Vector3.Dot(h.rotation * palm, -a.transform.up);
                if (palmDot < 0f) palm = -palm;
            }
            finally
            {
                for (int i = 0; i < all.Length; i++) { all[i].localRotation = keepR[i]; all[i].localPosition = keepP[i]; }
            }
            if (crease.sqrMagnitude < 1e-6f || palm.sqrMagnitude < 0.5f) { Why = $"frames: crease {crease}, palm {palm}"; return null; }
            Why = $"frames: crease {crease.normalized} (ahead {Mathf.Abs(upDot):0.00}), palm {palm} (down {Mathf.Abs(palmDot):0.00}), fingers {fingersH}, knuckle {k != null}";
            return new HumanArm(left, u, l, h, k, hips, neck, o, crease, fingersH, palm, lowerRest, handRest);
        }

        /// <summary>The frame of the chest now: right (from this arm's shoulder to the other's, for the left arm), up, forward.</summary>
        public void Torso(out Vector3 right, out Vector3 up, out Vector3 forward)
        {
            up = (neck.position - hips.position).normalized;
            right = (left ? otherUpper.position - upper.position : upper.position - otherUpper.position);
            right = Vector3.ProjectOnPlane(right, up).normalized;
            forward = Vector3.Cross(right, up);
        }

        /// <summary>The arm's length: shoulder to elbow to wrist, metres.</summary>
        public float Length => Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);

        // ── The measure ────────────────────────────────────────────────

        public struct Pose
        {
            public float bend, offHinge, forearmRoll, handRoll, shoulderTwist, back, acrossBack, wristBend;

            /// <summary>The sum of the excess over the limits, degrees (0: inside every limit).</summary>
            public float Excess =>
                Mathf.Max(0f, MinBend - bend) + Mathf.Max(0f, bend - MaxBend) + Mathf.Max(0f, offHinge - MaxOffHinge)
                + Mathf.Max(0f, Mathf.Abs(forearmRoll) - MaxForearmRoll) + Mathf.Max(0f, Mathf.Abs(shoulderTwist) - MaxShoulderTwist)
                + Mathf.Max(0f, back - MaxBack) + Mathf.Max(0f, acrossBack - MaxAcrossBack) * 100f + Mathf.Max(0f, wristBend - MaxWristBend);

            public string Faults()
            {
                var f = new List<string>();
                if (bend < MinBend) f.Add($"elbow bent backward {-bend:0}");
                if (bend > MaxBend) f.Add($"elbow over-bent {bend:0}");
                if (offHinge > MaxOffHinge) f.Add($"elbow off its hinge {offHinge:0}");
                if (Mathf.Abs(forearmRoll) > MaxForearmRoll) f.Add($"forearm roll {forearmRoll:0}");
                if (Mathf.Abs(shoulderTwist) > MaxShoulderTwist) f.Add($"shoulder twist {shoulderTwist:0}");
                if (back > MaxBack) f.Add($"upper arm {back:0} behind the chest");
                if (acrossBack > MaxAcrossBack) f.Add($"upper arm across the back {acrossBack:0.00}");
                if (wristBend > MaxWristBend) f.Add($"wrist bend {wristBend:0}");
                return string.Join(", ", f);
            }

            public override string ToString() =>
                $"bend {bend:0} offHinge {offHinge:0} forearmRoll {forearmRoll:0} (hand {handRoll:0}) shoulderTwist {shoulderTwist:0} back {back:0} acrossBack {acrossBack:0.00} wrist {wristBend:0}";
        }

        /// <summary>The arm's joints now, against the human limits.</summary>
        public Pose Measure()
        {
            Torso(out Vector3 right, out Vector3 up, out Vector3 forward);
            Vector3 upperDir = (lower.position - upper.position).normalized, foreDir = (hand.position - lower.position).normalized;
            Vector3 hinge = (upper.rotation * hingeU).normalized;
            var p = new Pose();
            p.bend = Vector3.SignedAngle(upperDir, Vector3.ProjectOnPlane(foreDir, hinge), hinge);
            p.offHinge = p.bend > 20f ? Mathf.Abs(Mathf.Asin(Mathf.Clamp(Vector3.Dot(foreDir, hinge), -1f, 1f)) * Mathf.Rad2Deg) : 0f;
            p.forearmRoll = Roll(ZeroRollForearm(foreDir), foreDir);
            p.handRoll = Roll(lower.rotation, foreDir);
            p.shoulderTwist = ShoulderTwist(upperDir, upper.rotation * creaseU, up, forward);
            p.back = Mathf.Asin(Mathf.Clamp(Vector3.Dot(upperDir, -forward), -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 inward = left ? right : -right;
            p.acrossBack = p.back > 15f ? Mathf.Max(0f, Vector3.Dot(upperDir, inward)) : 0f;
            Vector3 fingers = knuckle != null ? knuckle.position - hand.position : hand.rotation * fingersH;
            p.wristBend = Vector3.Angle(foreDir, fingers);
            return p;
        }

        /// <summary>
        /// The upper arm's roll about its own line, degrees: its crease against the crease of a hanging arm (crease ahead)
        /// swung the shortest way to the arm's line. Positive: inward (the crease toward the body).
        /// </summary>
        private float ShoulderTwist(Vector3 upperDir, Vector3 crease, Vector3 up, Vector3 forward)
        {
            Vector3 reference = Reference(upperDir, up, forward);
            float a = Vector3.SignedAngle(reference, Vector3.ProjectOnPlane(crease, upperDir), upperDir);
            return left ? -a : a;
        }

        private static Vector3 Reference(Vector3 upperDir, Vector3 up, Vector3 forward)
        {
            Vector3 r = Quaternion.FromToRotation(-up, upperDir) * forward;
            return Vector3.ProjectOnPlane(r, upperDir).normalized;
        }

        private const int ElbowSteps = 24;
        private float elbowAngle; // the last frame's place of the elbow on its circle, degrees

        /// <summary>The crease of an upper arm on this line: the bend's own plane, or (an arm nearly straight) the hanging arm's swung and rolled InwardTurn.</summary>
        private Vector3 CreaseOf(Vector3 upperDir, Vector3 foreDir, bool bent, Vector3 up, Vector3 forward)
        {
            if (bent)
            {
                Vector3 c = Vector3.ProjectOnPlane(foreDir, upperDir);
                if (c.sqrMagnitude > 1e-6f) return c.normalized;
            }
            return Vector3.ProjectOnPlane(Quaternion.AngleAxis(left ? -InwardTurn : InwardTurn, upperDir) * Reference(upperDir, up, forward), upperDir).normalized;
        }

        /// <summary>The cost of an elbow place: large outside the limits (with a margin), then a high elbow and the upper arm's roll.</summary>
        private float ElbowCost(Vector3 elbow, Vector3 s, Vector3 wrist, bool bent, Vector3 up, Vector3 forward, Vector3 outward, Vector3 off)
        {
            Vector3 upperDir = (elbow - s).normalized, foreDir = (wrist - elbow).normalized;
            float back = Mathf.Asin(Mathf.Clamp(Vector3.Dot(upperDir, -forward), -1f, 1f)) * Mathf.Rad2Deg;
            float across = back > 10f ? Mathf.Max(0f, Vector3.Dot(upperDir, -outward)) : 0f;
            float twist = ShoulderTwist(upperDir, CreaseOf(upperDir, foreDir, bent, up, forward), up, forward);
            float cost = 10f * Mathf.Max(0f, back - (MaxBack - 10f)) + 1000f * Mathf.Max(0f, across - (MaxAcrossBack - 0.1f))
                + 5f * Mathf.Max(0f, Mathf.Abs(twist) - (MaxShoulderTwist - 25f));
            cost += 30f * Mathf.Max(0f, Vector3.Dot(off, up)) + 0.1f * Mathf.Abs(twist - InwardTurn);
            return cost;
        }

        /// <summary>The forearm's turn with no roll: its rest under the upper arm, bent about the elbow's hinge to the line.</summary>
        private Quaternion ZeroRollForearm(Vector3 foreDir)
        {
            Quaternion rest = upper.rotation * lowerRest;
            return Quaternion.FromToRotation(rest * axisL, foreDir) * rest;
        }

        /// <summary>The hand's roll about the forearm's line against the palm of a forearm turned as this one, degrees.</summary>
        private float Roll(Quaternion forearm, Vector3 foreDir) => left ? -RawRoll(forearm, foreDir) : RawRoll(forearm, foreDir);

        private float RawRoll(Quaternion forearm, Vector3 foreDir)
        {
            Vector3 zero = Vector3.ProjectOnPlane(forearm * palmL, foreDir), now = Vector3.ProjectOnPlane(hand.rotation * palmH, foreDir);
            if (zero.sqrMagnitude < 1e-6f || now.sqrMagnitude < 1e-6f) return 0f;
            return Vector3.SignedAngle(zero, now, foreDir);
        }

        // ── The reach ──────────────────────────────────────────────────

        /// <summary>
        /// The point the hand can reach inside the limits: the line from the shoulder at most ReachBack behind the chest's plane,
        /// never across the back, never over the shoulder's level behind it, between ReachLeast and ReachMost of the arm.
        /// </summary>
        public Vector3 Limit(Vector3 target)
        {
            Torso(out Vector3 right, out Vector3 up, out Vector3 forward);
            Vector3 outward = left ? -right : right;
            Vector3 d = target - upper.position;
            float length = Length, distance = d.magnitude;
            Vector3 n = distance > 1e-4f ? d / distance : -up;
            float o = Vector3.Dot(n, outward), b = -Vector3.Dot(n, forward), u = Vector3.Dot(n, up);
            if (b > 0f)
            {
                // Behind the chest's plane: across the back less and less (none from about 4 degrees behind), the line at most
                // ReachBack behind the plane and at most ReachRise over the shoulder's level. A line straight back goes down.
                o = Mathf.Max(o, -Mathf.Max(0f, 0.2f - 3f * b));
                float side = Mathf.Sqrt(o * o + u * u);
                if (side < 0.2f) { u = -Mathf.Sqrt(Mathf.Max(0f, 0.04f - o * o)); side = 0.2f; }
                b = Mathf.Min(b, Mathf.Tan(ReachBack * Mathf.Deg2Rad) * side);
                u = Mathf.Min(u, Mathf.Tan(ReachRise * Mathf.Deg2Rad) * Mathf.Sqrt(o * o + b * b));
            }
            d = (outward * o - forward * b + up * u).normalized * Mathf.Clamp(distance, length * ReachLeast, length * ReachMost);
            return upper.position + d;
        }

        /// <summary>
        /// Puts the wrist on the point (Limit it first): the elbow on its hinge, the upper arm rolled InwardTurn from the hanging
        /// arm's swing, the forearm straight off the elbow, the palm toward palmTo, the fingers along the forearm (the wrist
        /// bends at most HandBendMost, the hand rolls at most HandRollMost), the forearm takes half the hand's roll.
        /// </summary>
        public void Reach(Vector3 wrist, Vector3 palmTo)
        {
            Torso(out Vector3 right, out Vector3 up, out Vector3 forward);
            Vector3 s = upper.position;
            float l1 = Vector3.Distance(s, lower.position), l2 = Vector3.Distance(lower.position, hand.position);
            Vector3 toTarget = wrist - s;
            float d = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.001f);
            Vector3 dir = toTarget.normalized;
            float along = (l1 * l1 - l2 * l2 + d * d) / (2f * d), height = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            // The elbow lies on a circle about the shoulder-to-wrist line. Of 24 places on it, the one inside the limits that
            // keeps the elbow low, the upper arm's roll small and the place near the last frame's (no flips).
            Vector3 outward = left ? -right : right;
            Vector3 e1 = Vector3.ProjectOnPlane(-up, dir);
            if (e1.sqrMagnitude < 1e-4f) e1 = Vector3.ProjectOnPlane(outward, dir);
            e1.Normalize();
            Vector3 e2 = Vector3.Cross(dir, e1);
            Vector3 centre = s + dir * along, wristAt = s + dir * d;
            bool bent = height > 0.02f * (l1 + l2);
            for (int i = 0; i < ElbowSteps; i++)
            {
                float angle = i * 360f / ElbowSteps;
                Vector3 off = Mathf.Cos(angle * Mathf.Deg2Rad) * e1 + Mathf.Sin(angle * Mathf.Deg2Rad) * e2;
                costs[i] = ElbowCost(centre + off * height, s, wristAt, bent, up, forward, outward, off) + 0.02f * Mathf.Abs(Mathf.DeltaAngle(angle, elbowAngle));
                order[i] = i;
            }
            Array.Sort(costs, order);
            // The best places in turn, each measured on the bones: the first inside every limit stays (else the least outside).
            int best = order[0], posed = -1;
            float bestExcess = float.MaxValue;
            for (int k = 0; k < Tries; k++)
            {
                PoseAt(order[k], e1, e2, centre, height, s, wristAt, bent, up, forward, palmTo);
                posed = order[k];
                float excess = Measure().Excess;
                if (excess < bestExcess) { bestExcess = excess; best = order[k]; }
                if (excess <= 0f) break;
            }
            if (posed != best) PoseAt(best, e1, e2, centre, height, s, wristAt, bent, up, forward, palmTo);
            elbowAngle = best * 360f / ElbowSteps;
            LastExcess = bestExcess;
        }

        private const int Tries = 10;
        private readonly float[] costs = new float[ElbowSteps]; // no garbage each frame
        private readonly int[] order = new int[ElbowSteps];

        /// <summary>The excess over the limits of the last Reach (0: inside every limit).</summary>
        public float LastExcess { get; private set; }

        private void PoseAt(int step, Vector3 e1, Vector3 e2, Vector3 centre, float height, Vector3 s, Vector3 wristAt, bool bent, Vector3 up, Vector3 forward, Vector3 palmTo)
        {
            float angle = step * 360f / ElbowSteps;
            Vector3 elbow = centre + (Mathf.Cos(angle * Mathf.Deg2Rad) * e1 + Mathf.Sin(angle * Mathf.Deg2Rad) * e2) * height;
            Vector3 upperDir = (elbow - s).normalized;
            Vector3 foreDir = (wristAt - elbow).normalized;
            Vector3 crease = CreaseOf(upperDir, foreDir, bent, up, forward);
            // The upper arm: its rest axis on the line, its rest crease on the crease (no roll left from the clip).
            upper.rotation = Frame(upperDir, crease) * Quaternion.Inverse(Frame(axisU, creaseU));
            // The forearm: from its rest under the upper arm, turned about the hinge only.
            lower.rotation = ZeroRollForearm(foreDir);
            // The hand: the palm toward palmTo, the fingers along the forearm, inside the wrist's limits.
            Vector3 palm = Vector3.ProjectOnPlane(palmTo, foreDir);
            if (palm.sqrMagnitude < 1e-6f) palm = Vector3.ProjectOnPlane(-up, foreDir);
            Quaternion straight = Frame(foreDir, palm.normalized) * Quaternion.Inverse(Frame(fingersH, palmH));
            hand.rotation = straight;
            Vector3 fingers = Vector3.ProjectOnPlane(foreDir, palmTo.normalized);
            if (fingers.sqrMagnitude > 1e-6f)
            {
                float bendTo = Mathf.Min(Vector3.Angle(foreDir, fingers), HandBendMost);
                Vector3 axis = Vector3.Cross(foreDir, fingers).normalized;
                if (axis.sqrMagnitude > 0.5f) hand.rotation = Quaternion.AngleAxis(bendTo, axis) * straight;
            }
            // The hand's roll inside its limit, then the forearm bone takes half of it (the skin turns along the forearm, as
            // ArmTwist does for the gun hands), the hand kept where it is.
            float roll = RawRoll(lower.rotation, foreDir);
            float over = roll - Mathf.Clamp(roll, -HandRollMost, HandRollMost);
            if (Mathf.Abs(over) > 0.01f) hand.rotation = Quaternion.AngleAxis(-over, foreDir) * hand.rotation;
            Quaternion held = hand.rotation;
            lower.rotation = Quaternion.AngleAxis(RawRoll(lower.rotation, foreDir) * 0.5f, foreDir) * lower.rotation;
            hand.rotation = held;
        }

        /// <summary>
        /// Puts the wrist on the point with the elbow to the side elbowSide (a direction from the shoulder, as an IK hint) and the hand
        /// turned to handTurn: the upper arm rolled so the forearm bends on the elbow's hinge, the forearm with no roll of its own (ArmTwist
        /// spreads the hand's roll after). The two-hand pistol's support arm (EnemyGun.CupElbow, 2026-12-13): an IK reach keeps the clip's
        /// roll of the upper arm, so the forearm's twist went past its limit.
        /// </summary>
        public void PoseOnHinge(Vector3 wrist, Vector3 elbowSide, Quaternion handTurn)
        {
            Torso(out Vector3 right, out Vector3 up, out Vector3 forward);
            Vector3 s = upper.position;
            float l1 = Vector3.Distance(s, lower.position), l2 = Vector3.Distance(lower.position, hand.position);
            Vector3 toTarget = wrist - s;
            if (toTarget.sqrMagnitude < 1e-8f || l1 < 1e-4f || l2 < 1e-4f) return;
            float d = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.001f);
            Vector3 dir = toTarget.normalized;
            float along = (l1 * l1 - l2 * l2 + d * d) / (2f * d), height = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            Vector3 off = Vector3.ProjectOnPlane(elbowSide, dir);
            if (off.sqrMagnitude < 1e-6f) off = Vector3.ProjectOnPlane(-up, dir);
            Vector3 elbow = s + dir * along + off.normalized * height, wristAt = s + dir * d;
            Vector3 upperDir = (elbow - s).normalized, foreDir = (wristAt - elbow).normalized;
            Vector3 crease = CreaseOf(upperDir, foreDir, height > 0.02f * (l1 + l2), up, forward);
            upper.rotation = Frame(upperDir, crease) * Quaternion.Inverse(Frame(axisU, creaseU));
            lower.rotation = ZeroRollForearm(foreDir);
            hand.rotation = handTurn;
        }

        private static Quaternion Frame(Vector3 forward, Vector3 upward) => Quaternion.LookRotation(forward, upward);
    }
}
