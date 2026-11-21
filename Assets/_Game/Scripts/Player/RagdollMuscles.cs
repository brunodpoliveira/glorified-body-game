using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// The muscles of Lucy's ragdoll (PlayerDeathFall, PlayerKnockdown): each part turns toward its pose of the first frame,
    /// relative to its parent part, and the strength fades, the legs first. Numbers PROPOSED.
    /// </summary>
    public sealed class RagdollMuscles
    {
        private readonly List<Rigidbody> parts;
        private readonly int[] parentIndex;
        private readonly bool[] legPart;
        private readonly Quaternion[] target;

        public RagdollMuscles(Animator animator, List<Rigidbody> parts)
        {
            this.parts = parts;
            parentIndex = new int[parts.Count];
            legPart = new bool[parts.Count];
            target = new Quaternion[parts.Count];
            var legs = new HashSet<Transform>();
            foreach (HumanBodyBones b in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg })
            {
                Transform t = animator.GetBoneTransform(b);
                if (t != null) legs.Add(t);
            }
            for (int i = 0; i < parts.Count; i++)
            {
                parentIndex[i] = -1;
                legPart[i] = legs.Contains(parts[i].transform);
                for (Transform t = parts[i].transform.parent; t != null && parentIndex[i] < 0; t = t.parent)
                    for (int j = 0; j < i; j++) if (parts[j].transform == t) { parentIndex[i] = j; break; }
                int p = parentIndex[i];
                target[i] = p >= 0 ? Quaternion.Inverse(parts[p].rotation) * parts[i].rotation : parts[i].rotation;
            }
        }

        /// <summary>One physics step, t seconds after the fall started. False when the muscles are gone.</summary>
        public bool Step(float t, float fadeSeconds, float legShare, float strengthAtStart)
        {
            if (t > fadeSeconds) return false;
            for (int i = 1; i < parts.Count; i++)
            {
                int p = parentIndex[i];
                if (p < 0) continue;
                Rigidbody body = parts[i], parent = parts[p];
                if (body == null || parent == null || body.isKinematic) continue;
                float fade = Mathf.Clamp01(1f - t / (fadeSeconds * (legPart[i] ? legShare : 1f)));
                float strength = fade * fade * strengthAtStart;
                if (strength < 0.5f) continue;
                ((parent.rotation * target[i]) * Quaternion.Inverse(body.rotation)).ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f) angle -= 360f;
                Vector3 torque = Vector3.zero;
                if (Mathf.Abs(angle) > 0.01f && axis.sqrMagnitude > 0.5f) torque += axis.normalized * (angle * Mathf.Deg2Rad * strength);
                torque -= (body.angularVelocity - parent.angularVelocity) * (1.6f * Mathf.Sqrt(strength));
                body.AddTorque(torque, ForceMode.Acceleration);
            }
            return true;
        }
    }
}
