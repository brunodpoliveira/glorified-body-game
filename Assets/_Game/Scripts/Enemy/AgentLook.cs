using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The two looks of a men in black agent (CANON round 405 items 6 and 7, rounds 455, 464, 466). On the street he wears the
    /// street look (T69): the long dark overcoat over the under-suit, the plain face cover, the helmet folded into the collar. At the
    /// draw he changes to the battle look (T68): the battle suit, the helmet out, the coat of CoatCloth.
    /// - The street model is a child (StreetName): its own skeleton and meshes, no Animator. Its rig has other bone lengths than the
    ///   battle rig, so each frame the humanoid pose of the battle skeleton (which the Animator, the ragdoll and the hits use) goes
    ///   onto the street skeleton (HumanPoseHandler, the Unity retarget), and the street hips go on the battle hips.
    /// - The carry (P2, round 433): the street arms hold the box in both hands (Carry, a two-bone IK from the rest pose), not the
    ///   hands-up arms of the shared Invector controller.
    /// - The battle meshes (the renderers named "agent_*") are off on the street (renderer.enabled, so the room cull and the lock-on
    ///   silhouette leave them off).
    /// - The change: in the frame the box bursts (AgentDraw.OpenedAt). The street model goes, the battle meshes show. The lid and the
    ///   roses fly in the same frame and hide the cut. No fold or flash yet: PROPOSED, for Bruno.
    /// - A death on the street keeps the street look: the corpse wears the coat.
    /// Numbers PROPOSED.
    /// </summary>
    [RequireComponent(typeof(AgentDraw))]
    public sealed class AgentLook : MonoBehaviour
    {
        public enum Look { Street, Battle }
        public const string StreetName = "StreetLook";
        public const string BattlePrefix = "agent_";

        [Tooltip("The street model (T69): its skeleton and meshes, no Animator. Empty: he wears the battle look from the start.")]
        [SerializeField] private GameObject street;
        [Tooltip("The humanoid avatar of the street model (its FBX).")]
        [SerializeField] private Avatar streetAvatar;

        public Look Current { get; private set; } = Look.Street;
        /// <summary>Time.time of the change to the battle look, or -1.</summary>
        public float BattleAt { get; private set; } = -1f;
        public GameObject Street => street;
        public bool StreetShown => street != null && street.activeInHierarchy;
        public bool BattleShown { get { foreach (Renderer r in battle) if (r != null && r.enabled) return true; return false; } }
        public int BattleParts => battle.Count;
        public string Error { get; private set; } = "";

        private readonly List<Renderer> battle = new List<Renderer>();
        private AgentDraw draw;
        private HumanPoseHandler from, to;
        private HumanPose pose;

        /// <summary>The editor side (InvectorEnemyFactory): the street model and its avatar.</summary>
        public void Setup(GameObject streetModel, Avatar avatar)
        {
            street = streetModel;
            streetAvatar = avatar;
        }

        private void Awake()
        {
            draw = GetComponent<AgentDraw>();
            Animator animator = GetComponent<Animator>();
            if (street == null || streetAvatar == null || !streetAvatar.isHuman || animator == null || animator.avatar == null || !animator.isHuman)
            {
                Error = street == null ? "no street model" : "no humanoid avatar";
                if (street != null) street.SetActive(false);
                Current = Look.Battle;
                enabled = false;
                return;
            }
            Gather();
            from = new HumanPoseHandler(animator.avatar, animator.transform);
            to = new HumanPoseHandler(streetAvatar, street.transform);
            street.SetActive(true);
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            foreach (Transform t in street.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == hips.name) streetHips = t;
                if (t.name == head.name) streetHead = t;
            }
            if (streetHips == null) { Error = "no street hips"; ToBattle(); return; }
            // The rest pose (the prefab, before the Animator runs): the height of the street hips against the battle hips, and the
            // turn between the two hips bones.
            arms = new[] { Arm("Right", RightHand, RightElbow), Arm("Left", LeftHand, LeftElbow) };
            float battleHeight = transform.InverseTransformPoint(hips.position).y;
            hipsRatio = battleHeight > 0.01f ? transform.InverseTransformPoint(streetHips.position).y / battleHeight : 1f;
            hipsTurn = Quaternion.Inverse(hips.rotation) * streetHips.rotation;
        }

        // ── The carry (P2, round 433): his hands on the box ─────────────
        // The targets, in the frame of the box (its middle, the long side on +z, the lid up, +x towards his body): the right hand on the
        // top near the right end, at the outer edge, the left hand under the box left of the middle. The elbow hints, in his frame (metres from his
        // feet): the right elbow out to the side, the left elbow down at his side. Numbers PROPOSED.
        public static readonly Vector3 RightHand = new Vector3(-0.06f, 0.10f, 0.28f), LeftHand = new Vector3(0f, -0.11f, -0.10f);
        public static readonly Vector3 RightElbow = new Vector3(0.50f, 1.10f, -0.15f), LeftElbow = new Vector3(-0.40f, 0.95f, -0.10f);

        private sealed class ArmChain
        {
            public Transform shoulder, upper, lower, hand;
            public Quaternion shoulderRest, upperRest, lowerRest, handRest;
            public Vector3 grip, elbow;
            public float miss;
        }
        private ArmChain[] arms = new ArmChain[0];

        /// <summary>Metres between his worse hand and its place on the box, the last frame (the bot). Infinity: no carry.</summary>
        public float HandMiss { get; private set; } = float.PositiveInfinity;

        private ArmChain Arm(string side, Vector3 grip, Vector3 elbow)
        {
            Transform Find(string bone)
            {
                foreach (Transform t in street.GetComponentsInChildren<Transform>(true)) if (t.name == "mixamorig:" + side + bone) return t;
                return null;
            }
            var c = new ArmChain { shoulder = Find("Shoulder"), upper = Find("Arm"), lower = Find("ForeArm"), hand = Find("Hand"), grip = grip, elbow = elbow };
            if (c.upper == null || c.lower == null || c.hand == null) return null;
            if (c.shoulder != null) c.shoulderRest = c.shoulder.localRotation;
            c.upperRest = c.upper.localRotation;
            c.lowerRest = c.lower.localRotation;
            c.handRest = c.hand.localRotation;
            return c;
        }

        /// <summary>
        /// The arms of the street model on the box. The battle pose of the arms (the shared Invector controller holds the hands up at the
        /// chest) does not come through: each arm starts from its rest pose, then a two-bone IK puts the hand on its place on the box, the
        /// elbow towards its hint. The hand keeps its rest turn on the forearm.
        /// </summary>
        private void Carry()
        {
            GameObject box = draw != null ? draw.Box : null;
            if (box == null || box.transform.parent == null) { HandMiss = float.PositiveInfinity; return; }
            float worst = 0f;
            foreach (ArmChain c in arms)
            {
                if (c == null) continue;
                if (c.shoulder != null) c.shoulder.localRotation = c.shoulderRest;
                c.upper.localRotation = c.upperRest;
                c.lower.localRotation = c.lowerRest;
                c.hand.localRotation = c.handRest;
                Vector3 target = box.transform.TransformPoint(c.grip);
                Vector3 hint = transform.position + transform.rotation * c.elbow;
                Solve(c.upper, c.lower, c.hand, target, hint);
                c.hand.localRotation = c.handRest;
                c.miss = Vector3.Distance(c.hand.position, target);
                worst = Mathf.Max(worst, c.miss);
            }
            HandMiss = worst;
        }

        /// <summary>The two-bone IK: the elbow from the law of cosines, in the plane of the shoulder, the target and the hint.</summary>
        private static void Solve(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 hint)
        {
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

        private float hipsRatio = 1f;
        private Quaternion hipsTurn = Quaternion.identity;

        /// <summary>The battle meshes, hidden. Again in the first LateUpdate: CoatCloth makes its own coat renderer in its Start.</summary>
        private void Gather()
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith(BattlePrefix) && !r.transform.IsChildOf(street.transform) && !battle.Contains(r)) battle.Add(r);
            foreach (Renderer r in battle) if (r != null) r.enabled = false;
        }

        private Transform hips, head, streetHips, streetHead;

        /// <summary>Metres between the street head and the battle head, on the ground plane (the bot: the street model stays on him).</summary>
        public float HeadMiss
        {
            get
            {
                if (head == null || streetHead == null) return float.PositiveInfinity;
                Vector3 d = streetHead.position - head.position;
                d.y = 0f;
                return d.magnitude;
            }
        }

        /// <summary>The street skeleton against the battle skeleton (the bot): the hips and the head, world metres.</summary>
        public string Describe()
        {
            string P(Transform t) => t != null ? t.position.ToString("F2") : "-";
            var skinned = street != null ? street.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            return $"hips {P(hips)} / street {P(streetHips)}, head {P(head)} / street {P(streetHead)}, street root {P(street != null ? street.transform : null)} " +
                   $"turn {(street != null ? street.transform.eulerAngles.ToString("F0") : "-")} scale {(street != null ? street.transform.lossyScale.ToString("F2") : "-")}, " +
                   $"mesh bounds {(skinned != null ? skinned.bounds.center.ToString("F2") + " " + skinned.bounds.size.ToString("F2") : "-")}";
        }

        private bool gathered;

        private void LateUpdate()
        {
            if (Current != Look.Street) return;
            if (!gathered) { Gather(); gathered = true; }
            if (draw != null && draw.OpenedAt >= 0f) { ToBattle(); return; }
            from.GetHumanPose(ref pose);
            to.SetHumanPose(ref pose);
            // GetHumanPose gives the body in world space, SetHumanPose puts it in the space of the street model's parent (this root):
            // the limbs are right, the hips are not. The street hips go on the battle hips, at the height of the street rig.
            Vector3 at = transform.InverseTransformPoint(hips.position);
            at.y *= hipsRatio;
            streetHips.SetPositionAndRotation(transform.TransformPoint(at), hips.rotation * hipsTurn);
            Carry();
        }

        /// <summary>The change to the battle look. A second call does nothing.</summary>
        public void ToBattle()
        {
            if (Current == Look.Battle) return;
            Current = Look.Battle;
            BattleAt = Time.time;
            if (street != null) street.SetActive(false);
            foreach (Renderer r in battle) if (r != null) r.enabled = true;
            enabled = false;
            RunTelemetry.Event("agent_look", $"{name}:battle");
        }

        private void OnDestroy()
        {
            from?.Dispose();
            to?.Dispose();
        }
    }
}
