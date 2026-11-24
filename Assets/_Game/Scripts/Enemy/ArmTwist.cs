using System;
using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The twist of an arm's joints (Bruno, 2026-11-24: "this twist with the wrist that looks super weird"). Our rigs have
    /// no twist bones: a hand turned at the wrist wrings the cuff. The forearm bone takes half of the hand's roll, so the
    /// skin turns along the forearm. The neutral turns come from the avatar's T-pose.
    /// </summary>
    public sealed class ArmTwist
    {
        private readonly Transform upper, lower, hand;
        private readonly Quaternion lowerRest, handRest;

        private ArmTwist(Transform upper, Transform lower, Transform hand, Quaternion lowerRest, Quaternion handRest)
        {
            this.upper = upper; this.lower = lower; this.hand = hand;
            this.lowerRest = lowerRest; this.handRest = handRest;
        }

        /// <summary>The arm's joints with their T-pose turns, or null (no avatar, or a bone between the joints).</summary>
        public static ArmTwist Of(Animator animator, bool right)
        {
            if (animator == null || animator.avatar == null || !animator.isHuman) return null;
            Transform u = animator.GetBoneTransform(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            Transform l = animator.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            Transform h = animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            if (u == null || l == null || h == null || l.parent != u || h.parent != l) return null;
            SkeletonBone[] skeleton = animator.avatar.humanDescription.skeleton;
            int li = Array.FindIndex(skeleton, b => b.name == l.name), hi = Array.FindIndex(skeleton, b => b.name == h.name);
            if (li < 0 || hi < 0) return null;
            return new ArmTwist(u, l, h, skeleton[li].rotation, skeleton[hi].rotation);
        }

        /// <summary>The hand's roll about the forearm, degrees from the T-pose's.</summary>
        public float Wrist
        {
            get
            {
                Vector3 line = (hand.position - lower.position).normalized;
                return Roll(hand.rotation * Quaternion.Inverse(lower.rotation * handRest), line);
            }
        }

        /// <summary>The forearm's roll about its own line, degrees from the T-pose's (the hinge's bend is out of it).</summary>
        public float Elbow
        {
            get
            {
                Quaternion neutral = upper.rotation * lowerRest;
                return Roll(lower.rotation * Quaternion.Inverse(neutral), (neutral * hand.localPosition).normalized);
            }
        }

        /// <summary>The forearm takes the share of the hand's roll (the hand keeps its place and turn).</summary>
        public void Spread(float share = 0.5f)
        {
            Quaternion turn = hand.rotation;
            Vector3 line = (hand.position - lower.position).normalized;
            if (line.sqrMagnitude < 0.5f) return;
            // An elbow that is rolled already takes less: the two joints end with about the same roll.
            float roll = Mathf.Clamp((Wrist - Elbow) * share, -MaxRoll, MaxRoll);
            lower.rotation = Quaternion.AngleAxis(roll, line) * lower.rotation;
            hand.rotation = turn;
        }

        private const float MaxRoll = 80f; // degrees, PROPOSED

        private static float Roll(Quaternion q, Vector3 axis)
        {
            float angle = 2f * Mathf.Atan2(q.x * axis.x + q.y * axis.y + q.z * axis.z, q.w) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(0f, angle);
        }
    }
}
