using UnityEngine;
using GlorifiedBody.Characters;
using GlorifiedBody.Core;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// One pose for every power (DEMO_PLAN §2 rule 1, CANON round 320, 2026-11-21: "her pose when charging up should be closer
    /// to the one the symbol in orzabal does, and the xmen charles xavier ref ... does: that is, the palm extended and the
    /// other arm is contracter, the index and moiddle finger extended touching the side of her temple"). Before that,
    /// round of 2026-11-09 (Bruno: "her arm is obviously going through her head"): the aim arm out, the other arm down.
    /// The stance now:
    ///   the aim arm (the side of the target) reaches out near the height of the shoulder, on its own side of the body, the
    ///     elbow almost straight, the hand bent back with the palm to the target and the fingers open. It follows the aim (the
    ///     held thing, else the locked target, else ahead), but only inside that range: a target high over her (the brain at
    ///     its eye) does not bring the arm over her head;
    ///   the other arm bends up, the elbow out to its side, the fingertips on the side of her head at the temple, the
    ///     fingers up and the palm to her head (TouchTemple: a two-bone reach on the bones after the humanoid pose). On a rig
    ///     with finger bones the index and middle fingers stretch and the ring and little fingers curl (TempleFixed); her
    ///     T49 models have mitten hands with no finger bones, so there the whole hand touches with its tip;
    ///   the spine, the chest, the neck and the head lose the twist and the lean of the animation: she stands square to it.
    /// The muscles of the humanoid pose (as PleaHands), so the numbers fit every model she wears. A small solver aims the aim
    /// arm each frame (it measures the arm and steps two muscles). It eases in and out over the animation while she charges
    /// a power or holds a thing in the air. PsychicPowers adds it. PROPOSED: the numbers.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class PowerArm : MonoBehaviour
    {
        public const float EasePerSecond = 6f;
        private const float Probe = 0.05f;
        /// <summary>The aim arm's range, in degrees in her frame: the pitch, and the yaw toward the arm's own side.</summary>
        public const float PitchDown = -25f, PitchUp = 12f, YawAcross = -10f, YawOut = 75f;
        /// <summary>The yaw (degrees) past the middle that makes her change arms.</summary>
        public const float SwitchYaw = 12f;

        // The aim arm: the forearm straight, the palm down, the wrist straight, the fingers open (after "Right " or "Left ").
        // The hand bends up after the pose, on the bone (BendHandUp): the wrist muscle barely moved the mitten hands of the
        // models (2026-11-09, the side shot).
        private static readonly (string muscle, float value)[] AimFixed =
        {
            ("Shoulder Down-Up", 0.15f), ("Shoulder Front-Back", 0f), ("Arm Twist In-Out", 0f), ("Forearm Stretch", 1f),
            ("Forearm Twist In-Out", 0.7f), ("Hand Down-Up", 0f), ("Hand In-Out", 0f),
            ("Thumb 1 Stretched", 0.3f), ("Thumb 2 Stretched", 0.6f), ("Thumb 3 Stretched", 0.6f), ("Thumb Spread", 0.2f),
            ("Index 1 Stretched", 0.9f), ("Index 2 Stretched", 0.9f), ("Index 3 Stretched", 0.9f), ("Index Spread", 0f),
            ("Middle 1 Stretched", 0.9f), ("Middle 2 Stretched", 0.9f), ("Middle 3 Stretched", 0.9f), ("Middle Spread", 0f),
            ("Ring 1 Stretched", 0.9f), ("Ring 2 Stretched", 0.9f), ("Ring 3 Stretched", 0.9f), ("Ring Spread", 0f),
            ("Little 1 Stretched", 0.9f), ("Little 2 Stretched", 0.9f), ("Little 3 Stretched", 0.9f), ("Little Spread", 0f),
        };
        // The other arm, to the temple (round 320): the collarbone down (round 340, Bruno: "she should have the shoulders going
        // down so the forearm can go back to the head without looking weird"; it was a shrug), the forearm bent, the hand
        // straight. The bone reach (TouchTemple) finishes the arm. On a rig with finger bones: the index and middle fingers out, the ring and
        // little fingers and the thumb curled (-1 curls a finger in the humanoid muscles, +1 stretches it).
        private static readonly (string muscle, float value)[] TempleFixed =
        {
            ("Shoulder Down-Up", -0.4f), ("Shoulder Front-Back", 0f), ("Arm Twist In-Out", 0f), ("Forearm Stretch", -0.8f),
            ("Forearm Twist In-Out", 0f), ("Hand Down-Up", 0f), ("Hand In-Out", 0f),
            ("Thumb 1 Stretched", -0.6f), ("Thumb 2 Stretched", -0.8f), ("Thumb 3 Stretched", -0.8f), ("Thumb Spread", -0.3f),
            ("Index 1 Stretched", 0.9f), ("Index 2 Stretched", 0.9f), ("Index 3 Stretched", 0.9f), ("Index Spread", 0.1f),
            ("Middle 1 Stretched", 0.9f), ("Middle 2 Stretched", 0.9f), ("Middle 3 Stretched", 0.9f), ("Middle Spread", -0.1f),
            ("Ring 1 Stretched", -1f), ("Ring 2 Stretched", -1f), ("Ring 3 Stretched", -1f), ("Ring Spread", 0f),
            ("Little 1 Stretched", -1f), ("Little 2 Stretched", -1f), ("Little 3 Stretched", -1f), ("Little Spread", 0f),
        };
        /// <summary>The arm to the temple before the bone reach: the upper arm down and a little out (round 340).</summary>
        public const float TempleArmDownUp = -0.3f, TempleArmFrontBack = 0.1f;

        /// <summary>The temple on the skin of the head (MeasureHead, once for each model, the T27 Crown included): the height as
        /// a share of the head's height over the head bone (the mixamo head bone is at the base of the skull), the place from
        /// the back of the head to the front as a share of its depth, and the gap out from the skin for the fingers. On
        /// lucy_bare: the head skin is 35 cm over the bone, so the temple is about 19 cm over it, at the side of the Crown.
        /// PROPOSED.</summary>
        public const float TemplePad = 0.012f;

        /// <summary>
        /// The temple arm of one model (round 365, CANON, Bruno: "Own guard fingers"): the contact on the head skin (Height: a
        /// share of the head's height over the head bone; Depth: from the back of the head to the front), the way the fingers
        /// point (her frame: up, forward, in), the most the contact may go down the side of the head, and the elbow's line from
        /// the shoulder (her frame: out, up, forward). PROPOSED: the numbers.
        /// </summary>
        [System.Serializable]
        public struct TempleProfile
        {
            public float height, depth, maxDrop;
            public Vector3 fingers, elbow;
        }

        /// <summary>lucy_bare and every model with no profile of its own: the round 356 pose (the fingers up and back along the
        /// slant of the forearm, so the wrist sits in front of and under the contact).</summary>
        public static readonly TempleProfile BareTemple = new TempleProfile
        {
            height = 0.52f, depth = 0.55f, maxDrop = 0.10f,
            fingers = new Vector3(0.8f, -0.35f, 0.45f), elbow = new Vector3(0.12f, -0.33f, 0.94f),
        };
        /// <summary>lucy_guard (round 365): its own fingers and contact, so the hand stays at the temple and the forearm slants.
        /// From a sweep of 48 profiles (bot templesweep), checked in the test: the fingers less in to the head, the contact
        /// higher and further toward the front of the side of the helmet, the elbow's line lower, at most 4 cm down.</summary>
        public static readonly TempleProfile GuardTemple = new TempleProfile
        {
            height = 0.62f, depth = 0.70f, maxDrop = 0.04f,
            fingers = new Vector3(0.8f, -0.35f, 0.15f), elbow = new Vector3(0.12f, -0.6f, 0.94f),
        };
        /// <summary>The profile of the model she wears now (by its catalog class, LucyModel.Current).</summary>
        public static TempleProfile ProfileFor(string modelClass) => modelClass == "lucy_guard" ? GuardTemple : BareTemple;

        private TempleProfile temple = BareTemple;
        /// <summary>The temple profile in use (the bot's sweep sets it, then Refit).</summary>
        public TempleProfile Temple { get => temple; set { temple = value; Refit(); } }
        /// <summary>Measures the head and fits the contact again (a new profile).</summary>
        public void Refit()
        {
            headMeasured = false;
            right.dropFitted = left.dropFitted = false;
        }
        /// <summary>The temple when the model has no head skin to measure, in her frame from the head bone (metres): up,
        /// forward, out. PROPOSED.</summary>
        public static readonly Vector3 TempleFallback = new Vector3(0.17f, 0.03f, 0.09f);
        /// <summary>The way the fingers of the temple hand point (her frame: up, forward, in to the head) and the way its palm
        /// faces (in to the head, forward). PROPOSED.</summary>
        // Round 356: the fingers go on up and back along the slant of the forearm, so the wrist sits in front of and under the
        // contact and the elbow reaches forward and down.
        public static readonly Vector3 TemplePalm = new Vector3(0.85f, 0.35f, 0f);
        /// <summary>The temple elbow's pole from the shoulder (her frame: out, up, forward): in front of the body, under the
        /// shoulder, a little out, so the forearm rises from it to the temple (round 340, CANON, Bruno: "maybe by pointing the
        /// elbow more forward rather than at a 90 degree angle it'll look more natural", "it'll look more natural in both
        /// cases"; before, the elbow went out to the side). PROPOSED: the numbers.</summary>
        public static Vector3 TempleElbow => BareTemple.elbow; // round 356: well forward, a little under and out (the profiles hold it now)

        // Square to the target: the twist and the lean of the animation go.
        private static readonly string[] Upright =
        {
            "Spine Front-Back", "Spine Left-Right", "Spine Twist Left-Right", "Chest Front-Back", "Chest Left-Right",
            "Chest Twist Left-Right", "UpperChest Front-Back", "UpperChest Left-Right", "UpperChest Twist Left-Right",
            "Neck Nod Down-Up", "Neck Tilt Left-Right", "Neck Turn Left-Right", "Head Nod Down-Up", "Head Tilt Left-Right",
            "Head Turn Left-Right",
        };

        private sealed class Side
        {
            public int[] aimIndex, restIndex;
            public float[] aimValue, restValue;
            public int downUp, frontBack;
            public float aimDu = 0.3f, aimFb = -0.6f, restDu = TempleArmDownUp, restFb = TempleArmFrontBack;
            public Transform upperArm, lowerArm, hand;
            public int handDownUp;
            public bool calibrated;
            public Vector3 palmLocal; // the palm's normal in the hand bone's frame, measured once on the model
            public Vector3 fingersLocal; // the line of the fingers in the hand bone's frame (the wrist straight), measured with it
            public Vector3 tipLocal; // the hand bone to the fingertip, by the hand bone's turn (world lengths), measured with it
            public Vector3 templeLocal; // the temple of this side, from the head bone by the head bone's turn (MeasureHead)
            public float templeDrop; // how far down the side of the head the contact goes on this model (FitTempleDrop), metres
            public bool dropFitted;
            public float outward; // +1 right, -1 left: the yaw toward this arm's own side
        }

        public float Weight { get; private set; }
        /// <summary>The angle between the aim arm (shoulder to hand) and its aim inside its range, in degrees (the tests).</summary>
        public float AimError { get; private set; } = 180f;
        public Vector3 AimPoint { get; private set; }
        public Vector2 AimAngles { get; private set; }
        /// <summary>The hands now (the tests): the aim hand, the other hand, and the head.</summary>
        public Vector3 AimHand => arm.hand.position;
        public Vector3 RestHand => Other.hand.position;
        public Vector3 Head => head != null ? head.position : transform.position + Vector3.up * 1.6f;
        public Vector3 AimShoulder => arm.upperArm.position;
        /// <summary>The bend of the aim elbow in degrees (0 straight), and the reach as a share of the arm's length (the tests).</summary>
        public float ElbowBend => arm.lowerArm != null ? Vector3.Angle(arm.lowerArm.position - arm.upperArm.position, arm.hand.position - arm.lowerArm.position) : 0f;
        public float Reach => arm.lowerArm != null
            ? Vector3.Distance(arm.upperArm.position, arm.hand.position) / (Vector3.Distance(arm.upperArm.position, arm.lowerArm.position) + Vector3.Distance(arm.lowerArm.position, arm.hand.position))
            : 1f;
        /// <summary>The arm she raises now: true for the left one (the tests).</summary>
        public bool LeftArm => arm == left;

        private PsychicPowers powers;
        private LockOnController lockOn;
        private Health health;
        private Animator animator;
        private HumanPoseHandler handler;
        private HumanPose pose;
        private Transform hips, head;
        private readonly Side right = new Side { outward = 1f }, left = new Side { outward = -1f };
        private Side arm;
        private int[] uprightIndex;
        private float[] basePose;

        private Side Other => arm == right ? left : right;

        private void Awake()
        {
            powers = GetComponent<PsychicPowers>();
            lockOn = GetComponent<LockOnController>();
            health = GetComponentInChildren<Health>();
            foreach ((Side side, string name) in new[] { (right, "Right "), (left, "Left ") })
            {
                Resolve(AimFixed, name, out side.aimIndex, out side.aimValue);
                Resolve(TempleFixed, name, out side.restIndex, out side.restValue);
                side.downUp = System.Array.IndexOf(HumanTrait.MuscleName, name + "Arm Down-Up");
                side.frontBack = System.Array.IndexOf(HumanTrait.MuscleName, name + "Arm Front-Back");
                side.handDownUp = System.Array.IndexOf(HumanTrait.MuscleName, name + "Hand Down-Up");
            }
            var upright = new System.Collections.Generic.List<int>();
            foreach (string m in Upright)
            {
                int i = System.Array.IndexOf(HumanTrait.MuscleName, m);
                if (i >= 0) upright.Add(i);
            }
            uprightIndex = upright.ToArray();
            arm = right;
        }

        // The muscles of one side by name; a name the humanoid does not have (a finger of a rig with none) is skipped.
        private static void Resolve((string muscle, float value)[] set, string side, out int[] indices, out float[] values)
        {
            var i = new System.Collections.Generic.List<int>();
            var v = new System.Collections.Generic.List<float>();
            foreach ((string muscle, float value) in set)
            {
                int index = System.Array.IndexOf(HumanTrait.MuscleName, side + muscle);
                if (index < 0) continue;
                i.Add(index);
                v.Add(value);
            }
            indices = i.ToArray();
            values = v.ToArray();
        }

        private void OnDestroy() => handler?.Dispose();

        private bool Bind()
        {
            Animator now = GetComponentInChildren<Animator>();
            if (now == animator && handler != null) return true;
            handler?.Dispose();
            handler = null;
            animator = now;
            if (animator == null || !animator.isHuman || animator.avatar == null) return false;
            handler = new HumanPoseHandler(animator.avatar, animator.transform);
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            right.upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            right.hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            right.lowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            left.lowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            right.calibrated = left.calibrated = false; // a new model: measure its palms again
            right.dropFitted = left.dropFitted = false;
            headMeasured = false; // and its head
            temple = ProfileFor(GlorifiedBody.Characters.LucyModel.Current(gameObject)); // round 365: the model's own temple arm
            left.upperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            left.hand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            return right.upperArm != null && right.hand != null && left.upperArm != null && left.hand != null;
        }

        private bool Active => powers != null && (powers.ShownCharge > 0f || powers.SargonFiring || powers.Deflecting || (lockOn != null && lockOn.HeldThing != null)); // mk_sargon: the pose while the bolts go; the laser deflect: the palm to the stream

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            // At time scale 0 (the photo mode, the pause) the Animator still writes its own pose each frame: the weight holds and
            // the pose goes on, so a frozen frame keeps her arm up (Bruno, 2026-12-06: "she's just standing there").
            if (dt > 0f) Weight = Mathf.MoveTowards(Weight, Active && (health == null || !health.IsDead) ? 1f : 0f, dt * EasePerSecond);
            if (Weight <= 0.001f || !Bind() || !animator.enabled) return;

            AimPoint = Target();
            // The arm on the target's side, with a dead zone in the middle.
            float side = Angles(AimPoint - (right.upperArm.position + left.upperArm.position) * 0.5f).x;
            Side wanted = side < -SwitchYaw ? left : side > SwitchYaw ? right : arm;
            if (wanted != arm) { arm = wanted; Weight = Mathf.Min(Weight, 0.3f); } // a short ease into the other arm

            Vector3 at = hips != null ? hips.position : Vector3.zero;
            Quaternion turn = hips != null ? hips.rotation : Quaternion.identity;
            handler.GetHumanPose(ref pose);
            if (basePose == null || basePose.Length != pose.muscles.Length) basePose = new float[pose.muscles.Length];
            System.Array.Copy(pose.muscles, basePose, pose.muscles.Length);
            if (!right.calibrated) Calibrate(right);
            if (!left.calibrated) Calibrate(left);
            if (!headMeasured)
            {
                Compose(1f); // the head square to the body, as in the pose
                if (hips != null) hips.SetPositionAndRotation(at, turn);
                MeasureHead();
            }
            if (!Other.dropFitted && Other.calibrated)
            {
                Compose(1f); // this side as the temple arm, at full weight
                if (hips != null) hips.SetPositionAndRotation(at, turn);
                FitTempleDrop(Other);
            }

            // The aim inside the arm's range, then one step of the solver for each arm.
            Vector2 raw = Angles(AimPoint - arm.upperArm.position);
            float yawOut = raw.x * arm.outward;
            AimAngles = new Vector2(Mathf.Clamp(yawOut, YawAcross, YawOut) * arm.outward, Mathf.Clamp(raw.y, PitchDown, PitchUp));
            Solve(arm, true, AimAngles);

            // The pose of this frame, by the weight over the animation.
            Compose(Weight);
            if (hips != null) hips.SetPositionAndRotation(at, turn);
            BendHandUp();
            TouchTemple(Other);
            AimError = Vector3.Angle(arm.hand.position - arm.upperArm.position, Direction(AimAngles));
        }

        // One Gauss-Newton step on the two arm muscles of a side: the arm's direction (shoulder to hand) toward the wanted
        // yaw and pitch. The probes measure how each muscle moves it on this rig.
        private void Solve(Side s, bool aiming, Vector2 want)
        {
            ref float du = ref (aiming ? ref s.aimDu : ref s.restDu);
            ref float fb = ref (aiming ? ref s.aimFb : ref s.restFb);
            Vector2 now = Measure(s, du, fb);
            Vector2 dDu = (Measure(s, du + Probe, fb) - now) / Probe;
            Vector2 dFb = (Measure(s, du, fb + Probe) - now) / Probe;
            Vector2 error = new Vector2(Mathf.DeltaAngle(now.x, want.x), want.y - now.y);
            float det = dDu.x * dFb.y - dFb.x * dDu.y;
            if (Mathf.Abs(det) <= 1e-3f) return;
            float stepDu = (error.x * dFb.y - dFb.x * error.y) / det;
            float stepFb = (dDu.x * error.y - error.x * dDu.y) / det;
            du = Mathf.Clamp(du + Mathf.Clamp(stepDu, -0.2f, 0.2f) * 0.7f, -1f, 1f);
            fb = Mathf.Clamp(fb + Mathf.Clamp(stepFb, -0.2f, 0.2f) * 0.7f, -1f, 1f);
        }

        // The arm of one side at two muscle values, the rest of the stance at full weight: its direction as yaw and pitch.
        private Vector2 Measure(Side s, float du, float fb)
        {
            Vector3 at = hips != null ? hips.position : Vector3.zero;
            Quaternion turn = hips != null ? hips.rotation : Quaternion.identity;
            float keepDu = s == arm ? s.aimDu : s.restDu, keepFb = s == arm ? s.aimFb : s.restFb;
            if (s == arm) { s.aimDu = du; s.aimFb = fb; } else { s.restDu = du; s.restFb = fb; }
            Compose(1f);
            if (s == arm) { s.aimDu = keepDu; s.aimFb = keepFb; } else { s.restDu = keepDu; s.restFb = keepFb; }
            if (hips != null) hips.SetPositionAndRotation(at, turn);
            return Angles(s.hand.position - s.upperArm.position);
        }

        // The stance over the animation by a weight: the torso and head square, the aim arm, the other arm at rest.
        private void Compose(float weight)
        {
            for (int i = 0; i < pose.muscles.Length; i++) pose.muscles[i] = basePose[i];
            foreach (int i in uprightIndex) pose.muscles[i] = Mathf.Lerp(basePose[i], 0f, weight);
            Side rest = Other;
            Set(arm.aimIndex, arm.aimValue, weight);
            Set(rest.restIndex, rest.restValue, weight);
            pose.muscles[arm.downUp] = Mathf.Lerp(basePose[arm.downUp], arm.aimDu, weight);
            pose.muscles[arm.frontBack] = Mathf.Lerp(basePose[arm.frontBack], arm.aimFb, weight);
            pose.muscles[rest.downUp] = Mathf.Lerp(basePose[rest.downUp], rest.restDu, weight);
            pose.muscles[rest.frontBack] = Mathf.Lerp(basePose[rest.frontBack], rest.restFb, weight);
            handler.SetHumanPose(ref pose);
        }

        /// <summary>Where the fingers of the aim hand point now (the tests): up, for the stop of a hand.</summary>
        public Vector3 Fingers { get; private set; }
        /// <summary>The angle between the palm and the line to the target (the tests). Below 0: the rig has no finger bones.</summary>
        public float PalmError { get; private set; } = -1f;
        /// <summary>The palm of the aim hand is measured on this model (Calibrate).</summary>
        public bool KnowsPalm => arm.calibrated;

        // The stop of a hand: the fingers from the line of the arm to straight up (the part of world up square to the arm),
        // the palm to the target. On the bone, after the pose, by the weight.
        private void BendHandUp()
        {
            if (arm.lowerArm == null) return;
            Vector3 along = (arm.hand.position - arm.lowerArm.position).normalized;
            Vector3 fingersLocal = Quaternion.Inverse(arm.hand.rotation) * along; // the wrist is straight: the fingers go on the arm's line
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, along);
            if (up.sqrMagnitude < 1e-4f) return; // the arm straight up: nothing to bend to
            Quaternion bend = Quaternion.FromToRotation(along, up.normalized);
            arm.hand.rotation = Quaternion.Slerp(arm.hand.rotation, bend * arm.hand.rotation, Weight);
            Fingers = arm.hand.rotation * fingersLocal;

            // Then the palm to the target: a turn of the hand around its fingers (Bruno, 2026-11-09, the front shot: "she's
            // meant to have palm facing forward"; the bend alone left it facing her head).
            if (!KnowsPalm) { PalmError = -1f; return; }
            Vector3 toward = Vector3.ProjectOnPlane(Direction(AimAngles), Fingers);
            if (toward.sqrMagnitude < 1e-4f) return;
            float turn = Vector3.SignedAngle(Palm(), toward.normalized, Fingers.normalized);
            arm.hand.rotation = Quaternion.AngleAxis(turn * Weight, Fingers.normalized) * arm.hand.rotation;
            PalmError = Vector3.Angle(Palm(), Direction(AimAngles));
        }

        private Vector3 Palm() => (arm.hand.rotation * arm.palmLocal).normalized;

        /// <summary>The direction a wrist bend down moves the fingers to: down flexes the hand, so the fingers go to the palm.
        /// Measured once on each model (the models have mitten hands with no finger bones), in the hand bone's frame.</summary>
        public const float PalmProbe = -0.6f;

        private void Calibrate(Side s)
        {
            if (s.lowerArm == null || s.handDownUp < 0) return;
            Vector3 at = hips != null ? hips.position : Vector3.zero;
            Quaternion turn = hips != null ? hips.rotation : Quaternion.identity;
            for (int i = 0; i < pose.muscles.Length; i++) pose.muscles[i] = basePose[i];
            pose.muscles[s.handDownUp] = 0f;
            handler.SetHumanPose(ref pose);
            Quaternion straight = s.hand.rotation;
            Vector3 fingersLocal = Quaternion.Inverse(straight) * (s.hand.position - s.lowerArm.position).normalized;
            pose.muscles[s.handDownUp] = PalmProbe;
            handler.SetHumanPose(ref pose);
            Vector3 moved = s.hand.rotation * fingersLocal - straight * fingersLocal;
            if (hips != null) hips.SetPositionAndRotation(at, turn);
            if (moved.sqrMagnitude < 1e-6f) return;
            s.palmLocal = Quaternion.Inverse(straight) * moved.normalized;
            s.fingersLocal = fingersLocal;
            s.tipLocal = MeasureTip(s, fingersLocal);
            s.calibrated = true;
        }

        /// <summary>The hand bone to the fingertip (the skin point farthest along the fingers), by the hand bone's turn, in world
        /// lengths. From the skinned meshes bound to the hand bone; with no mesh data, 0.75 of the forearm along the fingers.</summary>
        private Vector3 MeasureTip(Side s, Vector3 fingersLocal)
        {
            float best = float.NegativeInfinity;
            Vector3 tipWorld = Vector3.zero;
            foreach (SkinnedMeshRenderer skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = skin.sharedMesh;
                Transform[] bones = skin.bones;
                int bone = bones != null ? System.Array.IndexOf(bones, s.hand) : -1;
                if (mesh == null || bone < 0 || bone >= mesh.bindposes.Length) continue;
                Vector3[] vertices;
                BoneWeight[] weights;
                try { vertices = mesh.vertices; weights = mesh.boneWeights; }
                catch (System.Exception) { continue; } // a mesh with no read access in a player
                if (vertices.Length == 0 || weights.Length != vertices.Length) continue;
                Matrix4x4 bind = mesh.bindposes[bone];
                for (int v = 0; v < vertices.Length; v++)
                {
                    BoneWeight w = weights[v];
                    if (w.boneIndex0 != bone || w.weight0 < 0.5f) continue;
                    Vector3 world = s.hand.TransformPoint(bind.MultiplyPoint3x4(vertices[v]));
                    float along = Vector3.Dot(Quaternion.Inverse(s.hand.rotation) * (world - s.hand.position), fingersLocal);
                    if (along > best) { best = along; tipWorld = world; }
                }
            }
            if (best > 0.02f) return Quaternion.Inverse(s.hand.rotation) * (tipWorld - s.hand.position);
            float forearm = s.lowerArm != null ? Vector3.Distance(s.lowerArm.position, s.hand.position) : 0.25f;
            return fingersLocal * (0.75f * forearm);
        }

        private bool headMeasured;

        /// <summary>The head skin in her frame from the head bone: the top, and at the temple's height the sides and the depth.
        /// Each side's temple goes into the head bone's frame, so it follows the head. With no skin: TempleFallback.</summary>
        private void MeasureHead()
        {
            headMeasured = true;
            if (head == null) return;
            Vector3 f = transform.forward, u = transform.up, r = transform.right;
            var points = new System.Collections.Generic.List<Vector3>();
            foreach (SkinnedMeshRenderer skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = skin.sharedMesh;
                int bone = skin.bones != null ? System.Array.IndexOf(skin.bones, head) : -1;
                if (mesh == null || bone < 0 || bone >= mesh.bindposes.Length) continue;
                Vector3[] vertices;
                BoneWeight[] weights;
                try { vertices = mesh.vertices; weights = mesh.boneWeights; }
                catch (System.Exception) { continue; }
                if (vertices.Length == 0 || weights.Length != vertices.Length) continue;
                Matrix4x4 bind = mesh.bindposes[bone];
                for (int v = 0; v < vertices.Length; v++)
                {
                    if (weights[v].boneIndex0 != bone || weights[v].weight0 < 0.5f) continue;
                    Vector3 d = head.TransformPoint(bind.MultiplyPoint3x4(vertices[v])) - head.position;
                    points.Add(new Vector3(Vector3.Dot(d, r), Vector3.Dot(d, u), Vector3.Dot(d, f)));
                }
            }
            float top = 0f, bottom = 0f, back = float.PositiveInfinity, front = float.NegativeInfinity;
            foreach (Vector3 p in points) { top = Mathf.Max(top, p.y); bottom = Mathf.Min(bottom, p.y); }
            HeadBottom = bottom;
            float y = temple.height * top, band = 0.12f * top;
            foreach (Vector3 p in points)
                if (Mathf.Abs(p.y - y) <= band) { back = Mathf.Min(back, p.z); front = Mathf.Max(front, p.z); }
            foreach (Side s in new[] { right, left })
            {
                Vector3 local = new Vector3(TempleFallback.z * s.outward, TempleFallback.x, TempleFallback.y);
                if (points.Count > 50 && top > 0.1f && front > back)
                {
                    float z = Mathf.Lerp(back, front, temple.depth), depth = front - back;
                    float side = 0f;
                    foreach (Vector3 p in points)
                        if (Mathf.Abs(p.y - y) <= band && Mathf.Abs(p.z - z) <= 0.2f * depth) side = Mathf.Max(side, p.x * s.outward);
                    if (side > 0.03f) local = new Vector3((side + TemplePad) * s.outward, y, z);
                }
                s.templeLocal = Quaternion.Inverse(head.rotation) * (r * local.x + u * local.y + f * local.z);
            }
            HeadTop = top;
        }

        /// <summary>
        /// The temple elbow (round 356, Bruno: "elbow forward and forearm going down and at an angle as well"): the elbow sits
        /// in front of the chest and under the shoulder, on the line TempleElbow from the shoulder at the length of the upper
        /// arm; the forearm slants down from the temple to it. A forearm cannot reach that elbow from the temple itself, so the
        /// contact goes down the side of the head (1 cm steps, up to MaxTempleDrop) to the drop where the reach puts the elbow
        /// nearest that point. Measured once for each model and side. PROPOSED.
        /// </summary>
        public float MaxTempleDrop => temple.maxDrop; // lucy_bare 10 cm (round 356), lucy_guard 4 cm (round 365)
        /// <summary>The drop of the temple contact on the temple side now, metres (the tests and the bot).</summary>
        public float TempleDrop => Other.templeDrop;
        /// <summary>The angle between the temple forearm (elbow to wrist) and straight up, degrees (the tests).</summary>
        public float TempleForearmFromVertical { get; private set; }

        private void FitTempleDrop(Side s)
        {
            s.dropFitted = true;
            s.templeDrop = 0f;
            if (s.lowerArm == null || head == null || !s.calibrated) return;
            float keep = Weight;
            Weight = 1f;
            Quaternion upper0 = s.upperArm.localRotation, lower0 = s.lowerArm.localRotation, hand0 = s.hand.localRotation;
            Vector3 f = transform.forward, u = transform.up, r = transform.right * s.outward;
            float upper = Vector3.Distance(s.upperArm.position, s.lowerArm.position);
            Vector3 way = (r * temple.elbow.x + u * temple.elbow.y + f * temple.elbow.z).normalized;
            float best = float.PositiveInfinity, bestDrop = 0f;
            for (float drop = 0f; drop <= MaxTempleDrop + 1e-4f; drop += 0.01f)
            {
                s.templeDrop = drop;
                TouchTemple(s);
                float miss = Vector3.Distance(s.lowerArm.position, s.upperArm.position + way * upper);
                s.upperArm.localRotation = upper0;
                s.lowerArm.localRotation = lower0;
                s.hand.localRotation = hand0;
                if (miss < best - 0.002f) { best = miss; bestDrop = drop; }
            }
            s.templeDrop = bestDrop;
            Weight = keep;
        }

        /// <summary>The lowest point of the head skin under the head bone (the helmet's lower edge), metres, negative (the tests).</summary>
        public float HeadBottom { get; private set; }
        /// <summary>The fingertip's height over the helmet's lower edge, metres (the tests: the temple, not the jaw or the collar).</summary>
        public float TempleTipOverHeadBottom => head != null ? Vector3.Dot(TempleTip - head.position, transform.up) - HeadBottom : 0f;
        /// <summary>The fingertip's height over the head bone as a share of the head's height (the tests: the temple, not the jaw).</summary>
        public float TempleTipHeightShare => head != null && HeadTop > 0.01f ? Vector3.Dot(TempleTip - head.position, transform.up) / HeadTop : 0f;

        /// <summary>The height of the head skin over the head bone, as measured (the tests).</summary>
        public float HeadTop { get; private set; }

        /// <summary>The temple hand now (the tests): its fingertip, the temple point it reaches for, and its elbow.</summary>
        public Vector3 TempleTip { get; private set; }
        public Vector3 TemplePoint { get; private set; }
        public Vector3 TempleElbowNow => Other.lowerArm != null ? Other.lowerArm.position : Other.hand.position;
        public Vector3 TempleShoulder => Other.upperArm.position;
        /// <summary>The gap between the fingertip and the temple point, in metres (the tests).</summary>
        public float TempleGap => Vector3.Distance(TempleTip, TemplePoint);
        /// <summary>The angle between the temple hand's fingers and straight up (the tests).</summary>
        public float TempleFingersUp { get; private set; } = 180f;

        // The other arm to the temple (round 320): after the humanoid pose, a two-bone reach on the bones puts the fingertip
        // on the side of her head, the elbow out to its side, the fingers up, the palm to her head. By the weight.
        private void TouchTemple(Side s)
        {
            if (s.lowerArm == null || head == null || !s.calibrated) return;
            Vector3 f = transform.forward, u = transform.up, r = transform.right * s.outward;
            float upper = Vector3.Distance(s.upperArm.position, s.lowerArm.position);
            float lower = Vector3.Distance(s.lowerArm.position, s.hand.position);
            float size = upper + lower;
            TemplePoint = head.position + head.rotation * s.templeLocal - u * s.templeDrop;

            // The hand's turn: its fingers and its palm to the wanted ways.
            Vector3 fingers = (u * temple.fingers.x + f * temple.fingers.y - r * temple.fingers.z).normalized;
            Vector3 palm = Vector3.ProjectOnPlane(-r * TemplePalm.x + f * TemplePalm.y, fingers).normalized;
            Vector3 palmLocal = Vector3.ProjectOnPlane(s.palmLocal, s.fingersLocal).normalized;
            Quaternion hand = Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(Quaternion.LookRotation(s.fingersLocal, palmLocal));
            Vector3 wrist = TemplePoint - hand * s.tipLocal;

            Quaternion upper0 = s.upperArm.localRotation, lower0 = s.lowerArm.localRotation, hand0 = s.hand.localRotation;
            Vector3 pole = s.upperArm.position + (r * temple.elbow.x + u * temple.elbow.y + f * temple.elbow.z) * size;
            TwoBone(s, upper, lower, wrist, pole);
            s.hand.rotation = hand;
            // Half of the hand's twist about the forearm goes to the forearm, so the wrist does not wring.
            Vector3 axis = (s.hand.position - s.lowerArm.position).normalized;
            Quaternion twist = Twist(hand * Quaternion.Inverse(s.lowerArm.rotation * hand0), axis); // the turn past a straight wrist
            s.lowerArm.rotation = Quaternion.Slerp(Quaternion.identity, twist, 0.5f) * s.lowerArm.rotation;
            s.hand.rotation = hand;

            Quaternion upper1 = s.upperArm.localRotation, lower1 = s.lowerArm.localRotation, hand1 = s.hand.localRotation;
            s.upperArm.localRotation = Quaternion.Slerp(upper0, upper1, Weight);
            s.lowerArm.localRotation = Quaternion.Slerp(lower0, lower1, Weight);
            s.hand.localRotation = Quaternion.Slerp(hand0, hand1, Weight);
            TempleTip = s.hand.position + s.hand.rotation * s.tipLocal;
            TempleFingersUp = Vector3.Angle(s.hand.rotation * s.fingersLocal, Vector3.up);
            TempleForearmFromVertical = Vector3.Angle(s.hand.position - s.lowerArm.position, Vector3.up);
        }

        /// <summary>The part of a turn about an axis (the swing-twist split).</summary>
        private static Quaternion Twist(Quaternion q, Vector3 axis)
        {
            Vector3 v = new Vector3(q.x, q.y, q.z);
            Vector3 p = Vector3.Project(v, axis);
            Quaternion t = new Quaternion(p.x, p.y, p.z, q.w);
            float m = Mathf.Sqrt(t.x * t.x + t.y * t.y + t.z * t.z + t.w * t.w);
            if (m < 1e-6f) return Quaternion.identity;
            if (t.w < 0f) m = -m; // the short way round
            return new Quaternion(t.x / m, t.y / m, t.z / m, t.w / m);
        }

        /// <summary>The two-bone reach (as ChokeHold): the elbow bends toward the pole, the wrist goes to the goal.</summary>
        private static void TwoBone(Side s, float l1, float l2, Vector3 goal, Vector3 pole)
        {
            Vector3 a = s.upperArm.position;
            Vector3 toGoal = goal - a;
            float d = Mathf.Clamp(toGoal.magnitude, Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.001f);
            Vector3 dir = toGoal.sqrMagnitude > 1e-8f ? toGoal.normalized : Vector3.up;
            Vector3 bend = Vector3.ProjectOnPlane(pole - a, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
            bend.Normalize();
            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            Vector3 elbow = a + l1 * (dir * cosA + bend * Mathf.Sqrt(1f - cosA * cosA));
            AimBone(s.upperArm, s.lowerArm.position - a, elbow - a);
            AimBone(s.lowerArm, s.hand.position - s.lowerArm.position, a + dir * d - s.lowerArm.position);
        }

        private static void AimBone(Transform bone, Vector3 now, Vector3 want)
        {
            if (now.sqrMagnitude < 1e-8f || want.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(now, want) * bone.rotation;
        }

        private void Set(int[] indices, float[] values, float weight)
        {
            for (int k = 0; k < indices.Length; k++) pose.muscles[indices[k]] = Mathf.Lerp(basePose[indices[k]], values[k], weight);
        }

        private Vector3 Target()
        {
            if (powers != null && powers.Deflecting) return powers.DeflectSource; // the dome: the palm to the stream (rounds 407, 408)
            if (lockOn != null && lockOn.HeldThing != null) return lockOn.HeldThing.position; // mk_orzabal: the arm follows the floater
            if (lockOn != null && lockOn.CurrentTarget != null) return lockOn.CurrentTarget.GetLockPoint();
            return transform.position + Vector3.up * Body.ChestHeight + transform.forward * 3f;
        }

        private Vector2 Angles(Vector3 world)
        {
            Vector3 local = transform.InverseTransformDirection(world.normalized);
            return new Vector2(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg);
        }

        private Vector3 Direction(Vector2 yawPitch)
        {
            float yaw = yawPitch.x * Mathf.Deg2Rad, pitch = yawPitch.y * Mathf.Deg2Rad;
            return transform.TransformDirection(new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch)));
        }
    }
}
