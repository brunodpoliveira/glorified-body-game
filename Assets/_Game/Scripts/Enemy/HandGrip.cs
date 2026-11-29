using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// A fist round a held thing, for any Humanoid rig (Bruno, 2026-11-28: "neither the hose or the bottle are in their hands").
    /// The rigs of the classes have different hand-bone axes, so nothing here reads the hand frame. The directions come from
    /// the bone positions: the fingers (hand to the middle knuckle), the knuckle line (index knuckle to little knuckle) and the
    /// palm (their cross product, by the side of the hand). Orient turns the hand so the knuckle line and the palm face the
    /// given world directions. Curl closes the fingers and the thumb toward the palm. GripPoint is the centre of the fist,
    /// where the handle goes. Call it in LateUpdate, after the animation and the arm IK of the frame.
    /// </summary>
    public sealed class HandGrip
    {
        public readonly Transform Hand;
        private readonly Transform lower;

        /// <summary>The most the hand bends away from the line of the forearm, in degrees (Bruno, 2026-11-28: "it's wrists are
        /// fucked up, it turns at an unnatural angle"). The palm turns by the roll of the forearm, not by the wrist.</summary>
        public const float MaxWristBend = 30f, MaxForearmRoll = 100f;

        /// <summary>The angle between the fingers and the forearm now (the tests), in degrees.</summary>
        public float WristBend => lower != null ? Vector3.Angle(Hand.position - lower.position, FingerDir) : 0f;
        private readonly Transform indexK, middleK, littleK;
        private readonly Transform[][] fingers;
        private readonly Transform[] thumb;
        private readonly bool right;

        /// <summary>The radius of the held handle, in metres: the fist closes round it.</summary>
        public const float HandleRadius = 0.022f;

        private HandGrip(Animator a, bool right)
        {
            this.right = right;
            HumanBodyBones B(HumanBodyBones l, HumanBodyBones r) => right ? r : l;
            Hand = a.GetBoneTransform(B(HumanBodyBones.LeftHand, HumanBodyBones.RightHand));
            lower = a.GetBoneTransform(B(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm));
            indexK = a.GetBoneTransform(B(HumanBodyBones.LeftIndexProximal, HumanBodyBones.RightIndexProximal));
            middleK = a.GetBoneTransform(B(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal));
            littleK = a.GetBoneTransform(B(HumanBodyBones.LeftLittleProximal, HumanBodyBones.RightLittleProximal));
            fingers = new[]
            {
                Chain(a, B(HumanBodyBones.LeftIndexProximal, HumanBodyBones.RightIndexProximal), B(HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.RightIndexIntermediate), B(HumanBodyBones.LeftIndexDistal, HumanBodyBones.RightIndexDistal)),
                Chain(a, B(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal), B(HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.RightMiddleIntermediate), B(HumanBodyBones.LeftMiddleDistal, HumanBodyBones.RightMiddleDistal)),
                Chain(a, B(HumanBodyBones.LeftRingProximal, HumanBodyBones.RightRingProximal), B(HumanBodyBones.LeftRingIntermediate, HumanBodyBones.RightRingIntermediate), B(HumanBodyBones.LeftRingDistal, HumanBodyBones.RightRingDistal)),
                Chain(a, B(HumanBodyBones.LeftLittleProximal, HumanBodyBones.RightLittleProximal), B(HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.RightLittleIntermediate), B(HumanBodyBones.LeftLittleDistal, HumanBodyBones.RightLittleDistal)),
            };
            thumb = Chain(a, B(HumanBodyBones.LeftThumbProximal, HumanBodyBones.RightThumbProximal), B(HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.RightThumbIntermediate), B(HumanBodyBones.LeftThumbDistal, HumanBodyBones.RightThumbDistal));
        }

        private static Transform[] Chain(Animator a, HumanBodyBones p, HumanBodyBones m, HumanBodyBones d)
            => new[] { a.GetBoneTransform(p), a.GetBoneTransform(m), a.GetBoneTransform(d) };

        /// <summary>The fist of one hand, or null when the rig has no hand or no knuckles.</summary>
        public static HandGrip Of(Animator a, bool right)
        {
            if (a == null || !a.isHuman) return null;
            var g = new HandGrip(a, right);
            return g.Hand != null && g.indexK != null && g.middleK != null && g.littleK != null ? g : null;
        }

        /// <summary>From the tip bone of the middle finger to the fist centre (the tests): a closed fist is under 6 cm.</summary>
        public float FistGap => fingers[1][2] != null ? Vector3.Distance(fingers[1][2].position, GripPoint) : 0f;

        /// <summary>From the wrist to the middle knuckle.</summary>
        public Vector3 FingerDir => (middleK.position - Hand.position).normalized;

        /// <summary>From the index knuckle to the little knuckle.</summary>
        public Vector3 Knuckles => (littleK.position - indexK.position).normalized;

        /// <summary>
        /// Out of the palm. A right hand palm down with the fingers forward has the index on the left, so the knuckle line points
        /// right and fingers x knuckles points up: the palm is the other way. A left hand is the mirror.
        /// </summary>
        public Vector3 Palm
        {
            get
            {
                Vector3 n = Vector3.Cross(FingerDir, Knuckles).normalized;
                return right ? -n : n;
            }
        }

        /// <summary>The centre of the closed fist: under the middle knuckle, a handle's radius out of the palm.</summary>
        public Vector3 GripPoint => Vector3.Lerp(Hand.position, middleK.position, 0.85f) + Palm * (HandleRadius + 0.012f);

        /// <summary>
        /// Turns the hand toward a fist with the knuckle line along knuckles and the palm toward palm (world directions), as a
        /// real arm does it: first the forearm rolls about its own line (at most MaxForearmRoll) so the palm faces its side, then
        /// the hand bends at the wrist toward the knuckle line, at most MaxWristBend from the line of the forearm. The held thing
        /// fits itself to the fist after this (ExtinguisherHold, FiremanBrain).
        /// </summary>
        public void Orient(Vector3 knuckles, Vector3 palm)
        {
            knuckles.Normalize();
            if (lower != null)
            {
                Vector3 forearm = (Hand.position - lower.position).normalized;
                Vector3 now = Vector3.ProjectOnPlane(Palm, forearm), want = Vector3.ProjectOnPlane(palm, forearm);
                if (now.sqrMagnitude > 1e-6f && want.sqrMagnitude > 1e-6f)
                {
                    float roll = Mathf.Clamp(Vector3.SignedAngle(now, want, forearm), -MaxForearmRoll, MaxForearmRoll);
                    lower.rotation = Quaternion.AngleAxis(roll, forearm) * lower.rotation;
                }
            }
            Quaternion before = Hand.rotation;
            Hand.rotation = Quaternion.FromToRotation(Knuckles, knuckles) * Hand.rotation;
            Vector3 p0 = Vector3.ProjectOnPlane(Palm, knuckles), p1 = Vector3.ProjectOnPlane(palm, knuckles);
            if (p0.sqrMagnitude > 1e-6f && p1.sqrMagnitude > 1e-6f) Hand.rotation = Quaternion.FromToRotation(p0, p1) * Hand.rotation;
            if (lower == null) return;
            // The wrist limit: keep only the part of the turn that leaves the fingers within MaxWristBend of the forearm.
            float bend = WristBend;
            if (bend <= MaxWristBend) return;
            Quaternion full = Hand.rotation;
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 12; i++)
            {
                float mid = (lo + hi) * 0.5f;
                Hand.rotation = Quaternion.Slerp(before, full, mid);
                if (WristBend > MaxWristBend) hi = mid; else lo = mid;
            }
            Hand.rotation = Quaternion.Slerp(before, full, lo);
            if (WristBend > MaxWristBend)
            {
                // The clip itself bends the wrist too far: straighten the fingers onto the forearm line, then bend MaxWristBend.
                Vector3 forearm = (Hand.position - lower.position).normalized;
                Vector3 axis = Vector3.Cross(forearm, FingerDir);
                if (axis.sqrMagnitude > 1e-6f) Hand.rotation = Quaternion.AngleAxis(MaxWristBend - WristBend, axis.normalized) * Hand.rotation;
            }
        }

        private readonly System.Collections.Generic.Dictionary<int, float> bestTurns = new System.Collections.Generic.Dictionary<int, float>();
        private readonly System.Collections.Generic.Dictionary<int, float> nextSearch = new System.Collections.Generic.Dictionary<int, float>();
        private readonly System.Collections.Generic.Dictionary<int, float> lastError = new System.Collections.Generic.Dictionary<int, float>();

        /// <summary>
        /// Hold with the truest palm side (Bruno, 2026-11-28: "in each pose the hand that is incorrect differs"). The palm side is
        /// the one of 16 round the handle (from baseSide) where the fist lies best along the handle with a natural wrist. It is found
        /// once for each pose (key: the low ready, the aim, the spray) and kept, because the arm of the pose decides which side fits.
        /// </summary>
        /// <param name="sideWeight">How much the palm keeps to baseSide (degrees of error for each degree away from it). The nozzle
        /// fist chose the inverted side, the palm out (Bruno, 2026-11-28: "nozzle hand seems inverted"); the axe keeps 0.</param>
        public void HoldBest(int pose, Vector3 handlePoint, Vector3 handleAxis, Vector3 baseSide, Transform upper, Transform lower, Vector3 elbowHint, float sideWeight = 0f)
        {
            handleAxis.Normalize();
            baseSide = Vector3.ProjectOnPlane(baseSide, handleAxis);
            if (baseSide.sqrMagnitude < 1e-6f) baseSide = Vector3.ProjectOnPlane(Vector3.up, handleAxis);
            baseSide.Normalize();
            // A fist whose last grip drifted off its handle (the arm of the pose changed) searches again, at most each half second. The
            // test reads the last grip, not the raw clip pose of the frame (that made it search each half second).
            if (bestTurns.ContainsKey(pose) && lastError.TryGetValue(pose, out float last) && last > 20f && (!nextSearch.TryGetValue(pose, out float at) || Time.time >= at))
            {
                bestTurns.Remove(pose);
                nextSearch[pose] = Time.time + 0.5f;
            }
            if (!bestTurns.TryGetValue(pose, out float turn))
            {
                float bestErr = float.MaxValue;
                for (int i = 0; i < 16; i++)
                {
                    float a = i * 22.5f;
                    Hold(handlePoint, -handleAxis, Quaternion.AngleAxis(a, handleAxis) * baseSide, upper, lower, elbowHint, false);
                    float err = AlignError + Mathf.Max(0f, WristBend - MaxWristBend) + Vector3.Distance(GripPoint, handlePoint) * 100f
                        + sideWeight * Vector3.Angle(Vector3.ProjectOnPlane(Palm, handleAxis), baseSide);
                    if (err < bestErr) { bestErr = err; turn = a; }
                }
                bestTurns[pose] = turn;
            }
            Hold(handlePoint, -handleAxis, Quaternion.AngleAxis(turn, handleAxis) * baseSide, upper, lower, elbowHint, true);
            lastError[pose] = AlignError;
        }

        /// <summary>Closes the four fingers (degrees at the three joints) and the thumb toward the palm.</summary>
        public void Curl(float proximal = 62f, float middle = 78f, float distal = 45f, float thumbAngle = 35f)
        {
            Vector3 axis = Knuckles, palm = Palm;
            float sign = Vector3.Dot(Quaternion.AngleAxis(30f, axis) * FingerDir, palm) > 0f ? 1f : -1f;
            float[] angles = { proximal, middle, distal };
            foreach (Transform[] f in fingers)
                for (int i = 0; i < 3; i++)
                    if (f[i] != null) f[i].rotation = Quaternion.AngleAxis(sign * angles[i], axis) * f[i].rotation;
            if (thumb[0] == null || thumb[2] == null) return;
            // The thumb turns about the finger line, its tip toward the palm side of the handle.
            Vector3 tAxis = FingerDir;
            Vector3 tip = thumb[2].position - thumb[0].position;
            float tSign = Vector3.Dot(Quaternion.AngleAxis(20f, tAxis) * tip, palm) > Vector3.Dot(tip, palm) ? 1f : -1f;
            thumb[0].rotation = Quaternion.AngleAxis(tSign * thumbAngle, tAxis) * thumb[0].rotation;
            if (thumb[1] != null) thumb[1].rotation = Quaternion.AngleAxis(sign * 25f, axis) * thumb[1].rotation;
        }

        /// <summary>The angle between the knuckle line and the handle the last Hold asked for (the tests): a true grip is under 25 degrees.</summary>
        public float AlignError => wantKnuckles.sqrMagnitude > 0.5f ? Vector3.Angle(Knuckles, wantKnuckles) : 0f;
        private Vector3 wantKnuckles;

        /// <summary>
        /// The line from the wrist to the knuckles that a straight wrist gives for this fist: across the knuckle line and the palm.
        /// A right hand palm down, fingers forward: the palm -y, the knuckle line +x, so palm x knuckles = +z. A left hand is the mirror.
        /// </summary>
        public Vector3 FingersFor(Vector3 knuckles, Vector3 palm)
        {
            Vector3 f = right ? Vector3.Cross(palm, knuckles) : Vector3.Cross(knuckles, palm);
            return f.sqrMagnitude > 1e-6f ? f.normalized : FingerDir;
        }

        /// <summary>
        /// The whole grip (Bruno, 2026-11-28: "in each pose the hand that is incorrect differs"). The elbow goes where a straight
        /// wrist needs it: on the line of the fingers, a forearm length behind the wrist. So the forearm already points the way the
        /// fist needs, and the wrist bends little. Then the hand turns, the wrist moves so the fist centre sits on the handle point,
        /// and the fingers close. elbowHint only breaks a tie when the fingers point at the shoulder.
        /// </summary>
        public void Hold(Vector3 handlePoint, Vector3 knuckles, Vector3 palm, Transform upper, Transform lower, Vector3 elbowHint) =>
            Hold(handlePoint, knuckles, palm, upper, lower, elbowHint, true);

        /// <summary>The grip; curl false leaves the fingers as they are (the trials of HoldBest: the curls of 16 trials added up).</summary>
        private void Hold(Vector3 handlePoint, Vector3 knuckles, Vector3 palm, Transform upper, Transform lower, Vector3 elbowHint, bool curl)
        {
            wantKnuckles = knuckles.normalized;
            Vector3 fingers = FingersFor(knuckles, palm);
            float fore = lower != null ? Vector3.Distance(lower.position, Hand.position) : 0.27f;
            for (int pass = 0; pass < 3; pass++)
            {
                Orient(knuckles, palm);
                Vector3 wrist = Hand.position + (handlePoint - GripPoint);
                Vector3 elbowGoal = wrist - fingers * fore;
                // The elbow goal decides the bend plane; a goal on the shoulder line gives no plane, so the hint decides.
                Vector3 hint = upper != null && Vector3.Cross(wrist - upper.position, elbowGoal - upper.position).sqrMagnitude > 1e-4f ? elbowGoal : elbowHint;
                TwoBone.Solve(upper, lower, Hand, wrist, hint);
            }
            Orient(knuckles, palm);
            if (curl) Curl();
        }
    }
}
