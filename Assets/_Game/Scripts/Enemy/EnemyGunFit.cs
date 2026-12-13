#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The search for the low ready of a two-hand gun (2026-11-24, Bruno: the wrist "looks super weird"), in the editor only.
    /// It runs inside LateUpdate on the figure's own rest pose: the barrel's line, the right wrist's place and the two
    /// elbows. The wanted hold: straight wrists, the left hand on the gun with the arm a little bent, the elbows under the
    /// shoulders, no joint past its twist, nothing through the trunk or the right arm. The bot "holds" asks for it
    /// (environment GB_HOLD_FIT=1), and the numbers go to hold_offsets.asset (HoldOffsets.Entry.rest*).
    /// </summary>
    public sealed partial class EnemyGun
    {
        private bool fitWanted;
        /// <summary>The search's result in words, or null while it waits.</summary>
        public string FitLog { get; private set; }
        public void RequestFit(bool strikeOnly = false) { FitLog = null; fitWanted = true; fitStrikeOnly = strikeOnly; }
        private bool fitStrikeOnly;

        private Vector3[] fitTrunk, fitTrunkOut, fitGun;
        private HumanPoseHandler fitPose;
        private static readonly string[] FitMuscles = { "Right Arm Twist In-Out", "Right Forearm Twist In-Out", "Left Arm Twist In-Out", "Left Forearm Twist In-Out" };

        // The low ready. Yaw left, pitch down, roll (degrees); the wrist right, up, ahead (arms); the right elbow's angle out
        // from straight down and its push ahead; the same for the left elbow.
        private static readonly float[] RestLow = { 0f, 0f, -20f, -0.40f, -0.95f, 0.05f, -15f, -0.7f, -15f, -0.7f };
        private static readonly float[] RestHigh = { 70f, 35f, 20f, 0.15f, -0.30f, 0.65f, 80f, 0.3f, 80f, 0.4f };
        // The aim. The wrist's shift right, up, ahead (arms); the elbows.
        private static readonly float[] AimLow = { -0.2f, -0.12f, -0.2f, -15f, -0.9f, -15f, -0.9f };
        private static readonly float[] AimHigh = { 0.2f, 0.2f, 0.25f, 80f, 0.4f, 80f, 0.6f };

        // The strike. The same ten numbers as the low ready.
        private static readonly float[] UpLow = { -25f, -75f, -25f, -0.35f, -0.35f, 0.20f, -10f, -0.7f, -15f, -0.9f };
        private static readonly float[] UpHigh = { 30f, -35f, 25f, 0.20f, 0.25f, 0.70f, 90f, 0.5f, 90f, 0.9f };
        private static readonly float[] DownLow = { -15f, -10f, -25f, -0.45f, -0.75f, 0.10f, -10f, -0.7f, -15f, -0.9f };
        private static readonly float[] DownHigh = { 60f, 45f, 25f, 0.10f, -0.10f, 0.95f, 90f, 0.5f, 90f, 0.9f };

        private enum Fit { Rest, Aim, Up, Down }

        /// <summary>The fits of the rest pose: the low ready (two hands), then the strike when he strikes with the gun.</summary>
        private void RunFits()
        {
            string log = "";
            if (leftGrip != null && !fitStrikeOnly) { RunFit(Fit.Rest); log = FitLog; }
            // A two-hand pistol (2026-12-13) keeps its one-hand strike (the pistol whip): a fit of the low ready does not search it again.
            if (shooter.CanMelee && !shooter.Slaps && (fitStrikeOnly || !(PistolBothHands && hold.strikeFitted)))
            {
                RunFit(Fit.Up); log += " | " + FitLog;
                RunFit(Fit.Down); log += " | " + FitLog;
                hold.strikeFitted = true;
            }
            fitWanted = false;
            FitLog = log;
        }

        private void RunFit(Fit mode)
        {
            fitWanted = false;
            bool aim = mode == Fit.Aim;
            var low = (float[])(aim ? AimLow : mode == Fit.Up ? UpLow : mode == Fit.Down ? DownLow : RestLow).Clone();
            var high = (float[])(aim ? AimHigh : mode == Fit.Up ? UpHigh : mode == Fit.Down ? DownHigh : RestHigh).Clone();
            bool oneHand = leftGrip == null || (PistolBothHands && (mode == Fit.Up || mode == Fit.Down)); // the pistol whip is one hand
            if (oneHand) { low[3] = 0f; high[3] = 0.3f; low[0] = -25f; high[0] = 5f; } // one hand: clear of the shield
            if (aim) hold.aimFitted = true; else if (mode == Fit.Rest) hold.restFitted = true;
            var baseTurns = new Quaternion[HoldOffsets.KnifeBones.Length];
            var bones = new Transform[baseTurns.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = animator.GetBoneTransform(HoldOffsets.KnifeBones[i]);
                if (bones[i] != null) baseTurns[i] = bones[i].localRotation;
            }
            void Restore() { for (int i = 0; i < bones.Length; i++) if (bones[i] != null) bones[i].localRotation = baseTurns[i]; }
            FitScan();
            fitPose = new HumanPoseHandler(animator.avatar, animator.transform);
            var random = new System.Random(7);
            int n = low.Length;
            float[] best = null;
            float bestCost = float.MaxValue;
            var pool = new List<(float cost, float[] x)>();
            float Try(float[] x, float bound, out string parts)
            {
                Restore();
                if (aim) PlaceGun();
                FitSet(x, mode);
                return FitCost(mode, bound, out parts);
            }
            for (int k = 0; k < 4000; k++)
            {
                var x = new float[n];
                for (int i = 0; i < n; i++) x[i] = Mathf.Lerp(low[i], high[i], (float)random.NextDouble());
                float c = Try(x, pool.Count < 12 ? float.MaxValue : pool[pool.Count - 1].cost, out _);
                if (pool.Count < 12 || c < pool[pool.Count - 1].cost)
                {
                    pool.Add((c, x));
                    pool.Sort((p, q) => p.cost.CompareTo(q.cost));
                    if (pool.Count > 12) pool.RemoveAt(12);
                }
            }
            foreach ((float startCost, float[] start) in pool)
            {
                float[] x = (float[])start.Clone();
                float c = startCost;
                for (int k = 0; k < 700; k++)
                {
                    float step = Mathf.Lerp(0.25f, 0.01f, k / 700f);
                    var y = (float[])x.Clone();
                    for (int i = 0; i < n; i++)
                        if (random.NextDouble() < 0.35) y[i] = Mathf.Clamp(y[i] + ((float)random.NextDouble() * 2f - 1f) * step * (high[i] - low[i]), low[i], high[i]);
                    float d = Try(y, c, out _);
                    if (d < c) { c = d; x = y; }
                }
                if (c < bestCost) { bestCost = c; best = x; }
            }
            Try(best, float.MaxValue, out string text);
            Restore();
            PlaceGun();
            fitPose.Dispose();
            UnityEditor.EditorUtility.SetDirty(HoldOffsets.Load());
            var numbers = new System.Text.StringBuilder();
            foreach (float x in best) numbers.Append(x.ToString("0.00 ", CultureInfo.InvariantCulture));
            FitLog = string.Format(CultureInfo.InvariantCulture, "{0} cost {1:0.00}; {2}; {3}", mode, bestCost, numbers, text);
        }

        private static Vector3 ElbowSide(float outward, float ahead, float side) => new Vector3(side * Mathf.Sin(outward * Mathf.Deg2Rad), -Mathf.Cos(outward * Mathf.Deg2Rad), ahead);

        private void FitSet(float[] x, Fit mode)
        {
            if (mode == Fit.Up || mode == Fit.Down)
            {
                var pose = new HoldOffsets.HoldPose { aim = new Vector3(x[0], x[1], x[2]), wrist = new Vector3(x[3], x[4], x[5]), elbow = ElbowSide(x[6], x[7], 1f), leftElbow = ElbowSide(x[8], x[9], -1f) };
                if (mode == Fit.Up) hold.strikeUp = pose; else hold.strikeDown = pose;
                return;
            }
            if (mode == Fit.Aim)
            {
                hold.aimShift = new Vector3(x[0], x[1], x[2]);
                hold.aimElbow = ElbowSide(x[3], x[4], 1f);
                hold.aimLeftElbow = ElbowSide(x[5], x[6], -1f);
                return;
            }
            hold.restAim = new Vector3(x[0], x[1], x[2]);
            hold.restWrist = new Vector3(x[3], x[4], x[5]);
            hold.restElbow = ElbowSide(x[6], x[7], 1f);
            hold.restLeftElbow = ElbowSide(x[8], x[9], -1f);
        }

        private static float Over(float value, float limit, float unit) { float o = Mathf.Max(0f, value - limit) / unit; return o * o; }

        private float FitCost(Fit mode, float bound, out string parts)
        {
            parts = "";
            bool aim = mode == Fit.Aim, strike = mode == Fit.Up || mode == Fit.Down, two = leftGrip != null && !(strike && PistolBothHands);
            HoldOffsets.HoldPose blow = mode == Fit.Up ? hold.strikeUp : hold.strikeDown;
            if (aim) AimArms();
            else if (strike) { PoseArms(blow, 0f, hand.localRotation); strikeLeftElbow = blow.leftElbow; StrikeElbow = 1f; }
            else RestArms(0f);
            if (two) LeftOnGrip();
            StrikeElbow = 0f;
            SpreadTwists();
            float arm = Vector3.Distance(rightUpper.position, rightLower.position) + Vector3.Distance(rightLower.position, hand.position);
            float s = arm / 0.5f;
            // A rig with no finger bones (the T70 Guard, 23 bones): the hand has no line of its own, so no wrist bend.
            float bendR = rightKnuckle != null ? Vector3.Angle(hand.position - rightLower.position, rightKnuckle.position - hand.position) : 0f;
            float bendL = leftKnuckle != null ? Vector3.Angle(leftHand.position - leftLower.position, leftKnuckle.position - leftHand.position) : 0f;
            float liftR = (rightLower.position.y - rightUpper.position.y) / s, liftL = (leftLower.position.y - leftUpper.position.y) / s;
            if (!two) { bendL = 0f; liftL = -1f; }
            float gapR = Vector3.Distance(hand.position, RestWristTarget) / s, gapL = two ? LeftGap / s : 0f;
            float stretch = two ? LeftReach / LeftArm : 0f;
            Vector3 target = RestWristTarget - rightUpper.position;
            float stretchR = target.magnitude / arm;
            RestFrame(out Vector3 fRight, out Vector3 fForward);
            float back = -Vector3.Dot(rightLower.position - rightUpper.position, fForward) / s;
            float outR = Vector3.Dot(rightLower.position - rightUpper.position, fRight) / s;
            float cost = Over(bendR, aim ? 16f : 8f, 8f) + Over(bendL, 20f, 12f)
                + Over(gapR, 0f, 0.01f) + Over(gapL, 0f, 0.01f) + Over(stretch, aim ? 1.0f : 0.96f, 0.02f) + Over(stretchR, 0.97f, 0.02f)
                + Over(liftR, -0.12f, 0.04f) + Over(liftL, strike ? 0.02f : -0.08f, 0.04f)
                + Over(back, 0.12f, 0.05f) + Over(-outR, 0.0f, 0.04f) + Over(outR, 0.16f, 0.06f)
                + (two ? Over(LeftShoulderTurn, aim ? 16f : strike ? 12f : 8f, 6f) : 0f);
            float wR = 0f, eR = 0f, wL = 0f, eL = 0f;
            if (rightTwist != null) { wR = rightTwist.Wrist; eR = rightTwist.Elbow; cost += Over(Mathf.Abs(wR), 25f, 15f) + Over(Mathf.Abs(eR), 35f, 15f); }
            if (leftTwist != null && two) { wL = leftTwist.Wrist; eL = leftTwist.Elbow; cost += Over(Mathf.Abs(wL), 35f, 15f) + Over(Mathf.Abs(eL), 45f, 15f); }
            // The taste: the muzzle a little down and across, the gun upright.
            if (aim) cost += 0.5f * Sq(hold.aimShift.magnitude / 0.12f);
            else if (mode == Fit.Up) cost += 0.3f * (Sq((blow.aim.x - 5f) / 20f) + Sq((blow.aim.y + 60f) / 12f) + Sq(blow.aim.z / 12f) + Sq((blow.wrist.y + 0.05f) / 0.15f));
            else if (mode == Fit.Down) cost += 0.3f * (Sq((blow.aim.x - (two ? 20f : 5f)) / 20f) + Sq((blow.aim.y - 20f) / 15f) + Sq(blow.aim.z / 12f) + Sq((blow.wrist.z - (two ? 0.4f : 0.75f)) / 0.15f));
            else cost += 0.3f * (Sq((hold.restAim.x - 35f) / 20f) + Sq((hold.restAim.y - 18f) / 12f) + Sq(hold.restAim.z / 10f));
            if (cost >= bound) return cost;
            var pose = new HumanPose();
            fitPose.GetHumanPose(ref pose);
            foreach (string m in FitMuscles) if (two || m.StartsWith("Right")) cost += Over(Mathf.Abs(pose.muscles[System.Array.IndexOf(HumanTrait.MuscleName, m)]), 0.75f, 0.15f);
            if (cost >= bound) return cost;
            // Through the trunk, and the gun through the right arm.
            float deep = 0f;
            float Depth(Vector3 p)
            {
                int nearest = 0;
                float min = float.MaxValue;
                for (int i = 0; i < fitTrunk.Length; i++)
                {
                    float d = (fitTrunk[i] - p).sqrMagnitude;
                    if (d < min) { min = d; nearest = i; }
                }
                return -Vector3.Dot(p - fitTrunk[nearest], fitTrunkOut[nearest]);
            }
            float sum = 0f;
            foreach (Vector3 local in fitGun)
            {
                Vector3 p = gun.TransformPoint(local);
                float d = Depth(p) / s + 0.008f;
                if (d > 0f && d < 0.3f) { sum += d; deep = Mathf.Max(deep, d); }
                float a = 0.055f - Segment(p, rightUpper.position, rightLower.position) / s;
                if (a > 0f) { sum += a; deep = Mathf.Max(deep, a); }
                float f = 0.045f - Segment(p, rightLower.position, Vector3.Lerp(rightLower.position, hand.position, 0.55f)) / s;
                if (f > 0f) { sum += f; deep = Mathf.Max(deep, f); }
            }
            for (int i = 1; i <= 4; i++)
            {
                float d = Depth(Vector3.Lerp(rightLower.position, hand.position, i / 4f)) / s + 0.045f;
                if (d > 0f && d < 0.3f) { sum += d; deep = Mathf.Max(deep, d); }
                if (!two) continue;
                d = Depth(Vector3.Lerp(leftLower.position, leftHand.position, i / 4f)) / s + 0.04f;
                if (d > 0f && d < 0.3f) { sum += d; deep = Mathf.Max(deep, d); }
            }
            cost += Sq(deep / 0.012f) + sum * 4f;
            parts = string.Format(CultureInfo.InvariantCulture, "wrist bend R {0:0} L {1:0}; twist wrist/elbow R {2:0}/{3:0} L {4:0}/{5:0}; elbow R {6:0.00} L {7:0.00}; gaps {8:0.000} {9:0.000}; left reach {10:0.00}; deepest {11:0.000}",
                bendR, bendL, wR, eR, wL, eL, liftR, liftL, gapR, gapL, stretch, deep);
            return cost;
        }

        private static float Sq(float v) => v * v;

        private static float Segment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude));
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>How many points of the trunk's skin the fit tests against (FitScan). The fits already in hold_offsets stay.</summary>
        private const int FitTrunkPoints = 3000;

        private static readonly HumanBodyBones[] FitTrunkBones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
        };

        private void FitScan()
        {
            var at = new List<Vector3>();
            var outward = new List<Vector3>();
            foreach (SkinnedMeshRenderer smr in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.sharedMesh == null) continue;
                var trunk = new HashSet<int>();
                for (int i = 0; i < smr.bones.Length; i++)
                    foreach (HumanBodyBones b in FitTrunkBones)
                        if (smr.bones[i] != null && smr.bones[i] == animator.GetBoneTransform(b)) trunk.Add(i);
                if (trunk.Count == 0) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                Vector3[] v = baked.vertices, n = baked.normals;
                BoneWeight[] w = smr.sharedMesh.boneWeights;
                for (int i = 0; i < v.Length && i < w.Length && i < n.Length; i++)
                {
                    float share = (trunk.Contains(w[i].boneIndex0) ? w[i].weight0 : 0f) + (trunk.Contains(w[i].boneIndex1) ? w[i].weight1 : 0f)
                                + (trunk.Contains(w[i].boneIndex2) ? w[i].weight2 : 0f) + (trunk.Contains(w[i].boneIndex3) ? w[i].weight3 : 0f);
                    if (share < 0.7f) continue;
                    at.Add(smr.transform.TransformPoint(v[i]));
                    outward.Add(smr.transform.TransformDirection(n[i]));
                }
                Object.Destroy(baked);
            }
            // About 3000 of them: one in a few. 700 was too few for the T70 Guard (round 468): the nearest point's normal was too far
            // off, and the fit saw no depth where the bot's check (every vertex) found the right forearm 3.2 cm in the chest armour.
            int step = Mathf.Max(1, at.Count / FitTrunkPoints);
            var a2 = new List<Vector3>();
            var o2 = new List<Vector3>();
            for (int i = 0; i < at.Count; i += step) { a2.Add(at[i]); o2.Add(outward[i]); }
            fitTrunk = a2.ToArray();
            fitTrunkOut = o2.ToArray();
            var g = new List<Vector3>();
            foreach (MeshFilter mf in gun.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                Vector3[] v = mf.sharedMesh.vertices;
                int every = Mathf.Max(1, v.Length / 50);
                for (int i = 0; i < v.Length; i += every) g.Add(gun.InverseTransformPoint(mf.transform.TransformPoint(v[i])));
            }
            fitGun = g.ToArray();
        }
    }
}
#endif
