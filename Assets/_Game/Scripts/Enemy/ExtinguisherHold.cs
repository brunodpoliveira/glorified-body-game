using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// How a fireman holds his extinguisher (Bruno, 2026-11-28: "they should be holding the hose with one hand and holding the
    /// extinghuisher bottle with the other. this pose is a bit too sauceless as it is"). The bottle (the stock prop "Extinguisher")
    /// hangs by its handle from the left hand at the hip. The right hand holds a short nozzle at the end of a hose from the valve.
    /// The nozzle points down in front of him at rest, and at the spot while he sprays (AimAt). A two-bone IK puts each hand on
    /// its place after the animation of the frame (the same IK as AgentLook's box). Off (Holding false): the bottle stands on the
    /// floor at his side, with no nozzle and no hose (the CPR of fireman A). The places are PROPOSED.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExtinguisherHold : MonoBehaviour
    {
        // The places, in metres in the fireman's frame (x right, y up, z forward). PROPOSED.
        private static readonly Vector3 LeftHand = new Vector3(-0.26f, 0.84f, 0.10f), LeftElbow = new Vector3(-0.55f, 0.95f, -0.35f);
        private static readonly Vector3 RightHand = new Vector3(0.14f, 1.00f, 0.36f), RightElbow = new Vector3(0.55f, 0.95f, -0.35f);
        private static readonly Vector3 FloorSpot = new Vector3(0.45f, 0f, 0.25f);
        private const float NozzleLength = 0.16f, NozzleRadius = 0.017f, HoseWidth = 0.024f, HoseSag = 0.32f, SprayReach = 0.52f;
        private const int HosePoints = 14;

        /// <summary>True: the bottle in his left hand and the nozzle in his right. False: the bottle on the floor.</summary>
        public bool Holding = true;

        /// <summary>The spot he sprays now, or null: the nozzle points down in front of him.</summary>
        public Vector3? AimAt;

        /// <summary>The tip of the nozzle: the spray leaves from it.</summary>
        public Transform Tip { get; private set; }

        /// <summary>How far each hand is from its place after the IK (the tests), in metres.</summary>
        public float LeftMiss { get; private set; }
        public float RightMiss { get; private set; }

        /// <summary>The bend of each wrist against its forearm now (the tests), in degrees.</summary>
        public float LeftWrist => leftGrip != null ? leftGrip.WristBend : 0f;
        public float RightWrist => rightGrip != null ? rightGrip.WristBend : 0f;

        public Transform Bottle => bottle;

        /// <summary>The two fists (the tests).</summary>
        public HandGrip LeftGrip => leftGrip;
        public HandGrip RightGrip => rightGrip;
        private HandGrip leftGrip, rightGrip;
        public LineRenderer Hose => hose;

        private Transform bottle, nozzle, nozzleGrip;
        private LineRenderer hose;
        private Transform lUpper, lLower, lHand, rUpper, rLower, rHand;
        private float bottleBase, bottleTop;
        private bool ready;

        private void Awake()
        {
            Animator a = GetComponentInChildren<Animator>();
            if (a == null || !a.isHuman) return;
            lUpper = a.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            lLower = a.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            lHand = a.GetBoneTransform(HumanBodyBones.LeftHand);
            rUpper = a.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rLower = a.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rHand = a.GetBoneTransform(HumanBodyBones.RightHand);
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == "Extinguisher") { bottle = t; break; }
            leftGrip = HandGrip.Of(a, right: false);
            rightGrip = HandGrip.Of(a, right: true);
            if (bottle == null || lHand == null || rHand == null || leftGrip == null || rightGrip == null) return;

            // The bottle leaves the hand bone (scale 180): under the root, at its own size in the world.
            bottle.SetParent(transform, true);
            bottle.localScale = Vector3.one / Mathf.Max(0.01f, transform.lossyScale.y);
            bottle.rotation = Quaternion.identity;
            Bounds b = new Bounds(bottle.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in bottle.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            bottleBase = b.min.y - bottle.position.y;
            bottleTop = b.max.y - bottle.position.y;

            var dark = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = "M_Fireman_hose" };
            dark.color = new Color(0.06f, 0.06f, 0.065f);
            if (dark.HasProperty("_Smoothness")) dark.SetFloat("_Smoothness", 0.35f);

            GameObject n = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            n.name = "Extinguisher_Nozzle";
            Destroy(n.GetComponent<Collider>());
            n.GetComponent<Renderer>().sharedMaterial = dark;
            n.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            nozzle = new GameObject("Extinguisher_NozzleRoot").transform;
            nozzle.SetParent(transform, false);
            nozzle.localScale = Vector3.one / Mathf.Max(0.01f, transform.lossyScale.y);
            n.transform.SetParent(nozzle, false);
            // The cylinder stands on y, 2 m tall: lay it along z, NozzleLength long, from the hand forward.
            n.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            n.transform.localScale = new Vector3(NozzleRadius * 2f, NozzleLength * 0.5f, NozzleRadius * 2f);
            n.transform.localPosition = new Vector3(0f, 0f, NozzleLength * 0.5f);
            // The pistol grip under the barrel (Bruno, 2026-11-28: "nozzle hand seems inverted"): the fist closes round it like the
            // launcher's grip, the palm to the side, the barrel out of the top of the fist.
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = "Extinguisher_NozzleGrip";
            Destroy(g.GetComponent<Collider>());
            g.GetComponent<Renderer>().sharedMaterial = dark;
            g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            nozzleGrip = g.transform;
            nozzleGrip.SetParent(nozzle, false);
            nozzleGrip.localScale = new Vector3(0.032f, 0.05f, 0.032f); // 10 cm long, 3.2 cm thick
            Tip = new GameObject("Extinguisher_Tip").transform;
            Tip.SetParent(nozzle, false);
            Tip.localPosition = new Vector3(0f, 0f, NozzleLength);

            hose = new GameObject("Extinguisher_Hose").AddComponent<LineRenderer>();
            hose.transform.SetParent(transform, false);
            hose.useWorldSpace = true;
            hose.positionCount = HosePoints;
            hose.widthMultiplier = HoseWidth;
            hose.numCapVertices = 2;
            hose.numCornerVertices = 2;
            hose.alignment = LineAlignment.View;
            hose.sharedMaterial = dark;
            hose.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ready = true;
        }

        private Vector3 At(Vector3 local) => transform.position + transform.rotation * local;

        private void LateUpdate()
        {
            if (!ready) return;
            bool shown = bottle.gameObject.activeInHierarchy;
            bool hold = Holding && shown;
            nozzle.gameObject.SetActive(hold);
            hose.enabled = hold;
            if (!shown) return;
            Quaternion upright = Quaternion.LookRotation(Flat(transform.forward), Vector3.up);
            if (!hold)
            {
                Vector3 floor = At(FloorSpot);
                bottle.SetPositionAndRotation(new Vector3(floor.x, transform.position.y - bottleBase, floor.z), upright);
                return;
            }

            // The left fist on the carry handle at the hip (the knuckle line front to back, the palm to his leg); the bottle hangs from it.
            Vector3 lTarget = At(LeftHand);
            leftGrip.Hold(lTarget, -transform.forward, transform.right, lUpper, lLower, At(LeftElbow));
            Vector3 lFist = leftGrip.GripPoint;
            LeftMiss = Vector3.Distance(lFist, lTarget);
            // The bottle hangs upright from the fist, its carry handle along the knuckle line of the fist.
            Vector3 handleLine = Vector3.ProjectOnPlane(leftGrip.Knuckles, Vector3.up);
            Quaternion hang = handleLine.sqrMagnitude > 0.01f ? Quaternion.LookRotation(handleLine.normalized, Vector3.up) : upright;
            bottle.SetPositionAndRotation(lFist - Vector3.up * (bottleTop - 0.03f), hang);

            // The right fist round the nozzle: down in front of him, or at the spot he sprays. The knuckle line along the nozzle,
            // the palm to his left side.
            Vector3 shoulder = rUpper.position;
            Vector3 rTarget = At(RightHand);
            Vector3 aim = transform.forward * 0.8f + Vector3.down * 0.6f;
            if (AimAt.HasValue)
            {
                aim = AimAt.Value + Vector3.up * 0.2f - shoulder;
                Vector3 flat = Flat(aim);
                // The arm reaches forward toward the spot, not higher than the shoulder.
                Vector3 dir = (flat.normalized + Vector3.up * Mathf.Clamp(aim.y / Mathf.Max(0.5f, flat.magnitude), -0.7f, 0f)).normalized;
                rTarget = shoulder + dir * SprayReach;
            }
            Vector3 aimDir = aim.sqrMagnitude > 0.001f ? aim.normalized : transform.forward;
            // The palm to his body (sideWeight 0.4): with no preference the fist took the inverted side, the palm out.
            // The fist round the pistol grip: the grip runs down and a little back from the barrel, the palm to his body side.
            Vector3 upN = Vector3.ProjectOnPlane(Vector3.up, aimDir);
            upN = upN.sqrMagnitude > 1e-4f ? upN.normalized : -transform.forward;
            Vector3 gripDown = (-upN * 0.95f - aimDir * 0.3f).normalized;
            rightGrip.HoldBest(AimAt.HasValue ? 1 : 0, rTarget, -gripDown, -transform.right, rUpper, rLower, At(RightElbow), 0.4f);
            Vector3 rFist = rightGrip.GripPoint;
            RightMiss = Vector3.Distance(rFist, rTarget);
            // The grip goes through the fist, the barrel out of its top along the aim (the spray rides on the tip).
            Vector3 gripTop = rFist - gripDown * 0.05f;
            nozzle.SetPositionAndRotation(gripTop - aimDir * 0.03f, Quaternion.LookRotation(aimDir, upN));
            nozzleGrip.SetPositionAndRotation(rFist, Quaternion.FromToRotation(Vector3.up, gripDown));

            // The hose: from the valve on top of the bottle, down in a curve, up to the back of the nozzle.
            Vector3 valve = bottle.position + Vector3.up * (bottleTop - 0.02f);
            Vector3 end = nozzle.position;
            Vector3 mid = (valve + end) * 0.5f + Vector3.down * HoseSag;
            for (int i = 0; i < HosePoints; i++)
            {
                float t = i / (HosePoints - 1f);
                hose.SetPosition(i, (1 - t) * (1 - t) * valve + 2f * (1 - t) * t * mid + t * t * end);
            }
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }
    }

    /// <summary>A two-bone IK: the elbow from the law of cosines, in the plane of the shoulder, the target and the hint.</summary>
    public static class TwoBone
    {
        public static void Solve(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 hint)
        {
            if (upper == null || lower == null || hand == null) return;
            Vector3 a = upper.position;
            float l1 = Vector3.Distance(a, lower.position), l2 = Vector3.Distance(lower.position, hand.position);
            Vector3 toTarget = target - a;
            float d = Mathf.Clamp(toTarget.magnitude, 0.01f, (l1 + l2) * 0.999f);
            Vector3 dir = toTarget.normalized;
            Vector3 side = Vector3.ProjectOnPlane(hint - a, dir);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.ProjectOnPlane(Vector3.down, dir);
            side.Normalize();
            float cos = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            Vector3 elbow = a + dir * (cos * l1) + side * (Mathf.Sqrt(1f - cos * cos) * l1);
            upper.rotation = Quaternion.FromToRotation(lower.position - a, elbow - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, target - lower.position) * lower.rotation;
        }
    }
}
