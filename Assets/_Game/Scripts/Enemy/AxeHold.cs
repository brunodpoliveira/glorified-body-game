using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// How fireman A carries his fire axe (Bruno, 2026-11-28: "give the axe to fireman A, w10a"). The stock axe W10a ("Axe" under
    /// the root, PF_Weapon_fire_axe: the root is the grip, the handle runs along +z to the head, the blade edge to +y) goes across
    /// his chest in both fists, the head up at his left shoulder, the blade forward (port arms). The right fist holds the end of
    /// the handle, the left fist holds it 35 cm up (the prefab's support point). The fists come from HandGrip (a natural wrist).
    /// Off (Holding false, the CPR and the death): the axe lies on the floor at his side. The places are PROPOSED.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AxeHold : MonoBehaviour
    {
        // In metres in his frame (x right, y up, z forward). PROPOSED.
        private static readonly Vector3 GripAt = new Vector3(0.16f, 0.92f, 0.24f);
        private static readonly Vector3 HandleDir = new Vector3(-0.55f, 0.80f, 0.22f);
        private static readonly Vector3 RightElbow = new Vector3(0.55f, 0.85f, -0.25f), LeftElbow = new Vector3(-0.55f, 0.95f, -0.2f);
        private static readonly Vector3 FloorSpot = new Vector3(0.55f, 0.03f, 0.1f);
        private const float SupportUp = 0.35f;

        /// <summary>True: the axe in both fists. False: on the floor at his side.</summary>
        public bool Holding = true;

        public HandGrip RightGrip => right;
        public HandGrip LeftGrip => left;
        public Transform Axe => axe;

        /// <summary>How far the left fist is from the support point of the handle (the tests), in metres.</summary>
        public float LeftMiss { get; private set; }

        private Transform axe, support;
        private HandGrip right, left;
        private Transform lUpper, lLower, rUpper, rLower;
        private bool ready;

        private void Awake()
        {
            Animator a = GetComponentInChildren<Animator>();
            if (a == null || !a.isHuman) return;
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == "Axe") { axe = t; break; }
            if (axe == null) return;
            foreach (Transform t in axe.GetComponentsInChildren<Transform>(true)) if (t.name == "support") { support = t; break; }
            right = HandGrip.Of(a, right: true);
            left = HandGrip.Of(a, right: false);
            lUpper = a.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            lLower = a.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            rUpper = a.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rLower = a.GetBoneTransform(HumanBodyBones.RightLowerArm);
            ready = right != null && left != null;
        }

        private Vector3 At(Vector3 local) => transform.position + transform.rotation * local;

        private void LateUpdate()
        {
            if (!ready || !axe.gameObject.activeInHierarchy) return;
            Vector3 forward = Flat(transform.forward);
            if (!Holding)
            {
                Vector3 floor = At(FloorSpot);
                floor.y = transform.position.y + 0.03f;
                // Flat on the floor, the handle along his side, the blade up.
                axe.SetPositionAndRotation(floor, Quaternion.LookRotation(forward, Vector3.Cross(forward, Vector3.up) * -1f));
                return;
            }
            Vector3 handle = (transform.rotation * HandleDir).normalized;
            Vector3 grip = At(GripAt), up = grip + handle * SupportUp;
            Vector3 bladeUp = Vector3.ProjectOnPlane(forward, handle).normalized;
            // The fists round the handle, the knuckle line along it (the index toward the head). The palm side of each fist is the
            // one of 8 round the handle where the fist lies best along the handle (picked at the first frame, then kept): two guessed
            // palm sides left the left fist 27 and 32 degrees across the handle.
            right.HoldBest(0, grip, handle, -forward, rUpper, rLower, At(RightElbow));
            left.HoldBest(0, right.GripPoint + handle * SupportUp, handle, -forward, lUpper, lLower, At(LeftElbow));
            // The axe goes through both fists: its grip in the right fist, its handle toward the left fist.
            Vector3 r = right.GripPoint, l = left.GripPoint;
            Vector3 line = (l - r).sqrMagnitude > 0.01f ? (l - r).normalized : handle;
            axe.SetPositionAndRotation(r, Quaternion.LookRotation(line, Vector3.ProjectOnPlane(bladeUp, line)));
            LeftMiss = support != null ? Vector3.Distance(l, support.position) : 0f;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }
    }
}
