using UnityEngine;

namespace GlorifiedBody.Rendering
{
    /// <summary>
    /// The feet of a figure press a DeformableGround (round 541). It watches the two foot bones (a humanoid's, else the bones named for
    /// the feet): a foot that comes down after it was up leaves an oval print along the foot, the heel and the toe; a foot that drags
    /// on the ground leaves a trail of lighter prints. A ground nearby is the only cost: with no DeformableGround in play it does nothing.
    /// Numbers for sand; the snow of Act 2 takes the same prints, deeper by its ground's printDepth.
    /// </summary>
    public sealed class GroundPrints : MonoBehaviour
    {
        [Tooltip("A foot lower than this over the ground is down (metres, the ankle bone's height on a flat floor is about 0.08 to 0.1).")]
        public float downAt = 0.13f;
        [Tooltip("A foot must rise this much over its down height before its next print.")]
        public float liftBy = 0.035f;
        [Tooltip("The print of a foot: length and width in metres.")] public Vector2 print = new Vector2(0.27f, 0.11f);
        [Tooltip("A foot that drags this far on the ground leaves another print.")] public float dragStep = 0.22f;

        private Transform[] feet;
        private readonly bool[] up = { true, true };
        private readonly Vector3[] last = new Vector3[2];
        private float groundY;

        private void Start() => FindFeet();

        private void FindFeet()
        {
            var animator = GetComponentInChildren<Animator>();
            Transform l = null, r = null;
            if (animator != null && animator.isHuman)
            {
                l = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                r = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }
            if (l == null || r == null)
                foreach (Transform t in GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.ToLowerInvariant();
                    if (!n.Contains("foot") || n.Contains("toe") || n.Contains("end")) continue;
                    if (l == null && n.Contains("left")) l = t;
                    else if (r == null && n.Contains("right")) r = t;
                }
            feet = l != null && r != null ? new[] { l, r } : null;
        }

        private void LateUpdate()
        {
            if (feet == null || DeformableGround.All.Count == 0) return;
            groundY = transform.position.y; // the figure's root stands on the floor
            for (int i = 0; i < 2; i++)
            {
                Transform f = feet[i];
                if (f == null) continue;
                float h = f.position.y - groundY;
                if (h > downAt + liftBy) { up[i] = true; continue; }
                if (h > downAt) continue;
                Vector3 along = Vector3.ProjectOnPlane(f.forward, Vector3.up);
                if (along.sqrMagnitude < 0.01f) along = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                float yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
                // The print's middle: a little in front of the ankle (the foot runs forward from it), on the ground.
                Vector3 at = f.position + along.normalized * (print.x * 0.28f);
                at.y = groundY;
                if (up[i])
                {
                    up[i] = false;
                    last[i] = at;
                    DeformableGround.Press(at, print.x, print.y, yaw, 1f);
                }
                else if (Vector3.Distance(at, last[i]) > dragStep)
                {
                    last[i] = at;
                    DeformableGround.Press(at, print.x, print.y, yaw, 0.55f); // a drag, or a slide on one foot
                }
            }
        }
    }
}
