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
        [Tooltip("On a print ground the model sinks this deep, so the feet stand in their prints (round 543, Bruno: \"their feet sink into the sand, not float above it\"). The body (its collider) stays.")]
        public float sink = 0.12f;

        private Transform[] feet;
        private readonly bool[] up = { true, true };
        private readonly Vector3[] last = new Vector3[2];
        private float groundY;
        private float sunk;
        private Core.Health health;

        private void Start()
        {
            FindFeet();
            health = GetComponentInChildren<Core.Health>();
            if (health == null) health = GetComponentInParent<Core.Health>();
        }

        /// <summary>The figure's model: the child "Model" (MenuLoopSetup, LucyModel swaps it), else the animator's own object under the root.</summary>
        private Transform Model()
        {
            Transform m = transform.Find("Model");
            if (m != null) return m;
            var animator = GetComponentInChildren<Animator>();
            return animator != null && animator.transform != transform ? animator.transform : null;
        }

        /// <summary>
        /// On a print ground the model eases down by sink, off it back to its place. A dead figure (a ragdoll) is left alone. The feet
        /// then find the floor at the sunk height.
        /// </summary>
        private void Sink()
        {
            if (health != null && health.IsDead) return;
            float target = DeformableGround.All.Count > 0 && DeformableGround.Under(transform.position) ? sink : 0f;
            sunk = Mathf.MoveTowards(sunk, target, Time.deltaTime * 0.6f);
            Transform m = Model();
            if (m != null)
            {
                Vector3 lp = m.localPosition;
                if (!Mathf.Approximately(lp.y, -sunk)) m.localPosition = new Vector3(lp.x, -sunk, lp.z);
            }
        }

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
            if (DeformableGround.All.Count == 0 && sunk <= 0f) return;
            Sink();
            if (feet == null || DeformableGround.All.Count == 0) return;
            groundY = transform.position.y - sunk; // the figure's root stands on the floor; its model stands sunk in the sand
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
