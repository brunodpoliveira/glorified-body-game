using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Combat;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The choke of mk_orzabal (Bruno, 2026-11-18: "an enemy just ragdolls, but that doesn't look very cool. what they should do
    /// is to be set upright and holding their throat like in ref pics; bonus points if they kick their legs and move their arms
    /// (like trying to undo the chokehold) ... animation should be programmed so it can be set randomly, to avoid the same canned
    /// animation each time"). The references: ~/MEGA/glorified/reference/generic/other/orzabal_choke_*.
    ///
    /// While the lift holds a body (EnemyRagdoll.State.Held), this pose replaces the limp hang: the body hangs upright and turns to
    /// face her, the hands go to the throat, the head tips back, the legs kick, and the arms try to pry the grip off. No clip: each
    /// frame starts from the muscle-zero pose of the humanoid (the same on every rig), then every segment is aimed in the frame of
    /// the body (up, toward her, to the right), and the arms reach their targets with a two-bone IK. So one set of numbers fits
    /// every figure.
    ///
    /// The variety: each lift takes the next of 12 variants from a shuffled bag (4 leg patterns x 3 temperaments), never the same
    /// variant twice in a row, plus its own tempo, kick size, head angle and lead arm. The temperament picks the arm beats: every
    /// 1 to 2.6 s the arms take a new action (clutch the throat, pry at the grip, reach out to her, flail). The struggle is strong
    /// at first and weakens over the hold, with bursts. A hand that holds a gun, a baton or a shield (a renderer on the forearm or
    /// the hand) does not go to the throat: it hangs and swings with the item. A throw makes the body limp for the flight
    /// (EnemyRagdoll.LoosenHold), and every other ending (the release, the slam) drops it limp as before. Numbers PROPOSED.
    /// </summary>
    [DefaultExecutionOrder(50)] // after every pose script (PleaHands 10, Tremble 20, EnemyGun 30): the choke has the last word
    public sealed class ChokeHold : MonoBehaviour
    {
        public enum Arm { Clutch, Pry, Reach, Flail, Hang }
        public enum Legs { Bicycle, Flutter, Thrash, Dangle }
        public enum Temper { Clutcher, Fighter, Reacher }

        private const float EaseSeconds = 0.25f;     // from the pose at the lift start to the choke
        private const float TurnDegrees = 300f;      // a second: the body turns to face her
        private const float FadeStart = 2.5f, FadeEnd = 9f, WeakShare = 0.35f; // seconds, and the struggle left at the end
        private const float HandSmooth = 0.07f;      // s: the hands follow their targets
        private const float NeckRadius = 0.065f;     // m: the throat in front of the neck line
        private const float FloorSkin = 0.04f;       // m: the feet stay this far over the floor
        public const float MaxPoint = 25f;           // degrees: the toes point down at most this far from standing (a boot is stiff)

        public bool On { get; private set; }
        public Legs LegPattern { get; private set; }
        public Temper Temperament { get; private set; }
        /// <summary>The left leg's standing ankle (shin line to foot line), averaged from the animation.</summary>
        /// <summary>The frames the standing ankle was sampled (a test reads it).</summary>
        public int AnkleSamples { get; private set; }
        public float RestAnkle => leftLeg != null ? leftLeg.restAnkle : 95f;
        public Arm LeftAction => left != null ? left.action : Arm.Clutch;
        public Arm RightAction => right != null ? right.action : Arm.Clutch;
        /// <summary>The struggle now, 0..1 (strong at the start, weak late, with bursts).</summary>
        public float Struggle { get; private set; }
        /// <summary>The mid point of the throat (the tests measure the hands to it).</summary>
        public Vector3 Throat { get; private set; }
        /// <summary>True when the rig has every bone the choke needs.</summary>
        public bool Ready => handler != null && hips != null && neck != null && head != null && spineChain.Count > 0
                             && left != null && right != null && leftLeg != null && rightLeg != null;
        public static int Begins { get; private set; }

        private sealed class Limb
        {
            public Transform upper, lower, end, tip;   // shoulder, elbow, hand, middle knuckle (or hip, knee, foot, toes)
            public Transform index, little;            // the palm's width (the hand's roll)
            public float side;                         // -1 left, +1 right
            public bool busy;                          // the hand holds an item
            public Arm action;
            public Vector3 goal, goalVelocity;
            public float upperLength, lowerLength;
            public float restAnkle = 95f;              // a leg: the angle of the shin line to the foot line, standing (WatchAnkle)
            public float bindAnkle = 95f;              // the same in the rest pose (Awake)
        }

        private Animator animator;
        private HumanPoseHandler handler;
        private HumanPose pose;
        private Transform hips, neck, head;
        private readonly List<Transform> spineChain = new List<Transform>(); // the spine, the chest, the upper chest, then the neck
        private Limb left, right, leftLeg, rightLeg;
        private Vector3 hipsRestPosition;   // in the root's space, from the rest pose (upright, facing the root's forward)
        private Quaternion hipsRestRotation;
        private Vector3 faceLocal;          // the face direction in the head's space
        private bool[] fingerMuscle;

        private readonly List<Transform> bones = new List<Transform>();
        private Quaternion[] startLocal;
        private Vector3 startHipsPosition;  // in the root's space
        private Quaternion startHipsRotation;
        private float[] startMuscles;

        private Transform holder;
        private float startTime, yaw, phase, nextBeat, burstUntil, nextBurst;
        // The variant of this lift.
        private float tempo, kick, chinUp, lean, seed;
        private bool leadLeft;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            if (animator == null || !animator.isHuman || animator.avatar == null) return;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            foreach (HumanBodyBones b in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
            {
                Transform t = animator.GetBoneTransform(b);
                if (t != null) spineChain.Add(t);
            }
            if (neck != null) spineChain.Add(neck);
            left = MakeArm(true);
            right = MakeArm(false);
            leftLeg = MakeLeg(true);
            rightLeg = MakeLeg(false);
            if (hips == null || head == null || neck == null) return;
            handler = new HumanPoseHandler(animator.avatar, transform);
            hipsRestPosition = transform.InverseTransformPoint(hips.position);
            hipsRestRotation = Quaternion.Inverse(transform.rotation) * hips.rotation;
            faceLocal = Quaternion.Inverse(head.rotation) * transform.forward;
            fingerMuscle = new bool[HumanTrait.MuscleCount];
            for (int i = 0; i < HumanTrait.MuscleCount; i++)
            {
                string m = HumanTrait.MuscleName[i];
                fingerMuscle[i] = m.Contains("Thumb") || m.Contains("Index") || m.Contains("Middle") || m.Contains("Ring") || m.Contains("Little");
            }
            for (int b = 0; b < (int)HumanBodyBones.LastBone; b++)
            {
                Transform t = animator.GetBoneTransform((HumanBodyBones)b);
                if (t != null && t != hips) bones.Add(t);
            }
            startLocal = new Quaternion[bones.Count];
        }

        private void OnDestroy() => handler?.Dispose();

        private Limb MakeArm(bool isLeft)
        {
            Transform upper = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform lower = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hand = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (upper == null || lower == null || hand == null) return null;
            return new Limb
            {
                upper = upper, lower = lower, end = hand,
                tip = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal),
                index = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal),
                little = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal),
                side = isLeft ? -1f : 1f,
                upperLength = Vector3.Distance(upper.position, lower.position),
                lowerLength = Vector3.Distance(lower.position, hand.position),
            };
        }

        private Limb MakeLeg(bool isLeft)
        {
            Transform upper = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            Transform lower = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            Transform foot = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            if (upper == null || lower == null || foot == null) return null;
            Transform toes = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            var leg = new Limb
            {
                upper = upper, lower = lower, end = foot,
                tip = toes,
                side = isLeft ? -1f : 1f,
                upperLength = Vector3.Distance(upper.position, lower.position),
                lowerLength = Vector3.Distance(lower.position, foot.position),
            };
            leg.bindAnkle = leg.restAnkle = toes != null ? Vector3.Angle(foot.position - lower.position, toes.position - foot.position) : 95f;
            return leg;
        }

        // ── The variants ──────────────────────────────────────────────

        private static readonly List<int> bag = new List<int>();
        private static int lastVariant = -1;
        public const int VariantCount = 12; // 4 leg patterns x 3 temperaments

        /// <summary>The next variant from the shuffled bag: every variant once per 12 lifts, never the same twice in a row.</summary>
        public static int NextVariant()
        {
            if (bag.Count == 0)
            {
                for (int i = 0; i < VariantCount; i++) bag.Add(i);
                for (int i = bag.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (bag[i], bag[j]) = (bag[j], bag[i]);
                }
                if (bag[0] == lastVariant) (bag[0], bag[bag.Count - 1]) = (bag[bag.Count - 1], bag[0]);
            }
            lastVariant = bag[0];
            bag.RemoveAt(0);
            return lastVariant;
        }

        /// <summary>Tests: an empty bag, so the next variant starts a whole new bag.</summary>
        public static void ResetVariants()
        {
            bag.Clear();
            lastVariant = -1;
        }

        /// <summary>Tests and the bot: every beat's lead arm takes this action (Hang: off, the temperament picks).</summary>
        public static Arm ForcedLead { get; set; } = Arm.Hang;

        /// <summary>Tests: the next lift takes this variant (0..11), then the bag goes on.</summary>
        public static int ForcedVariant { get; set; } = -1;

        // ── The hold ──────────────────────────────────────────────────

        /// <summary>The lift took the body: the pose of now is the start of the ease, and a new variant starts.</summary>
        public void Begin(Transform by, bool fromAnimation)
        {
            if (!Ready) return;
            holder = by;
            for (int i = 0; i < bones.Count; i++) startLocal[i] = bones[i].localRotation;
            startHipsPosition = transform.InverseTransformPoint(hips.position);
            startHipsRotation = Quaternion.Inverse(transform.rotation) * hips.rotation;
            handler.GetHumanPose(ref pose);
            // The fingers keep the grip of the animation (a fist, the grip of the gun); a body lifted off the floor opens them.
            startMuscles = fromAnimation ? (float[])pose.muscles.Clone() : null;

            int variant = ForcedVariant >= 0 ? ForcedVariant % VariantCount : NextVariant();
            ForcedVariant = -1;
            LegPattern = (Legs)(variant % 4);
            Temperament = (Temper)(variant / 4);
            tempo = Random.Range(1.5f, 2.6f);
            kick = Random.Range(0.75f, 1.15f);
            chinUp = Random.Range(18f, 38f);
            lean = Random.Range(4f, 11f);
            seed = Random.Range(0f, 100f);
            leadLeft = Random.value < 0.5f;

            startTime = Time.time;
            yaw = 0f;
            phase = Random.Range(0f, Mathf.PI * 2f);
            nextBeat = 0f;
            nextBurst = Time.time + Random.Range(1.8f, 3.5f);
            burstUntil = 0f;
            Struggle = 1f;
            // The gun (or the baton) is in the right hand and the shield on the left forearm: they follow the bones from their
            // own scripts, so the item is not a child of the hand.
            left.busy = HoldsItem(left) || (TryGetComponent(out EnemyShield shield) && shield.isActiveAndEnabled && shield.Model != null && !shield.Dropped);
            right.busy = HoldsItem(right) || (TryGetComponent(out EnemyGun gun) && gun.enabled && gun.InHand);
            left.goal = left.end.position;
            right.goal = right.end.position;
            left.goalVelocity = right.goalVelocity = Vector3.zero;
            On = true;
            Begins++;
            RunTelemetry.Event("choke_begin", $"{name}:{LegPattern}/{Temperament}{(left.busy ? " left busy" : "")}{(right.busy ? " right busy" : "")}");
        }

        public void Stop() => On = false;

        /// <summary>A hand holds an item when a plain renderer (not the skinned body) hangs under its forearm (any other prop).</summary>
        private static bool HoldsItem(Limb arm)
        {
            foreach (Renderer r in arm.lower.GetComponentsInChildren<Renderer>())
                if (r.enabled && !(r is SkinnedMeshRenderer)) return true;
            return false;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || !Ready) return;
            if (!On)
            {
                // The standing ankle comes from the animation (the bind pose of the soldier has 87 degrees, he stands at 99): a slow
                // average over the stand and the walk, inside the rig's sane span.
                if (animator.enabled) { WatchAnkle(leftLeg, dt, AnkleSamples == 0); WatchAnkle(rightLeg, dt, AnkleSamples == 0); AnkleSamples++; }
                return;
            }
            float age = Time.time - startTime;
            UpdateStruggle(age, dt);
            phase += Mathf.PI * 2f * tempo * (0.55f + 0.45f * Struggle) * dt;
            if (Time.time >= nextBeat) NewBeat();

            // The frame of the body: upright, turned to her, with a sway about the throat.
            if (holder != null)
            {
                Vector3 to = Vector3.ProjectOnPlane(holder.position - transform.position, Vector3.up);
                if (to.sqrMagnitude > 0.01f)
                {
                    float want = Vector3.SignedAngle(Flat(transform.forward), to, Vector3.up);
                    yaw = Mathf.MoveTowardsAngle(yaw, want, TurnDegrees * dt);
                }
            }
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f) * Quaternion.LookRotation(Flat(transform.forward), Vector3.up);
            float s = Struggle;
            Quaternion sway = Quaternion.Euler(s * 4f * Mathf.Sin(phase + 1.6f) + s * 2f * Noise(age * 1.3f, 1f),
                                               0f, s * 3f * Noise(age * 0.9f, 2f));
            Quaternion frame = facing * sway;
            Vector3 u = frame * Vector3.up, f = frame * Vector3.forward, r = frame * Vector3.right;

            // The muscle-zero pose, the fingers kept, then the hips placed (SetHumanPose moves the body, the hips go back).
            handler.GetHumanPose(ref pose);
            for (int i = 0; i < pose.muscles.Length; i++)
                pose.muscles[i] = fingerMuscle[i] && startMuscles != null ? startMuscles[i] : 0f;
            handler.SetHumanPose(ref pose);
            // In the root's space, so with the root's scale (1.8 for a man): without it the body hung 0.4 m too low, and a civilian
            // she raised to 1.6 m still covered the line of fire (HumanShieldTests, 2026-11-24).
            Vector3 restHips = transform.position + facing * Vector3.Scale(hipsRestPosition, transform.lossyScale);
            Vector3 pivot = restHips + (facing * Vector3.up) * 0.55f; // the body hangs from the throat
            hips.SetPositionAndRotation(pivot + facing * sway * Quaternion.Inverse(facing) * (restHips - pivot), frame * hipsRestRotation);

            PoseSpine(u, f, r, age);
            PoseHead(u, f, r, age);
            Vector3 neckLine = (head.position - neck.position).normalized;
            Vector3 front = Vector3.ProjectOnPlane(f, neckLine).normalized;
            Throat = Vector3.Lerp(neck.position, head.position, 0.45f);
            PoseArm(left, u, f, r, front, neckLine, age, dt);
            PoseArm(right, u, f, r, front, neckLine, age, dt);
            float floorY = FloorY();
            PoseLeg(leftLeg, u, f, r, age, floorY);
            PoseLeg(rightLeg, u, f, r, age, floorY);

            // The ease from the pose at the lift start.
            float w = Mathf.SmoothStep(0f, 1f, age / EaseSeconds);
            if (w < 1f)
            {
                for (int i = 0; i < bones.Count; i++) bones[i].localRotation = Quaternion.Slerp(startLocal[i], bones[i].localRotation, w);
                hips.SetPositionAndRotation(Vector3.Lerp(transform.TransformPoint(startHipsPosition), hips.position, w),
                                            Quaternion.Slerp(transform.rotation * startHipsRotation, hips.rotation, w));
            }
        }

        private const float AnkleAverageSeconds = 2f;

        private static void WatchAnkle(Limb leg, float dt, bool first)
        {
            if (leg.tip == null) return;
            float now = Vector3.Angle(leg.end.position - leg.lower.position, leg.tip.position - leg.end.position);
            float span = Mathf.Clamp(now, leg.bindAnkle - 5f, leg.bindAnkle + 25f);
            leg.restAnkle = first ? span : Mathf.Lerp(leg.restAnkle, span, 1f - Mathf.Exp(-dt / AnkleAverageSeconds)); // the first animated frame, not the bind pose
        }

        private void UpdateStruggle(float age, float dt)
        {
            float tired = Mathf.Lerp(1f, WeakShare, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FadeStart, FadeEnd, age)));
            if (Time.time >= nextBurst)
            {
                burstUntil = Time.time + Random.Range(0.5f, 0.9f);
                nextBurst = burstUntil + Random.Range(1.8f, 4.2f);
            }
            float want = Time.time < burstUntil ? Mathf.Min(1f, tired + 0.5f) : tired;
            Struggle = Mathf.MoveTowards(Struggle, want, dt * 3f);
        }

        /// <summary>A new beat of the arms: the lead arm takes an action by the temperament, the other one follows it.</summary>
        private void NewBeat()
        {
            nextBeat = Time.time + Random.Range(1.0f, 2.6f);
            float s = Struggle;
            float clutch, pry, reach, flail;
            switch (Temperament)
            {
                case Temper.Fighter: clutch = 0.2f; pry = 0.55f; reach = 0.05f; flail = 0.25f; break;
                case Temper.Reacher: clutch = 0.2f; pry = 0.15f; reach = 0.45f; flail = 0.2f; break;
                default: clutch = 0.6f; pry = 0.3f; reach = 0.1f; flail = 0.05f; break;
            }
            reach *= s; // a weak body lets the free arm fall back to the throat
            flail *= s;
            float pick = Random.value * (clutch + pry + reach + flail);
            Arm lead = pick < clutch ? Arm.Clutch : pick < clutch + pry ? Arm.Pry : pick < clutch + pry + reach ? Arm.Reach : Arm.Flail;
            if (ForcedLead != Arm.Hang) lead = ForcedLead;
            Arm other = lead == Arm.Reach || lead == Arm.Flail
                ? (Temperament == Temper.Fighter ? Arm.Pry : Arm.Clutch)
                : Random.value < 0.75f ? lead : lead == Arm.Clutch ? Arm.Pry : Arm.Clutch;
            if (Random.value < 0.25f) leadLeft = !leadLeft;
            Limb a = leadLeft ? left : right, b = leadLeft ? right : left;
            if (a.busy && !b.busy) (a, b) = (b, a); // the free hand leads
            a.action = a.busy ? Arm.Hang : lead;
            b.action = b.busy ? Arm.Hang : other;
            if (a.busy && b.busy) left.action = Arm.Clutch; // both hands full: one goes to the throat with its item
        }

        // ── The body ──────────────────────────────────────────────────

        private void PoseSpine(Vector3 u, Vector3 f, Vector3 r, float age)
        {
            float s = Struggle;
            float back = lean + s * 5f * Mathf.Sin(phase * 0.5f + seed);              // the back arches
            float wriggle = s * 7f * Noise(age * 1.1f, seed + 3f);                   // and twists from side to side
            int n = spineChain.Count;
            for (int k = 0; k < n; k++)
            {
                Transform bone = spineChain[k];
                Transform child = k + 1 < n ? spineChain[k + 1] : head;
                bool isNeck = bone == neck;
                float angle = isNeck ? back + 10f + chinUp * 0.3f : back * (k + 1) / Mathf.Max(1, n - 1);
                Aim(bone, child.position - bone.position, Lean(u, f, r, angle, wriggle * (isNeck ? 0.4f : 1f)));
            }
        }

        private void PoseHead(Vector3 u, Vector3 f, Vector3 r, float age)
        {
            float s = Struggle;
            float up = chinUp + s * 8f * Mathf.Sin(phase * 0.8f + 0.5f);
            float turn = s * 14f * Noise(age * 1.7f, seed + 7f);
            Vector3 face = Quaternion.AngleAxis(turn, u) * (f * Mathf.Cos(up * Mathf.Deg2Rad) + u * Mathf.Sin(up * Mathf.Deg2Rad));
            Aim(head, head.rotation * faceLocal, face);
        }

        private void PoseArm(Limb arm, Vector3 u, Vector3 f, Vector3 r, Vector3 front, Vector3 neckLine, float age, float dt)
        {
            float s = Struggle;
            float side = arm.side;
            float reach = arm.upperLength + arm.lowerLength;
            Vector3 shoulder = arm.upper.position;
            Vector3 throatFront = Throat + front * NeckRadius;
            Vector3 jitter = new Vector3(Noise(age * 9f, seed + side), Noise(age * 9f, seed + 10f + side), Noise(age * 9f, seed + 20f + side)) * (0.008f + 0.01f * s);
            Vector3 goal, pole, fingers = Vector3.zero, palm = Vector3.zero;
            float swing = phase * 1.3f + side * 0.7f;
            switch (arm.action)
            {
                case Arm.Pry:
                    // The fingers dig in at the throat and pull the grip away, again and again.
                    float pull = 0.025f + 0.05f * s * (0.5f + 0.5f * Mathf.Sin(swing));
                    goal = throatFront + front * (0.05f + pull) + r * side * (0.05f + 0.02f * Mathf.Sin(swing * 0.5f)) - neckLine * 0.02f;
                    pole = shoulder + r * side * 0.9f - u * 0.7f; // the elbow out and down (higher stuck out like a wing)
                    fingers = -front * 0.7f + neckLine * 0.3f - r * side * 0.3f;
                    palm = Throat - goal;
                    break;
                case Arm.Reach:
                    // The arm goes out to her, the hand claws at the air.
                    Vector3 toHer = holder != null ? holder.position + Vector3.up * 1.3f - shoulder : f;
                    toHer = Vector3.Slerp(f, toHer.normalized, 0.7f);
                    float claw = 0.75f + 0.15f * Mathf.Sin(phase * 1.7f + seed);
                    goal = shoulder + (toHer + r * side * 0.15f + Noise3(age * 1.4f, side) * 0.25f).normalized * reach * claw;
                    pole = shoulder - u * 0.8f + r * side * 0.4f;
                    fingers = toHer;
                    break;
                case Arm.Flail:
                    // The arm swats and beats at nothing, out to the side.
                    Vector3 way = -u * 0.35f + r * side * 0.6f + f * 0.35f + Noise3(age * 2.4f, side + 5f) * 0.7f;
                    goal = shoulder + way.normalized * reach * 0.8f;
                    pole = shoulder - u * 0.6f + r * side * 0.8f - f * 0.3f;
                    break;
                case Arm.Hang:
                    // A hand with an item hangs, and the struggle swings it.
                    Vector3 down = -u * 0.9f + r * side * 0.25f + f * 0.1f + Noise3(age * 1.6f, side + 9f) * (0.12f + 0.25f * s);
                    goal = shoulder + down.normalized * reach * 0.95f;
                    pole = shoulder + r * side * 0.5f - f * 0.6f;
                    break;
                default:
                    // Both hands at the throat, the fingers up and in, the palms on it.
                    float squeeze = 0.01f * s * Mathf.Sin(phase * 2.1f + side);
                    goal = throatFront + front * 0.04f + r * side * (0.055f + squeeze) - neckLine * 0.03f;
                    pole = shoulder + r * side * 0.8f - u * 0.6f - f * 0.2f;
                    fingers = neckLine * 0.6f - r * side * 0.5f - front * 0.3f;
                    palm = Throat - goal;
                    break;
            }
            arm.goal = Vector3.SmoothDamp(arm.goal, goal + jitter, ref arm.goalVelocity, HandSmooth, Mathf.Infinity, dt);
            TwoBone(arm, arm.goal, pole);
            if (fingers.sqrMagnitude > 0.0001f && arm.tip != null)
            {
                Aim(arm.end, arm.tip.position - arm.end.position, fingers);
                if (palm.sqrMagnitude > 0.0001f && arm.index != null && arm.little != null) Roll(arm, palm);
            }
        }

        /// <summary>The leg: the thigh swings forward from the hang, the knee bends, the toes point down. The pattern drives it.</summary>
        private void PoseLeg(Limb leg, Vector3 u, Vector3 f, Vector3 r, float age, float floorY)
        {
            float s = Struggle * kick;
            float side = leg.side;
            float offset = side < 0f ? 0f : Mathf.PI;
            float sn = Mathf.Sin(phase + offset), cs = Mathf.Cos(phase + offset);
            float thigh, knee, point, splay;
            switch (LegPattern)
            {
                case Legs.Bicycle: // the feet go round, one after the other
                    thigh = 10f + s * (24f + 20f * sn);
                    knee = 15f + s * (35f + 30f * cs);
                    point = 15f + 6f * s * cs;
                    splay = 6f;
                    break;
                case Legs.Flutter: // fast straight kicks, front and back
                    float sf = Mathf.Sin(phase * 1.6f + offset);
                    thigh = 5f + s * 28f * sf;
                    knee = 10f + s * 10f * (0.5f + 0.5f * Mathf.Cos(phase * 1.6f + offset));
                    point = 18f;
                    splay = 5f;
                    break;
                case Legs.Thrash: // both knees jerk up and the feet stamp down
                    float n = Mathf.Clamp01(Mathf.PerlinNoise(age * tempo * 0.9f + (side < 0f ? 0f : 0.15f), seed));
                    float k = n * n * 1.6f;
                    thigh = 8f + s * 50f * k;
                    knee = 15f + s * 60f * k;
                    point = 10f + 10f * (1f - k);
                    splay = 6f + 10f * s * k;
                    break;
                default: // Dangle: the legs hang, the feet cross a little, a twitch now and then
                    float twitch = Mathf.Pow(Mathf.PerlinNoise(age * 1.8f, seed + side * 4f), 3f);
                    thigh = 6f + s * (8f + 40f * twitch) * Mathf.PerlinNoise(age * 1.1f, seed + side);
                    knee = 10f + s * (12f + 40f * twitch);
                    point = 22f;
                    splay = -2f;
                    break;
            }
            // A low hold: the knees come up so the feet stay over the floor.
            float room = leg.upper.position.y - floorY - FloorSkin - 0.08f;
            float length = leg.upperLength + leg.lowerLength;
            if (room < length)
            {
                float crouch = Mathf.Acos(Mathf.Clamp(room / length, 0.05f, 1f)) * Mathf.Rad2Deg;
                thigh = Mathf.Max(thigh, crouch);
                knee = Mathf.Max(knee, crouch * 2f);
            }
            float rad = Mathf.Deg2Rad;
            float splayOut = Mathf.Sin(splay * rad);
            Vector3 thighWay = Sagittal(u, f, thigh) + r * side * splayOut;
            Vector3 shinWay = Sagittal(u, f, thigh - knee) + r * side * splayOut * 0.6f;
            // The toes point down by this many degrees from the rig's own standing ankle (Bruno, 2026-11-21: "the chars have
            // clown shoes when they are lifted": the old aim took 90 degrees as the rest and bent the foot 62 degrees past the
            // rig's 99, and the stiff boot mesh stretched).
            point = Mathf.Min(point, MaxPoint);
            Vector3 footWay = Sagittal(u, f, thigh - knee + leg.restAnkle - point);
            Aim(leg.upper, leg.lower.position - leg.upper.position, thighWay);
            Aim(leg.lower, leg.end.position - leg.lower.position, shinWay);
            if (leg.tip != null) Aim(leg.end, leg.tip.position - leg.end.position, footWay);
        }

        // ── Helpers ───────────────────────────────────────────────────

        /// <summary>The floor under the hold: the floor the lift took it from, else a ray down.</summary>
        private float FloorY()
        {
            if (TryGetComponent(out TelekinesisLift lift) && lift.IsLifted) return transform.position.y - lift.HeightOverFloor;
            return Physics.Raycast(hips.position, Vector3.down, out RaycastHit hit, 6f, 1, QueryTriggerInteraction.Ignore) ? hit.point.y : transform.position.y;
        }

        /// <summary>A direction in the plane of the body's front: 0 degrees is straight down, 90 is to her.</summary>
        private static Vector3 Sagittal(Vector3 u, Vector3 f, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return -u * Mathf.Cos(a) + f * Mathf.Sin(a);
        }

        /// <summary>Up, leaned back by the degrees and to the side by the wriggle.</summary>
        private static Vector3 Lean(Vector3 u, Vector3 f, Vector3 r, float back, float wriggle)
        {
            float a = back * Mathf.Deg2Rad, b = wriggle * Mathf.Deg2Rad;
            return u * Mathf.Cos(a) - f * Mathf.Sin(a) + r * Mathf.Sin(b);
        }

        /// <summary>The bone turns so the line it carries now points the new way (the least turn).</summary>
        private static void Aim(Transform bone, Vector3 now, Vector3 want)
        {
            if (now.sqrMagnitude < 1e-8f || want.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(now, want) * bone.rotation;
        }

        /// <summary>The two-bone reach: the elbow bends toward the pole, the hand goes to the goal (as far as the arm goes).</summary>
        private static void TwoBone(Limb arm, Vector3 goal, Vector3 pole)
        {
            Vector3 a = arm.upper.position;
            float l1 = arm.upperLength, l2 = arm.lowerLength;
            Vector3 toGoal = goal - a;
            float d = Mathf.Clamp(toGoal.magnitude, Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.001f);
            Vector3 dir = toGoal.sqrMagnitude > 1e-8f ? toGoal.normalized : Vector3.down;
            Vector3 bend = Vector3.ProjectOnPlane(pole - a, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
            bend.Normalize();
            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            Vector3 elbow = a + l1 * (dir * cosA + bend * Mathf.Sqrt(1f - cosA * cosA));
            Aim(arm.upper, arm.lower.position - a, elbow - a);
            Aim(arm.lower, arm.end.position - arm.lower.position, a + dir * d - arm.lower.position);
        }

        /// <summary>The hand turns about its finger line so the palm faces the way (the throat).</summary>
        private static void Roll(Limb arm, Vector3 palmWay)
        {
            Vector3 fingers = arm.tip.position - arm.end.position;
            if (fingers.sqrMagnitude < 1e-8f) return;
            fingers.Normalize();
            // The palm's normal from the knuckles: the index to the little finger, crossed with the fingers. Left hand +, right hand -.
            Vector3 palm = Vector3.Cross(arm.index.position - arm.little.position, fingers) * -arm.side;
            Vector3 from = Vector3.ProjectOnPlane(palm, fingers), to = Vector3.ProjectOnPlane(palmWay, fingers);
            if (from.sqrMagnitude < 1e-8f || to.sqrMagnitude < 1e-8f) return;
            arm.end.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(from, to, fingers), fingers) * arm.end.rotation;
        }

        private static float Noise(float t, float s) => Mathf.PerlinNoise(t, s) * 2f - 1f;

        private Vector3 Noise3(float t, float s) => new Vector3(Noise(t, seed + s), Noise(t, seed + s + 31f), Noise(t, seed + s + 57f));

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }
    }
}
