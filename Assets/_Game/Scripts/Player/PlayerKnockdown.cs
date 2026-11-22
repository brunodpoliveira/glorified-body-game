using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Characters;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// The power armour's slap throws her (Bruno, 2026-11-21, round 310: "a powerful back-hand slap that ragdolls lucy"). A slap she
    /// lives through builds the ragdoll on her bones (HumanoidRagdoll, as PlayerDeathFall), stops the animator, the walk, the lock
    /// and the powers, and throws the body along the swing. She lies on the floor, then the root goes to where her hips lie and the
    /// pose blends back to the animator's, so she stands up; then her controls come back. While she is down and for a moment after,
    /// no hit lands on her (Health.SetDownGuard): a second slap, a shot or a grenade cannot catch a body that cannot dodge. A death
    /// while she is down (only Health.Kill passes the guard) goes to PlayerDeathFall (Abort). Numbers PROPOSED.
    /// </summary>
    public sealed class PlayerKnockdown : MonoBehaviour
    {
        public enum Phase { None, Down, GettingUp }

        public const float Mass = 55f;                 // kg, as PlayerDeathFall
        public const float LieSeconds = 1.0f;          // from the hit to the get-up, at the least (the flight and a moment on the floor)
        public const float MaxLieSeconds = 1.6f;       // the get-up starts by this time even if the body still rolls
        public const float SettleSpeed = 0.6f;         // m/s of the hips: under it the body lies still
        public const float GetUpSeconds = 0.6f;        // the blend from the floor to the animator's pose
        public const float GuardAfterSeconds = 0.3f;   // no hit lands for this long after her controls come back
        private const float MuscleStrength = 300f;     // the body keeps some shape in the flight, then goes limp
        private const float MuscleFadeSeconds = 0.8f;
        private const float LegFadeShare = 0.6f;

        public Phase Current { get; private set; } = Phase.None;
        /// <summary>From the slap to the end of the get-up: her controls are off.</summary>
        public bool IsDown => Current != Phase.None;
        public int Knockdowns { get; private set; }
        /// <summary>The push of the last throw, m/s.</summary>
        public Vector3 LastPush { get; private set; }
        /// <summary>How far her hips went on the floor from the slap to the get-up, flat metres.</summary>
        public float LastThrowDistance { get; private set; }
        /// <summary>Seconds from the slap to the end of the get-up (her controls back), for the last knock-down.</summary>
        public float LastDownSeconds { get; private set; }
        public int Bones => parts.Count;

        private readonly List<Rigidbody> parts = new List<Rigidbody>();
        private readonly List<Transform> bones = new List<Transform>();
        private Quaternion[] storedLocal;
        private Vector3 storedHipsPosition;
        private Quaternion storedHipsRotation;
        private RagdollMuscles muscles;
        private Animator animator;
        private Transform hips;
        private Health health;
        private TankController tank;
        private LockOnController lockOn;
        private PsychicPowers powers;
        private CharacterController controller;
        private float downStart, getUpStart, guardUntil = -1f;
        private Vector3 hipsAtStart;
        private Vector3 hipsFrontLocal = Vector3.forward; // the front of her body in the hips' frame, from the standing pose
        private bool tankLocked;

        /// <summary>She is down now (the slap's guard and the AI read this).</summary>
        public static bool Down(GameObject her)
        {
            if (her == null) return false;
            PlayerKnockdown k = her.GetComponentInParent<PlayerKnockdown>();
            return k != null && k.IsDown;
        }

        /// <summary>
        /// A slap she lives through: the knock-down component on her root throws her (it is added the first time). The push is the
        /// velocity of the body in m/s, the point where the hand hit. Null when she is dead, already down, or has no Humanoid rig.
        /// </summary>
        public static PlayerKnockdown Begin(GameObject her, Vector3 push, Vector3 point)
        {
            if (her == null) return null;
            Health health = her.GetComponentInChildren<Health>();
            GameObject root = health != null && health.CompareTag("Player") ? health.gameObject : her.transform.root.gameObject;
            // The heavy armour is not thrown (round 320: it does not stagger her). The slap's damage still lands.
            PsychicStats stats = root.GetComponent<PsychicStats>();
            if (stats != null && stats.Outfit != null && stats.Outfit.staggerProof) return null;
            if (!root.TryGetComponent(out PlayerKnockdown k)) k = root.AddComponent<PlayerKnockdown>(); // no ?? on Unity objects
            return k.Throw(push, point) ? k : null;
        }

        /// <summary>
        /// The push of a slap on a ragdoll's parts (shared with the fatal slap's PlayerDeathFall): most of it on the whole body, the
        /// rest on the part nearest the hit point, so the body turns away from the hand.
        /// </summary>
        public static void Throw(IList<Rigidbody> parts, Vector3 push, Vector3 point)
        {
            if (parts == null || parts.Count == 0) return;
            Rigidbody hitPart = null;
            float best = float.MaxValue;
            foreach (Rigidbody p in parts)
            {
                if (p == null) continue;
                p.linearVelocity = push * 0.8f;
                float d = (p.worldCenterOfMass - point).sqrMagnitude;
                if (d < best) { best = d; hitPart = p; }
            }
            float total = 0f;
            foreach (Rigidbody p in parts) if (p != null) total += p.mass;
            if (hitPart != null) hitPart.AddForceAtPosition(push * (0.2f * total), point, ForceMode.Impulse);
        }

        private void Awake()
        {
            health = GetComponentInChildren<Health>();
            tank = GetComponent<TankController>();
            lockOn = GetComponent<LockOnController>();
            powers = GetComponent<PsychicPowers>();
            controller = GetComponent<CharacterController>();
        }

        private bool Throw(Vector3 push, Vector3 point)
        {
            if (IsDown || (health != null && health.IsDead)) return false;
            animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return false;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return false;
            hipsFrontLocal = hips.InverseTransformDirection(HumanoidRagdoll.BodyFront(animator));
            if (TryGetComponent(out PoseOverride pose)) pose.Halt();
            if (animator.TryGetComponent(out PoseOverride modelPose)) modelPose.Halt();
            HumanoidRagdoll.Result built = HumanoidRagdoll.Build(animator, Mass);
            if (built.Error != "")
            {
                Debug.LogWarning($"[PlayerKnockdown] no ragdoll: {built.Error}");
                return false;
            }
            parts.Clear();
            parts.AddRange(built.Bodies);
            muscles = new RagdollMuscles(animator, parts);
            bones.Clear();
            foreach (Transform t in hips.GetComponentsInChildren<Transform>(true))
                if (t != hips && t.GetComponent<Renderer>() == null) bones.Add(t);

            // Her controls go: the walk, the turn, the dodge, the lock and the powers. A thing she holds drops.
            if (powers != null)
            {
                if (powers.HeldLift != null) powers.HeldLift.Release(gameObject);
                powers.BreakCharge();
                powers.enabled = false;
            }
            if (lockOn != null) lockOn.enabled = false;
            if (tank != null)
            {
                tank.LockMovement(true);
                tankLocked = true;
                tank.enabled = false;
            }
            if (controller != null) controller.enabled = false;
            animator.enabled = false;
            if (health != null) health.SetDownGuard(true);

            int layer = LayerMask.NameToLayer("BodyPart");
            foreach (Rigidbody part in parts)
            {
                if (layer >= 0) part.gameObject.layer = layer;
                part.isKinematic = false;
                part.detectCollisions = true;
                part.interpolation = RigidbodyInterpolation.Interpolate;
                part.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                if (part.TryGetComponent(out CharacterJoint joint)) joint.enableProjection = true;
            }
            Throw(parts, push, point);
            LastPush = push;
            hipsAtStart = hips.position;
            downStart = Time.time;
            guardUntil = -1f;
            Current = Phase.Down;
            Knockdowns++;
            RunTelemetry.Event("player_knockdown", $"{parts.Count} bones, push {push.magnitude:0.0} m/s");
            return true;
        }

        private void FixedUpdate()
        {
            if (Current != Phase.Down || muscles == null) return;
            if (!muscles.Step(Time.time - downStart, MuscleFadeSeconds, LegFadeShare, MuscleStrength)) muscles = null;
        }

        private void Update()
        {
            if (Current == Phase.None)
            {
                if (guardUntil > 0f && Time.time >= guardUntil)
                {
                    guardUntil = -1f;
                    if (health != null) health.SetDownGuard(false);
                }
                return;
            }
            if (health != null && health.IsDead) { Abort(); return; }
            if (Current == Phase.Down)
            {
                float t = Time.time - downStart;
                float speed = parts.Count > 0 && parts[0] != null ? parts[0].linearVelocity.magnitude : 0f;
                if (t >= LieSeconds && (speed < SettleSpeed || t >= MaxLieSeconds)) StartGetUp();
            }
            else if (Current == Phase.GettingUp && Time.time - getUpStart >= GetUpSeconds)
            {
                Finish();
            }
        }

        private void LateUpdate()
        {
            if (Current != Phase.GettingUp || storedLocal == null) return;
            // The animator has posed the standing body in this frame: the floor pose blends into it.
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - getUpStart) / GetUpSeconds));
            for (int i = 0; i < bones.Count; i++)
                if (bones[i] != null) bones[i].localRotation = Quaternion.Slerp(storedLocal[i], bones[i].localRotation, w);
            hips.SetPositionAndRotation(Vector3.Lerp(storedHipsPosition, hips.position, w), Quaternion.Slerp(storedHipsRotation, hips.rotation, w));
        }

        /// <summary>The body lies still: the root goes under her hips, the bones become kinematic, and the animator takes over.</summary>
        private void StartGetUp()
        {
            LastThrowDistance = Flat(hips.position - hipsAtStart).magnitude;
            foreach (Rigidbody part in parts)
            {
                if (part == null) continue;
                part.isKinematic = true;
                part.detectCollisions = false;
            }
            // Her facing: along the body, from the hips to the feet when she lies on her back (she sits up over her legs), from the
            // hips to the head when she lies face down (she pushes up).
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform lFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot), rFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Vector3 feet = lFoot != null && rFoot != null ? 0.5f * (lFoot.position + rFoot.position) : hips.position - Vector3.up;
            bool onBack = hips.TransformDirection(hipsFrontLocal).y > 0f;
            Vector3 facing = Flat(onBack ? feet - hips.position : (head != null ? head.position : hips.position + transform.forward) - hips.position);
            if (facing.sqrMagnitude < 0.0001f) facing = Flat(transform.forward);
            Vector3 place = new Vector3(hips.position.x, transform.position.y, hips.position.z);
            int mask = ~LayerMask.GetMask("BodyPart", "Player", "Enemy", "Debris");
            if (Physics.Raycast(new Vector3(place.x, hips.position.y + 0.5f, place.z), Vector3.down, out RaycastHit floor, 4f, mask, QueryTriggerInteraction.Ignore))
                place.y = floor.point.y;

            // Move the root with the body held where it lies, then keep the pose to blend from.
            var worldPosition = new Vector3[bones.Count];
            var worldRotation = new Quaternion[bones.Count];
            for (int i = 0; i < bones.Count; i++)
                if (bones[i] != null) { worldPosition[i] = bones[i].position; worldRotation[i] = bones[i].rotation; }
            Vector3 hipsPosition = hips.position;
            Quaternion hipsRotation = hips.rotation;
            transform.SetPositionAndRotation(place, Quaternion.LookRotation(facing.normalized, Vector3.up));
            hips.SetPositionAndRotation(hipsPosition, hipsRotation);
            for (int i = 0; i < bones.Count; i++)
                if (bones[i] != null) bones[i].SetPositionAndRotation(worldPosition[i], worldRotation[i]);
            storedLocal = new Quaternion[bones.Count];
            for (int i = 0; i < bones.Count; i++) storedLocal[i] = bones[i] != null ? bones[i].localRotation : Quaternion.identity;
            storedHipsPosition = hips.position;
            storedHipsRotation = hips.rotation;
            RemoveRagdoll();
            animator.enabled = true;
            getUpStart = Time.time;
            Current = Phase.GettingUp;
            RunTelemetry.Event("player_getup", $"{(onBack ? "back" : "belly")}, thrown {LastThrowDistance:0.00} m");
        }

        /// <summary>She stands: her controls come back, the guard stays a moment longer.</summary>
        private void Finish()
        {
            storedLocal = null;
            Current = Phase.None;
            if (tank != null)
            {
                tank.enabled = true;
                if (tankLocked) tank.LockMovement(false);
                tankLocked = false;
                tank.Teleport(transform.position, transform.eulerAngles.y); // the controller back on, on the floor
            }
            else if (controller != null) controller.enabled = true;
            if (lockOn != null) lockOn.enabled = true;
            if (powers != null) powers.enabled = true;
            guardUntil = Time.time + GuardAfterSeconds;
            LastDownSeconds = Time.time - downStart;
            RunTelemetry.Event("player_up", $"{LastDownSeconds:0.00} s down");
        }

        /// <summary>Her death while she is down: PlayerDeathFall takes the body. The controls stay off; the guard goes.</summary>
        public void Abort()
        {
            if (!IsDown) return;
            Current = Phase.None;
            storedLocal = null;
            muscles = null;
            tankLocked = false;
            guardUntil = -1f;
            if (health != null) health.SetDownGuard(false);
            parts.Clear();
            RunTelemetry.Event("player_knockdown_abort", "");
        }

        /// <summary>The joints, the bodies and the colliders of the throw go: the standing body has none (as before the slap).</summary>
        private void RemoveRagdoll()
        {
            // The joints first (a body with a joint on it cannot go): CharacterJoints, and the ConfigurableJoints of the knee and
            // elbow hinges (HumanoidRagdoll.Hinge).
            foreach (Rigidbody part in parts)
            {
                if (part == null) continue;
                foreach (Joint joint in part.GetComponents<Joint>()) DestroyImmediate(joint);
            }
            foreach (Rigidbody part in parts)
            {
                if (part == null) continue;
                foreach (Collider c in part.GetComponents<Collider>())
                    if (c is CapsuleCollider || c is BoxCollider || c is SphereCollider) DestroyImmediate(c);
            }
            foreach (Rigidbody part in parts)
                if (part != null) DestroyImmediate(part);
            parts.Clear();
            muscles = null;
        }

        private void OnDisable()
        {
            if (health != null && Current == Phase.None && guardUntil > 0f) health.SetDownGuard(false);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
