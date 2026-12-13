using UnityEngine;
using GlorifiedBody.Core;
using GlorifiedBody.Combat;
using GlorifiedBody.DebugTools;
using Invector.IK;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The gun in a soldier's right hand (Bruno, 2026-10-23: "add the guns, bullets, effects (muzzle, smoke,
    /// impact), sounds of it"). The model and its particles come from the vendor's AI handgun, with its scripts
    /// removed (InvectorEnemyFactory). The hand bones of our T19 rigs do not match the vendor's grip, so the gun is
    /// not parented to the bone: every frame it sits at the hand and points along the aim (at the locked point
    /// during an aim, ahead and a little down otherwise). The telegraph gun (DummyShooter) shoots from its muzzle.
    /// On the aim: a click and the aim pose. On the shot: the flash particles, the smoke, a short light, a fire
    /// sound, the shot animation. The weapon (DummyShooter.WeaponKind) picks the sound set and the vendor
    /// animator's weapon set (upperBodyId, shotId). A melee strike plays the vendor attack and a swing or hit sound.
    /// A knife (2026-10-27) uses the same hand: its tip is the muzzle, it has no flash, and its strike comes down
    /// from over the shoulder. Every pistol is in both hands (twoHanded; Bruno, 2026-12-13: "have them hold the pistol with both
    /// hands"), but a shield guard's: his left arm carries the shield. The armed lab worker's gun also shakes (shakeDegrees): no
    /// fighter, a scientist with a gun.
    /// </summary>
    [RequireComponent(typeof(DummyShooter))]
    [DefaultExecutionOrder(30)] // after Tremble (20): a shaking hand carries its gun (the armed lab worker)
    public sealed partial class EnemyGun : MonoBehaviour
    {
        [SerializeField] private Transform gun;
        [SerializeField] private Transform muzzle;
        [SerializeField] private ParticleSystem[] flashes;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private Light flashLight;
        [SerializeField] private AudioSource source;
        /// <summary>The gun's sound source: the shots play on it (tests).</summary>
        public AudioSource Source => source;
        // Bruno, 2026-10-29: "a pistol sits a few cm in front of the fingers". Since 2026-10-31 a pistol's grip sits in
        // the palm (Palm, PistolGripForward); gripForward is for the long guns off the shoulder.
        [SerializeField, Min(0f)] private float gripForward = 0.06f; // metres from the palm along the aim
        [SerializeField, Min(0f)] private float lightSeconds = 0.06f;
        [SerializeField, Range(0f, 45f)] private float restDownDegrees = 25f;
        [SerializeField] private int upperBodyId = 1; // the vendor weapon's own ids: handgun 1, rifle 2, shotgun 3
        [SerializeField] private int shotId = 1;
        [SerializeField] private bool twoHanded;                       // a pistol in both hands
        [SerializeField, Range(0f, 15f)] private float shakeDegrees;    // the gun's tremble, PROPOSED
        [SerializeField, Min(0.1f)] private float shakeFrequency = 7f;  // noise steps per second

        private static readonly int UpperBodyId = Animator.StringToHash("UpperBody_ID");
        private static readonly int IsAimingId = Animator.StringToHash("IsAiming");
        private static readonly int CanAimId = Animator.StringToHash("CanAim");
        private static readonly int ShotId = Animator.StringToHash("Shot_ID");
        private static readonly int ShootId = Animator.StringToHash("Shoot");
        private static readonly int WeakAttackId = Animator.StringToHash("WeakAttack");

        private DummyShooter shooter;
        private Animator animator;
        private Transform hand;
        private Transform middleKnuckle; // the palm lies between the wrist and this joint
        private Health health;
        private float lightOffAt = -1f;
        private float swingStart = -10f;
        private const float SwingSeconds = 0.35f;
        /// <summary>The strike's progress: 0 at the swing's start, 1 at its end (more after it, under 0 before the first).</summary>
        public float SwingPhase => (Time.time - swingStart) / SwingSeconds;
        private bool hasUpperBody, hasAiming, hasCanAim, hasShotId, hasShoot, hasWeakAttack;
        private Transform gunGrip, leftUpper, leftLower, leftHand, leftClavicle;
        /// <summary>The fore grip in use now: the gun's leftHandIK, none while the baton is out (a baton is a one-hand stick).</summary>
        private Transform leftGrip => gunGrip != null && !BatonShown ? gunGrip : null;
        private Transform rightUpper, rightLower, rightKnuckle, leftKnuckle;
        private Vector3 stockLocal; // the butt of a long gun, in the gun's space
        private bool shouldered;
        private Vector3 heldAim;
        private const float RaiseRate = 14f; // per second
        private IRagdollBody ragdoll;
        private SoldierBrain brain;
        private HitReactions reactions;

        // A long gun sits on the right shoulder (Bruno, 2026-10-24: "the right arm is clearly misaligned ... the left
        // arm is too high up"): the butt in the shoulder pocket, then both hands go to the gun. PROPOSED numbers.
        private const float PocketIn = 0.08f, PocketForward = 0.07f, PocketDown = 0.05f; // metres from the shoulder joint
        private const float LowReadyDown = 35f, LowReadyIn = 20f; // degrees: the gun ahead and down, across the body

        public int Shots { get; private set; }
        public float LastFireTime { get; private set; } = -10f;
        public int AimClicks { get; private set; }
        public int MeleeSwings { get; private set; }
        public Transform Muzzle => muzzle;
        public Transform Model => gun;
        public bool TwoHanded => twoHanded;
        /// <summary>A gun (or the baton) is in his right hand now: not dropped (the choke keeps that hand off the throat).</summary>
        public bool InHand => gun != null && !Dropped;
        /// <summary>True when the left hand holds the gun (its leftHandIK): the long guns and the two-hand pistol (not with the baton out).</summary>
        public bool HasLeftGrip => leftGrip != null;
        /// <summary>The pistol in both hands (every pistol but a shield guard's, Bruno 2026-12-13), with the gun in his hand now.</summary>
        public bool PistolBothHands => pistolHeld && twoHanded && leftGrip != null;
        /// <summary>The left hand's share on the gun in the last frame: 1 on it, 0 off it (a two-hand pistol in the strike), -1 with no fore grip.</summary>
        public float LeftOnGun { get; private set; } = -1f;
        /// <summary>The escort (round 160): the left hand leaves the gun for this point (the civilian's shoulder). Null: the hand on the gun.</summary>
        public Vector3? FreeHandTo { get; set; }
        public float ShakeDegrees => shakeDegrees;
        /// <summary>The gun's tremble in the last frame, in degrees (0 when still). For the tests.</summary>
        public float LastShake { get; private set; }
        /// <summary>The vendor weapon set: 1 handgun, 2 rifle, 3 shotgun, 0 none (the knife, a dropped gun).</summary>
        public int UpperBody => upperBodyId;
        /// <summary>The aim comes from Invector's clip, the gun from Invector's grip (HoldOffsets), the left hand from vIKSolver.</summary>
        public bool ClipHold => hold != null;
        /// <summary>The grip in use (HoldOffsets), or null.</summary>
        public HoldOffsets.Entry HoldEntry => hold;
        private HoldOffsets.Entry hold;

        /// <summary>The hand's fingers and palm in the world now, from the frame of the bind pose (FindHandFrame). False without it.</summary>
        public bool TryHandFrame(bool rightSide, out Vector3 fingers, out Vector3 palm)
        {
            fingers = palm = Vector3.zero;
            Transform bone = rightSide ? hand : leftHand;
            if (!handFrames || bone == null) return false;
            Quaternion frame = bone.rotation * (rightSide ? rightHandFrame : leftHandFrame);
            fingers = frame * Vector3.forward;
            palm = frame * Vector3.up;
            return true;
        }

        /// <summary>The hold before 2026-12-13 (one hand on the pistol, but the lab worker's), for the before stills of the gun-hold audit
        /// (GB_AUDIT_ONE_HAND=1). Read when a figure wakes. Never set in the game.</summary>
        public static bool OneHandPistols;

        /// <summary>The armed lab worker's hold: both hands on the pistol, and the gun shakes by up to the degrees. Since 2026-12-13 every
        /// pistol without a shield is in both hands (Awake), whatever this says.</summary>
        public void SetHold(bool bothHands, float shake)
        {
            twoHanded = bothHands;
            shakeDegrees = shake;
        }

        public void Bind(Transform gunRoot, Transform muzzlePoint, ParticleSystem[] flashSystems, ParticleSystem smokeSystem, Light light, AudioSource audioSource, int upperBody = 1, int shot = 1)
        {
            upperBodyId = upperBody;
            shotId = shot;
            gun = gunRoot;
            muzzle = muzzlePoint;
            flashes = flashSystems;
            smoke = smokeSystem;
            flashLight = light;
            source = audioSource;
        }

        private void Awake()
        {
            // The gun follows the SFX slider (2026-10-26). Its shots (pistol, rifle, launcher, rocket) are full within
            // 8 m, so they carry across a room (T50, 2026-11-17).
            if (source != null) GlorifiedBody.Audio.GameAudio.Bind(source, GlorifiedBody.Audio.SoundChannel.Sfx, 1f, minDistance: GlorifiedBody.Audio.GameAudio.LoudMinDistance);
            shooter = GetComponent<DummyShooter>();
            health = GetComponent<Health>();
            if (health != null) health.OnDeath.AddListener(OnOwnerDied); // the gun in a dead hand: her comment (rounds 483 to 485)
            animator = GetComponent<Animator>();
            if (animator != null && animator.isHuman) hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (animator != null && animator.isHuman) middleKnuckle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            if (animator != null)
            {
                foreach (AnimatorControllerParameter p in animator.parameters)
                {
                    if (p.nameHash == UpperBodyId) hasUpperBody = true;
                    else if (p.nameHash == IsAimingId) hasAiming = true;
                    else if (p.nameHash == CanAimId) hasCanAim = true;
                    else if (p.nameHash == ShotId) hasShotId = true;
                    else if (p.nameHash == ShootId) hasShoot = true;
                    else if (p.nameHash == WeakAttackId) hasWeakAttack = true;
                }
            }
            if (muzzle != null) shooter.MuzzleOverride = muzzle;
            if (gun != null) barrels = FindBarrels(gun);
            if (gun != null) { Transform laserBox = FindDeep(gun, "laser"); if (laserBox != null) shooter.LaserOverride = laserBox; } // the T57 pod gun (sweep item 11)
            if (flashLight != null) flashLight.enabled = false;
            // One flash for each shot: the vendor rifle's first flash loops (its own script stopped it), so it
            // stayed on after the first burst (Bruno, 2026-10-24).
            if (flashes != null)
                foreach (ParticleSystem flash in flashes)
                    if (flash != null)
                        foreach (ParticleSystem ps in flash.GetComponentsInChildren<ParticleSystem>(true))
                        {
                            ParticleSystem.MainModule main = ps.main;
                            main.loop = false;
                        }
            // A long gun is held with both hands: the left hand goes to the vendor's grip point on the gun. So is every pistol (Bruno,
            // 2026-12-13: "the enemy holding only a pistol keeps its other arm drooped in a weird way. have them hold the pistol with both
            // hands"), but behind a shield: the shield rides the left forearm. The factory strips the vendor's leftHandIK from a one-hand
            // pistol, so it comes back here at the vendor's place.
            if (animator != null && animator.isHuman && gun != null)
            {
                bool pistol = upperBodyId == 1 && shooter.WeaponKind == DummyShooter.Weapon.Pistol;
                if (pistol && !TryGetComponent(out EnemyShield _) && !OneHandPistols) twoHanded = true;
                if (upperBodyId != 1 || twoHanded) gunGrip = FindDeep(gun, "leftHandIK") ?? (pistol ? VendorSupport(gun) : null);
                leftUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                leftClavicle = animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
                leftLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                leftKnuckle = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
                rightUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                rightLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                rightKnuckle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                shouldered = upperBodyId != 1 && rightUpper != null && rightLower != null && hand != null && muzzle != null && FindStock(out stockLocal);
                handFrames = FindHandFrame(hand, rightLower, true, out rightHandFrame) & FindHandFrame(leftHand, leftLower, false, out leftHandFrame);
                pistolHeld = upperBodyId == 1 && shooter.WeaponKind == DummyShooter.Weapon.Pistol && rightUpper != null && rightLower != null && hand != null;
                // Option B (Bruno, 2026-11-17: "Yes, build B"): Invector's grip for this class and weapon set, when measured.
                if ((shouldered || pistolHeld) && leftUpper != null && leftLower != null && leftHand != null && muzzle != null)
                {
                    HoldOffsets set = HoldOffsets.Load();
                    hold = set != null ? set.Find(HoldOffsets.ClassOf(animator), upperBodyId, shooter != null ? shooter.WeaponKind.ToString() : null) : null;
                    aimSpine = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
                    if (hold != null && hold.HasAimArms)
                    {
                        aimArmBones = new Transform[HoldOffsets.KnifeBones.Length];
                        for (int i = 0; i < aimArmBones.Length; i++) aimArmBones[i] = animator.GetBoneTransform(HoldOffsets.KnifeBones[i]);
                    }
                    if (hold != null && hold.gripFingers != null && hold.gripFingers.Length == HoldOffsets.GripFingers.Length)
                    {
                        gripFingerBones = new Transform[HoldOffsets.GripFingers.Length];
                        for (int i = 0; i < gripFingerBones.Length; i++) gripFingerBones[i] = animator.GetBoneTransform(HoldOffsets.GripFingers[i]);
                    }
                    if (hold != null && hold.leftFingers != null && hold.leftFingers.Length == HoldOffsets.GripFingersLeft.Length)
                    {
                        leftFingerBones = new Transform[HoldOffsets.GripFingersLeft.Length];
                        for (int i = 0; i < leftFingerBones.Length; i++) leftFingerBones[i] = animator.GetBoneTransform(HoldOffsets.GripFingersLeft[i]);
                    }
                }
                // The knife (2026-11-17, Bruno: "Yes, fix them first"): Invector's sword grip and sword poses, when measured.
                if (shooter.WeaponKind == DummyShooter.Weapon.Knife)
                {
                    HoldOffsets set = HoldOffsets.Load();
                    knifeHold = set != null ? set.Find(HoldOffsets.ClassOf(animator), 0) : null;
                    if (knifeHold != null && !knifeHold.HasKnifeArms) knifeHold = null;
                    knifeBones = new Transform[HoldOffsets.KnifeBones.Length];
                    for (int i = 0; i < knifeBones.Length; i++)
                    {
                        knifeBones[i] = animator.GetBoneTransform(HoldOffsets.KnifeBones[i]);
                        if (knifeBones[i] == null) knifeHold = null;
                    }
                    knifeGrip = FindDeep(gun, "grip") ?? gun;
                    if (muzzle != null && (muzzle.position - knifeGrip.position).sqrMagnitude > 1e-8f)
                        knifeBladeLocal = Quaternion.Inverse(gun.rotation) * (muzzle.position - knifeGrip.position).normalized;
                }
            }
            if (hold != null)
            {
                rightTwist = ArmTwist.Of(animator, true);
                leftTwist = ArmTwist.Of(animator, false);
            }
            ragdoll = GetComponent<IRagdollBody>();
            brain = GetComponent<SoldierBrain>();
            reactions = GetComponent<HitReactions>();
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        // The vendor handgun's leftHandIK (the armed lab worker's prefab keeps it): under the vendor's "renderer" node of the gun root.
        private static readonly Vector3 VendorRendererAt = new Vector3(0.0020980153f, 0.030404275f, 0.09840278f);
        private static readonly Quaternion VendorRendererTurn = new Quaternion(-0.000009927588f, 0.000010444437f, 0.0227466f, 0.99974126f);
        private static readonly Vector3 VendorSupportAt = new Vector3(-0.084f, -0.0697f, -0.1474f);
        private static readonly Quaternion VendorSupportTurn = new Quaternion(0.36345816f, 0.44498092f, 0.716249f, -0.3960778f);

        /// <summary>The vendor handgun's leftHandIK on a pistol that lost it (InvectorEnemyFactory.BuildGun strips it from a one-hand pistol).</summary>
        private static Transform VendorSupport(Transform gunRoot)
        {
            Transform under = FindDeep(gunRoot, "renderer");
            var support = new GameObject("leftHandIK").transform;
            if (under != null)
            {
                support.SetParent(under, false);
                support.localPosition = VendorSupportAt;
                support.localRotation = VendorSupportTurn;
            }
            else
            {
                support.SetParent(gunRoot, false);
                support.localPosition = VendorRendererAt + VendorRendererTurn * VendorSupportAt;
                support.localRotation = VendorRendererTurn * VendorSupportTurn;
            }
            return support;
        }

        /// <summary>The butt of the gun: the rear end of its meshes along the barrel, at the meshes' middle.</summary>
        private bool FindStock(out Vector3 stock)
        {
            stock = Vector3.zero;
            Vector3 barrel = Quaternion.Inverse(gun.rotation) * muzzle.forward;
            bool any = false;
            float rear = float.MaxValue;
            Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
            foreach (MeshFilter filter in gun.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !filter.TryGetComponent(out Renderer _)) continue;
                Bounds b = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 local = gun.InverseTransformPoint(filter.transform.TransformPoint(corner));
                    min = Vector3.Min(min, local);
                    max = Vector3.Max(max, local);
                    rear = Mathf.Min(rear, Vector3.Dot(local, barrel));
                    any = true;
                }
            }
            if (!any) return false;
            Vector3 middle = (min + max) * 0.5f;
            stock = middle + barrel * (rear - Vector3.Dot(middle, barrel));
            return true;
        }

        /// <summary>
        /// Two-bone reach with a bend hint: the elbow goes to the side of the hint, the hand to the target (or as
        /// near as the arm reaches). Then the hand turns so its knuckles point along the wanted line.
        /// </summary>
        /// <summary>Degrees between the forearm's line and the hand's line (the wrist to the middle knuckle) after StraightenWrist; the bot logs it.</summary>
        public float WristBend { get; private set; }

        private const float MaxWristBend = 20f;  // degrees: about the bend of a real pistol grip (the grip leans back), PROPOSED
        private static readonly float[] WristShifts = { 0.10f, 0.07f, 0.04f, 0.02f, 0f }; // metres the wrist (and the gun) may move to straighten the arm, the most first, PROPOSED
        private const float LeftReachSpare = 0.06f; // metres past the straight left arm that the shoulder's protraction still reaches (MaxProtract on the clavicle)

        /// <summary>
        /// Our own grip turns the hand at the wrist (the clip's arm was for the vBot's grip): the arm comes in line with the
        /// hand. The forearm turns toward the hand's line (the wrist to the middle knuckle) until the bend is
        /// MaxWristBend at most. The shoulder stays, so the wrist moves (at most maxShift) to where the arm's lengths
        /// put it, and the elbow takes the forearm's new line. The hand keeps its turn, so the gun keeps its aim
        /// (call PlaceGun after). Returns the wrist bend in degrees.
        /// </summary>
        public static float StraightenWrist(Transform upper, Transform lower, Transform hand, Transform middleKnuckle, float maxShift = 0.10f)
        {
            if (upper == null || lower == null || hand == null || middleKnuckle == null) return 0f;
            Quaternion turn = hand.rotation;
            Vector3 wrist = hand.position, line = (middleKnuckle.position - wrist).normalized;
            Vector3 forearm = (wrist - lower.position).normalized;
            float bend = Vector3.Angle(forearm, line);
            if (bend <= MaxWristBend) return bend;
            float l1 = Vector3.Distance(upper.position, lower.position), l2 = Vector3.Distance(lower.position, wrist);
            Vector3 want = Vector3.Slerp(line, forearm, MaxWristBend / bend).normalized; // the forearm's line at the most bend
            Vector3 centre = upper.position + want * l2; // the wrist lies l1 from here, with the elbow at wrist - want * l2
            Vector3 away = wrist - centre;
            if (away.sqrMagnitude < 1e-8f) return bend;
            Vector3 target = centre + away.normalized * l1;
            if ((target - wrist).magnitude > maxShift) target = wrist + (target - wrist).normalized * maxShift;
            Reach(upper, lower, hand, null, target, (target - want * l2) - upper.position, Vector3.zero);
            hand.rotation = turn;
            return Vector3.Angle(hand.position - lower.position, middleKnuckle.position - hand.position);
        }

        public static void Reach(Transform upper, Transform lower, Transform hand, Transform knuckle, Vector3 target, Vector3 bendHint, Vector3 fingers)
        {
            if (upper == null || lower == null || hand == null) return;
            Vector3 a = upper.position, b = lower.position, c = hand.position;
            float l1 = (b - a).magnitude, l2 = (c - b).magnitude;
            if (l1 < 0.0001f || l2 < 0.0001f) return;
            Vector3 toTarget = target - a;
            if (toTarget.sqrMagnitude < 0.000001f) return;
            float d = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.001f);
            Vector3 dir = toTarget.normalized;
            Vector3 bend = bendHint - Vector3.Dot(bendHint, dir) * dir;
            if (bend.sqrMagnitude < 0.000001f) bend = (b - a) - Vector3.Dot(b - a, dir) * dir;
            bend.Normalize();
            float along = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            Vector3 elbow = a + dir * along + bend * Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            b = lower.position;
            lower.rotation = Quaternion.FromToRotation(hand.position - b, a + dir * d - b) * lower.rotation;
            if (knuckle != null && fingers.sqrMagnitude > 0.0001f)
                hand.rotation = Quaternion.FromToRotation(knuckle.position - hand.position, fingers) * hand.rotation;
        }

        // The fire panic (HitReactions.Writhing): the hands leave the gun to beat at the flames, the gun stays in the right hand.
        private bool HandsFree => (ragdoll != null && ragdoll.IsRagdolled) || (health != null && health.IsDead)
            || (brain != null && brain.Current == SoldierBrain.Phase.Care && !Escorting) || (reactions != null && reactions.Writhing);

        /// <summary>He leads a civilian (CivilianEscort): the gun stays in his right hand, the left hand on the civilian.</summary>
        private bool Escorting => TryGetComponent(out CivilianEscort escort) && escort.Active;

        private void OnEnable()
        {
            shooter.OnAimStarted += OnAimStarted;
            shooter.OnAimEnded += OnAimEnded;
            shooter.OnFired += OnFired;
            shooter.OnMelee += OnMelee;
        }

        private void OnDisable()
        {
            shooter.OnAimStarted -= OnAimStarted;
            shooter.OnAimEnded -= OnAimEnded;
            shooter.OnFired -= OnFired;
            shooter.OnMelee -= OnMelee;
        }

        private void Start()
        {
            // The pistol set of the vendor animator: the upper body holds a handgun.
            if (animator != null && hasUpperBody) animator.SetFloat(UpperBodyId, upperBodyId);
            if (animator != null && hasShotId) animator.SetFloat(ShotId, shotId);
        }

        // ── The baton (the overconfident guard, round 134) ────────────

        /// <summary>The baton in his hand now, the gun out of sight (SoldierBrain.BatonOut).</summary>
        public bool BatonShown => baton != null && baton.parent == gun;
        public Transform Baton => baton;
        private Transform baton;
        private Renderer[] gunRenderers;
        private const float BatonLength = 0.56f, BatonThickness = 0.035f; // metres, a placeholder stick, PROPOSED

        /// <summary>
        /// The baton comes out: the gun hides, a stick lies along the gun's line in his hand, so the aim, the wind-up and the
        /// strike move it. Off: the baton falls to the floor and the gun shows again (he draws it).
        /// </summary>
        public void SetBaton(bool on)
        {
            if (gun == null || Dropped) return;
            if (gunRenderers == null) gunRenderers = gun.GetComponentsInChildren<Renderer>(true);
            if (on)
            {
                if (BatonShown) return;
                foreach (Renderer r in gunRenderers) if (r != null) r.enabled = false;
                if (flashLight != null) flashLight.enabled = false;
                GameObject stick = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stick.name = "Baton";
                Object.Destroy(stick.GetComponent<Collider>());
                Vector3 along = muzzle != null && (muzzle.position - gun.position).sqrMagnitude > 0.0001f ? (muzzle.position - gun.position).normalized : gun.forward;
                stick.transform.SetPositionAndRotation(gun.position + along * (BatonLength * 0.5f - 0.06f), Quaternion.FromToRotation(Vector3.up, along));
                stick.transform.localScale = new Vector3(BatonThickness, BatonLength * 0.5f, BatonThickness);
                stick.transform.SetParent(gun, true);
                stick.layer = gun.gameObject.layer;
                var paint = new MaterialPropertyBlock();
                paint.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.055f));
                paint.SetColor("_Color", new Color(0.05f, 0.05f, 0.055f));
                stick.GetComponent<Renderer>().SetPropertyBlock(paint);
                baton = stick.transform;
                RunTelemetry.Event("baton_out", name);
                return;
            }
            if (!BatonShown) return;
            foreach (Renderer r in gunRenderers) if (r != null) r.enabled = true;
            baton.SetParent(null, true);
            var box = baton.gameObject.AddComponent<CapsuleCollider>();
            box.direction = 1;
            var fall = baton.gameObject.AddComponent<Rigidbody>();
            fall.mass = 0.6f;
            fall.AddForce((transform.right + Vector3.up * 0.4f) * 0.8f, ForceMode.VelocityChange);
            int debris = GlorifiedBody.Destruction.Breakables.DebrisLayer;
            if (debris >= 0) baton.gameObject.layer = debris; // a dropped baton blocks no one
            RunTelemetry.Event("baton_dropped", name);
        }

        /// <summary>He gave up (Bruno, 2026-11-05: "cowering figure drop its weapon"): the weapon falls and stays on the floor, his hands are free.</summary>
        public bool Dropped { get; private set; }

        /// <summary>A gun with a pulse ring (not a knife, not an agent's power): the one her comment is about.</summary>
        private bool IsGun => shooter == null || (shooter.WeaponKind != DummyShooter.Weapon.Knife && shooter.WeaponKind != DummyShooter.Weapon.Power);

        // He dies with the gun in his hand: it stays there, and the Interact key on it shows her comment (GunComment).
        private void OnOwnerDied()
        {
            if (gun != null && !Dropped && IsGun) GlorifiedBody.Interaction.GunComment.On(gun);
        }

        public void Drop()
        {
            if (Dropped || gun == null) return;
            Dropped = true;
            gun.SetParent(null, true);
            var box = gun.gameObject.AddComponent<BoxCollider>();
            Renderer r = gun.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                box.center = gun.InverseTransformPoint(r.bounds.center);
                Vector3 size = gun.InverseTransformVector(r.bounds.size);
                box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            }
            var body = gun.gameObject.AddComponent<Rigidbody>();
            body.mass = 2f;
            body.AddForce((transform.forward + Vector3.up * 0.5f) * 0.8f, ForceMode.VelocityChange);
            int debris = GlorifiedBody.Destruction.Breakables.DebrisLayer;
            if (debris >= 0)
                foreach (Transform t in gun.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = debris; // a dropped gun blocks no one
            if (flashLight != null) flashLight.enabled = false;
            if (IsGun) GlorifiedBody.Interaction.GunComment.On(gun); // her comment, never a pickup (rounds 483 to 485, 508)
            upperBodyId = 0; // the vendor animator's unarmed set
            if (animator != null && hasUpperBody) animator.SetFloat(UpperBodyId, 0f);
            RunTelemetry.Event("gun_dropped", name);
        }

        /// <summary>FigureSleep sets it: asleep, the gun keeps its last place while the animator is off (the bones do not move).</summary>
        public bool Asleep;

        /// <summary>The frames this gun posed (FigureSleep waits for 3, so a figure never sleeps before its gun is in its hand).</summary>
        public int Poses { get; private set; }

        private void LateUpdate()
        {
            // The gun-hold audit (2026-11-28): FigureSleep turned the gun off with the animator, so a figure asleep from the load never
            // had its gun in its hand (the gun at its feet, the hands open). The gun now stays on; asleep, it waits while the animator is
            // off, and it follows at once when other code turns the animator on.
            if (Asleep && animator != null && !animator.enabled && Poses > 0) return;
            Poses++;
            // The slap's chest turn first: the hold that follows puts the gun in the right hand where the turned shoulder carries it.
            bool slapping = SlapState();
            if (slapping) SlapTwist();
            PoseGun();
            if (slapping) SlapArm();
            // The left hand against its place on a two-hand gun, after the slap's arm (the slap tests: off when armed, back after).
            // A two-hand pistol's left hand leaves the gun by design in the strike (the pistol whip): no gap then.
            LeftGripGap = leftGrip != null && hold != null && leftHand != null && gun != null && !Dropped && !(PistolBothHands && LeftOnGun < 1f)
                ? Vector3.Distance(leftHand.position, LeftWristAt) : -1f;
            if (gun != null && hand != null) RightHandOnGun = gun.InverseTransformPoint(hand.position);
        }

        /// <summary>The right wrist in the gun's own space at the end of the last frame (a slap test: the gun stays in the hand).</summary>
        public Vector3 RightHandOnGun { get; private set; }

        /// <summary>The left wrist's distance from its place on the gun's fore grip in the last frame, after the slap; -1 without a fore grip.</summary>
        public float LeftGripGap { get; private set; } = -1f;
        /// <summary>The fore grip of a two-hand gun (the vendor's leftHandIK point), or null.</summary>
        public Transform ForeGrip => leftGrip;
        /// <summary>Where the left wrist goes on the fore grip now (leftHandIK and the grip's left offset); the wrist itself without a fore grip.</summary>
        public Vector3 LeftWristAt => leftGrip == null || gun == null ? (leftHand != null ? leftHand.position : transform.position)
            : SharedCup ? gun.position + gun.rotation * (CupWrist + hold.tuneLeftOffset)
            : leftGrip.position + gun.rotation * (hold != null ? hold.leftOffset + hold.tuneLeftOffset : Vector3.zero);

        // ── The pistol in both hands (Bruno, 2026-12-13) ─────────────────

        /// <summary>
        /// A two-hand pistol whose grip has no support hand of its own (HoldCalibration measures the lab worker's cup only): the left hand
        /// takes the lab worker's cup in the gun's axes (the audit's CUP lines, 2026-12-13). The wrist sits left of, under and behind the
        /// grip; the palm on the grip's left side and the right hand's fingers, the fingers round the front of them. The hand turns by its
        /// own frame (FindHandFrame), so it fits any rig. PROPOSED.
        /// </summary>
        private bool SharedCup => PistolBothHands && hold != null && (hold.leftFingers == null || hold.leftFingers.Length == 0);
        /// <summary>The left hand takes the shared cup now (SharedCup): the holds bot measures it against LeftWristAt and LeftHandGoal.</summary>
        public bool SharedSupportCup => SharedCup;
        /// <summary>The weight of the aim's arms now: 0 at the low ready, 1 in the aim (the raise blends them in a fifth of a second).</summary>
        public float RaiseWeight => clipWeight;
        /// <summary>The left elbow from the left shoulder now in his frame (right, up, ahead), metres, and the side the reach was given (the bot).</summary>
        public string LeftElbowNow
        {
            get
            {
                if (leftUpper == null || leftLower == null) return "";
                Vector3 e = Quaternion.Inverse(transform.rotation) * (leftLower.position - leftUpper.position);
                Vector3 h = leftHintNow.HasValue ? Quaternion.Inverse(transform.rotation) * leftHintNow.Value : Vector3.zero;
                Vector3 w = leftHand != null ? Quaternion.Inverse(transform.rotation) * (leftHand.position - leftUpper.position) : Vector3.zero;
                return string.Format(System.Globalization.CultureInfo.InvariantCulture, "left elbow ({0:0.000}, {1:0.000}, {2:0.000}) m, wrist ({6:0.000}, {7:0.000}, {8:0.000}) m, hint ({3:0.00}, {4:0.00}, {5:0.00})", e.x, e.y, e.z, h.x, h.y, h.z, w.x, w.y, w.z);
            }
        }
        /// <summary>The left hand's turn on the gun now (the shared cup or the grip's own), or the hand's own turn with no fore grip.</summary>
        public Quaternion LeftHandGoal => leftGrip != null && gun != null && hold != null ? LeftHandTurn() : (leftHand != null ? leftHand.rotation : Quaternion.identity);
        // The lab worker's cup as the audit measured it (2026-12-13, every pose the same): x right, y up, z the barrel.
        private static readonly Vector3 CupWrist = new Vector3(-0.052f, 0.041f, -0.055f); // metres from the gun root, PROPOSED
        private static readonly Vector3 CupFingers = new Vector3(0f, -0.37f, 0.93f);      // the left fingers' line, PROPOSED
        private static readonly Vector3 CupPalm = new Vector3(1f, 0f, 0f);                // out of the left palm, to the gun, PROPOSED

        /// <summary>The left hand's turn on the gun now: the grip's own (HoldOffsets.leftEuler), or the shared cup by the hand's frame.</summary>
        // The cup's roll and pitch come in late in the raise (the weight to the 4th power): with the arm near its full reach on the way
        // down, the rolled forearm went into the guard's vest (2026-12-13).
        private Quaternion LeftHandTurn()
        {
            if (!SharedCup) return LeftHandTurn(0f, 0f);
            float w = clipWeight * clipWeight * clipWeight * clipWeight;
            return LeftHandTurn(cupRoll * w, cupPitch * w);
        }

        /// <summary>
        /// The left hand's turn. The shared cup can roll about the fingers' line and pitch about the palm's normal, both through the wrist
        /// (the wrist keeps its place; the palm's middle moves at most PalmLength times the pitch's sine): CupAim's search.
        /// </summary>
        private Quaternion LeftHandTurn(float roll, float pitch)
        {
            if (SharedCup && handFrames)
            {
                Vector3 fingers = gun.rotation * CupFingers, palm = gun.rotation * CupPalm;
                Quaternion cup = Quaternion.LookRotation(fingers, Vector3.ProjectOnPlane(palm, fingers)) * Quaternion.Inverse(leftHandFrame);
                if (roll != 0f) cup = Quaternion.AngleAxis(roll, fingers) * cup;
                if (pitch != 0f) cup = Quaternion.AngleAxis(pitch, Quaternion.AngleAxis(roll, fingers) * palm) * cup;
                return cup;
            }
            return hold.LeftHand(leftGrip.rotation);
        }

        private const int CupSteps = 48;            // places of the elbow on its circle
        private const float CupElbowDrop = 0.2f;     // the elbow at least this much of the arm's length under the shoulder, PROPOSED
        private const float CupRollStep = 5f, CupRollMost = 45f; // degrees: the cup's roll about the fingers' line, PROPOSED
        private const float CupPitchLow = -30f, CupPitchHigh = 15f; // degrees: the cup's pitch about the palm's normal (minus: the fingers up), PROPOSED
        private const float CupElbowIn = 0.10f;      // m (a 1.8 m man): the elbow at most this much inward of the shoulder, so the forearm keeps off the chest, PROPOSED
        private const float CupSideBend = 22f;       // degrees: the wrist's bend in the palm's plane on the way (CupElbowMove), PROPOSED
        private const float CupFlex = 40f;           // degrees: the wrist's bend out of the palm's plane on the way, PROPOSED
        private const float CupTwist = 50f;          // degrees: the palm's roll from the arm's plane on the way, PROPOSED
        private const float CupWayUp = 1f;           // the upward push of the elbow's hint on the way (the hint is one unit long), PROPOSED
        private const float CupWayOut = 1f;          // the outward push (to his left) of the elbow's hint on the way, PROPOSED
        private const float CupMuscle = 0.8f;        // the arm's muscles of the cup at most this much of their human limit, PROPOSED
        private const float CupBend = 38f;           // degrees: the wrist's bend of the cup at most (the holds bot allows 50), PROPOSED
        private static readonly string[] CupMuscleNames = { "Left Forearm Twist In-Out", "Left Hand In-Out", "Left Hand Down-Up", "Left Arm Twist In-Out" };

        private HumanArm cupArm;
        private bool cupArmTried;
        private HumanPoseHandler cupPoseHandler;
        private HumanPose cupHumanPose;
        private int[] cupMuscles;
        private int cupStep = -1, cupProbe;
        private float cupRoll, cupPitch, cupTuck;
        private readonly float[] cupRead = new float[4];
        private Vector3? leftHintNow; // the left elbow's side of this frame's LeftOnGrip (LevelRoll reaches again with it)

        /// <summary>The shared cup's arm now, for the holds bot: the elbow's place, the hand's roll and the muscles it read.</summary>
        public string CupElbowLog { get; private set; } = "";

        /// <summary>The elbow's circle about the shoulder-to-wrist line: its middle, its radius and two lines across it (e1 down).</summary>
        private bool CupCircle(Vector3 wrist, out Vector3 centre, out Vector3 e1, out Vector3 e2, out float height, out Vector3 wristAt)
        {
            centre = e1 = e2 = wristAt = Vector3.zero;
            height = 0f;
            Vector3 s = leftUpper.position;
            float l1 = Vector3.Distance(s, leftLower.position), l2 = Vector3.Distance(leftLower.position, leftHand.position);
            Vector3 to = wrist - s;
            if (to.sqrMagnitude < 1e-8f || l1 < 1e-4f || l2 < 1e-4f) return false;
            Vector3 dir = to.normalized;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.001f);
            float along = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            height = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            e1 = Vector3.ProjectOnPlane(-Vector3.up, dir);
            if (e1.sqrMagnitude < 1e-6f) e1 = Vector3.ProjectOnPlane(transform.forward, dir);
            e1.Normalize();
            e2 = Vector3.Cross(dir, e1);
            centre = s + dir * along;
            wristAt = s + dir * d;
            return true;
        }

        private static Vector3 CupSide(int step, Vector3 e1, Vector3 e2)
        {
            float a = step * Mathf.PI * 2f / CupSteps;
            return Mathf.Cos(a) * e1 + Mathf.Sin(a) * e2;
        }

        /// <summary>
        /// The first place of the cup's elbow: the forearm near the line of the cupped fingers, the elbow under the shoulder (the search
        /// in the aim, CupAim, goes on from it). Returns the elbow's side from the shoulder, the hint of a reach.
        /// </summary>
        private Vector3 CupElbow(Vector3 wrist)
        {
            if (!CupCircle(wrist, out Vector3 centre, out Vector3 e1, out Vector3 e2, out float height, out Vector3 wristAt)) return -Vector3.up;
            if (cupStep < 0)
            {
                Vector3 s = leftUpper.position, fingers = (gun.rotation * CupFingers).normalized;
                Vector3 inward = Vector3.ProjectOnPlane(rightUpper.position - s, Vector3.up).normalized;
                float most = s.y - CupElbowDrop * LeftArm, best = float.MaxValue;
                for (int i = 0; i < CupSteps; i++)
                {
                    Vector3 elbow = centre + CupSide(i, e1, e2) * height;
                    float cost = Vector3.Angle(wristAt - elbow, fingers) + 400f * Mathf.Max(0f, elbow.y - most)
                        + 400f * Mathf.Max(0f, Vector3.Dot(elbow - s, inward) - CupElbowIn * LeftArm / 0.55f);
                    if (cost < best) { best = cost; cupStep = i; }
                }
            }
            return (centre + CupSide(cupStep, e1, e2) * height - leftUpper.position).normalized;
        }

        /// <summary>
        /// The cup's elbow on the way between the low ready and the aim, for the wrist of this frame (no search state): of the places on
        /// the elbow's circle, the one with the forearm near the cupped fingers' line, the wrist's bends and the forearm's twist in their
        /// ranges (a model of the muscles), the elbow under the shoulder. The aim's elbow (CupAim) on the way put the guard's left forearm
        /// 0.04 to 0.08 m into his vest at a third of the raise (2026-12-13).
        /// </summary>
        private Vector3 CupElbowMove(Vector3 wrist)
        {
            if (!CupCircle(wrist, out Vector3 centre, out Vector3 e1, out Vector3 e2, out float height, out Vector3 wristAt)) return -Vector3.up;
            Vector3 s = leftUpper.position;
            Vector3 fingers = (gun.rotation * CupFingers).normalized, palm = (gun.rotation * CupPalm).normalized;
            float most = s.y - CupElbowDrop * LeftArm, best = float.MaxValue;
            Vector3 bestOff = e1;
            for (int i = 0; i < CupSteps; i++)
            {
                Vector3 off = CupSide(i, e1, e2), elbow = centre + off * height;
                Vector3 fore = (wristAt - elbow).normalized, upperDir = (elbow - s).normalized;
                float side = Vector3.Angle(Vector3.ProjectOnPlane(fore, palm), Vector3.ProjectOnPlane(fingers, palm));
                float flex = Mathf.Abs(Mathf.Asin(Mathf.Clamp(Vector3.Dot(fingers, palm), -1f, 1f)) - Mathf.Asin(Mathf.Clamp(Vector3.Dot(fore, palm), -1f, 1f))) * Mathf.Rad2Deg;
                Vector3 plane = Vector3.Cross(fore, upperDir); // across the arm's plane, to the body's middle for the left arm
                float twist = plane.sqrMagnitude > 1e-6f ? Vector3.Angle(Vector3.ProjectOnPlane(palm, fore), plane) : 0f;
                float cost = 0.1f * Vector3.Angle(fore, fingers) + 3f * Mathf.Max(0f, side - CupSideBend) + Mathf.Max(0f, flex - CupFlex)
                    + 2f * Mathf.Max(0f, twist - CupTwist) + 400f * Mathf.Max(0f, elbow.y - most);
                if (cost < best) { best = cost; bestOff = off; }
            }
            return (centre + bestOff * height - s).normalized;
        }

        /// <summary>
        /// The shared cup in the aim (2026-12-13): the left arm on the elbow's hinge (HumanArm.PoseOnHinge), its elbow on its circle and the
        /// hand rolled about the fingers' line, searched against the Humanoid muscles Unity reads from the pose (HumanPoseHandler): the
        /// forearm's twist, the wrist's two bends and the upper arm's twist inside CupMuscle of their human limits, the wrist's bend under
        /// CupBend, the elbow under the shoulder. One place next to the one in use is tried each frame and kept when it is better, so the
        /// arm follows the aim. A fixed elbow (down and out) bent the wrist 69 to 76 degrees (Hand In-Out 2.1 to 2.3); the elbow in the
        /// fingers' line kept the wrist straight but twisted the forearm past its limit (1.17). False: no arm or no muscles (the reach).
        /// </summary>
        private bool CupAim(Vector3 wrist)
        {
            if (!cupArmTried)
            {
                cupArmTried = true;
                cupArm = HumanArm.Of(animator, true);
                if (cupArm != null && animator.avatar != null)
                {
                    cupMuscles = new int[CupMuscleNames.Length];
                    for (int i = 0; i < cupMuscles.Length; i++) cupMuscles[i] = System.Array.IndexOf(HumanTrait.MuscleName, CupMuscleNames[i]);
                    if (System.Array.IndexOf(cupMuscles, -1) >= 0) cupArm = null;
                    else { cupPoseHandler = new HumanPoseHandler(animator.avatar, animator.transform); cupHumanPose = new HumanPose(); }
                }
            }
            if (cupArm == null || cupPoseHandler == null) return false;
            if (!CupCircle(wrist, out Vector3 centre, out Vector3 e1, out Vector3 e2, out float height, out _)) return false;
            if (cupStep < 0) CupElbow(wrist);
            float now = CupTry(wrist, centre, e1, e2, height, cupStep, cupRoll, cupPitch);
            int step = cupStep;
            float roll = cupRoll, pitch = cupPitch;
            int k = cupProbe++ % 6, far = (cupProbe / 6) % 2 == 1 ? 3 : 1; // near and far tries in turn: the far ones leave a dip
            switch (k)
            {
                case 0: step = (cupStep + far) % CupSteps; break;
                case 1: step = (cupStep + CupSteps - far) % CupSteps; break;
                case 2: roll = Mathf.Min(cupRoll + CupRollStep * far, CupRollMost); break;
                case 3: roll = Mathf.Max(cupRoll - CupRollStep * far, -CupRollMost); break;
                case 4: pitch = Mathf.Min(cupPitch + CupRollStep * far, CupPitchHigh); break;
                default: pitch = Mathf.Max(cupPitch - CupRollStep * far, CupPitchLow); break;
            }
            if (step != cupStep || roll != cupRoll || pitch != cupPitch)
            {
                if (CupTry(wrist, centre, e1, e2, height, step, roll, pitch) < now - 1e-4f) { cupStep = step; cupRoll = roll; cupPitch = pitch; }
                else CupTry(wrist, centre, e1, e2, height, cupStep, cupRoll, cupPitch);
            }
            CupElbowLog = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "cup: elbow step {0} of {1} ({8:0.000} m inward of the shoulder), hand roll {2:0} pitch {3:0} deg; Forearm Twist {4:0.00}, Hand In-Out {5:0.00}, Hand Down-Up {6:0.00}, Arm Twist {7:0.00}",
                cupStep, CupSteps, cupRoll, cupPitch, cupRead[0], cupRead[1], cupRead[2], cupRead[3], cupTuck);
            leftHintNow = (centre + CupSide(cupStep, e1, e2) * height - leftUpper.position).normalized;
            return true;
        }

        /// <summary>
        /// Poses the cup's arm at a place of the elbow and a roll and pitch of the hand; returns its cost: the muscles over CupMuscle, the
        /// wrist's bend over CupBend, the elbow over its line under the shoulder or inward of the shoulder past CupElbowIn.
        /// </summary>
        private float CupTry(Vector3 wrist, Vector3 centre, Vector3 e1, Vector3 e2, float height, int step, float roll, float pitch)
        {
            Vector3 elbow = centre + CupSide(step, e1, e2) * height;
            cupArm.PoseOnHinge(wrist, elbow - leftUpper.position, LeftHandTurn(roll, pitch));
            cupPoseHandler.GetHumanPose(ref cupHumanPose);
            float cost = 0f;
            for (int i = 0; i < cupMuscles.Length; i++)
            {
                float v = cupHumanPose.muscles[cupMuscles[i]];
                cupRead[i] = v;
                float over = Mathf.Max(0f, Mathf.Abs(v) - CupMuscle) / 0.1f;
                cost += (i == 1 ? 3f : 1f) * over * over; // the wrist's side bend the most (Bruno's "bent unnaturally")
            }
            float bend = leftKnuckle != null ? Vector3.Angle(leftHand.position - leftLower.position, leftKnuckle.position - leftHand.position) : 0f;
            float overBend = Mathf.Max(0f, bend - CupBend) / 3f;
            float high = Mathf.Max(0f, leftLower.position.y - (leftUpper.position.y - CupElbowDrop * LeftArm)) / 0.01f;
            Vector3 inward = Vector3.ProjectOnPlane(rightUpper.position - leftUpper.position, Vector3.up).normalized;
            cupTuck = Vector3.Dot(leftLower.position - leftUpper.position, inward);
            float tuck = Mathf.Max(0f, cupTuck - CupElbowIn * LeftArm / 0.55f) / 0.01f;
            return cost + overBend * overBend + high * high + tuck * tuck + 0.002f * (Mathf.Abs(roll) + Mathf.Abs(pitch)) + 0.0005f * bend;
        }

        /// <summary>
        /// The raise to the aim, by its weight: the cup's arm turned from the reach toward the hinge's (the same elbow and wrist), so the
        /// upper arm's roll does not jump when CupAim takes over.
        /// </summary>
        private void CupOnHinge(Vector3 wrist, Vector3 side, float weight)
        {
            if (!cupArmTried || cupArm == null) return;
            Quaternion turn = LeftHandTurn(), upper0 = leftUpper.rotation, lower0 = leftLower.rotation;
            cupArm.PoseOnHinge(wrist, side, turn);
            Vector3 elbowAt = leftLower.position, wristAt = leftHand.position;
            leftUpper.rotation = Quaternion.Slerp(upper0, leftUpper.rotation, weight);
            leftLower.rotation = Quaternion.Slerp(lower0, leftLower.rotation, weight);
            // The blend of two arms is not an arm on the gun: the elbow and the wrist go back to the hinge's places by the smallest swing
            // of each bone (the blend keeps its roll). In the lowering the wrist was up to 0.15 m off the cup (the audit, 2026-12-13).
            Vector3 s = leftUpper.position;
            leftUpper.rotation = Quaternion.FromToRotation(leftLower.position - s, elbowAt - s) * leftUpper.rotation;
            leftLower.rotation = Quaternion.FromToRotation(leftHand.position - leftLower.position, wristAt - leftLower.position) * leftLower.rotation;
            leftHand.rotation = turn;
        }

        private void OnDestroy() => cupPoseHandler?.Dispose();

        /// <summary>
        /// The left hand of a held gun: on its fore grip, or (a one-hand gun) on the shield or down at his side. A two-hand pistol's left
        /// hand leaves the gun for the strike (a pistol whip is one hand) and comes back after it, by the strike's weight.
        /// </summary>
        private void LeftHandOn(Vector3 flatForward, Vector3 right)
        {
            if (leftGrip == null) { LeftOnGun = -1f; SupportHandOff(flatForward, right); return; }
            float on = PistolBothHands ? 1f - Mathf.SmoothStep(0f, 1f, strikeWeight) : 1f;
            LeftOnGun = on;
            if (on < 1f) SupportHandOff(flatForward, right);
            if (on > 0f) LeftOnGrip(on);
        }

        private void PoseGun()
        {
            if (gun == null || Dropped) return;
            if (flashLight != null && flashLight.enabled && Time.time >= lightOffAt) flashLight.enabled = false;
            if (hand == null) return;
            // The care (CPR, the drag): the gun hangs on him, out of his hands (Bruno, 2026-10-24: it floated in the CPR).
            if (brain != null && brain.Current == SoldierBrain.Phase.Care && !Escorting && !(health != null && health.IsDead) && Sling()) return; // the escort keeps the gun in his hand

            Vector3 aim;
            Vector3 flatForward = transform.forward;
            flatForward.y = 0f;
            flatForward = flatForward.sqrMagnitude > 0.0001f ? flatForward.normalized : Vector3.forward;
            // The slap (the power armour, round 310) is the free arm's (SlapArm): the gun stays at the low ready in the right hand.
            float swing = shooter.Slaps ? -1f : (Time.time - swingStart) / SwingSeconds;
            bool windUp = !shooter.Slaps && shooter.HoldsSlot && shooter.CurrentAttack == DummyShooter.Attack.Melee;
            if (shooter.WeaponKind == DummyShooter.Weapon.Knife && handFrames && rightUpper != null && rightLower != null && !HandsFree && !(health != null && health.IsDead))
            {
                KnifeHold(flatForward, swing, windUp);
                FreeHand();
                return;
            }
            bool ownStrike = hold != null && knifeHold == null && hold.strikeFitted && !HandsFree && !(health != null && health.IsDead);
            bool blow = swing >= 0f && swing < 1f;
            float raise = blow ? 1f : windUp ? 0.4f + 0.6f * (shooter.Current == DummyShooter.State.Telegraph ? shooter.TelegraphProgress : 0f) : 0f;
            strikeWeight = ownStrike ? Mathf.MoveTowards(strikeWeight, raise, Time.deltaTime * StrikeRate) : 0f;
            if (ownStrike)
            {
                ClipHoldPose(flatForward);
                if (strikeWeight > 0f) StrikePose(windUp && !blow ? 0f : blow ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(swing * 1.6f)) : 1f); // the way back starts where the swing ended
                else LevelRoll();
                FreeHand();
                return;
            }
            if (hold != null && knifeHold == null && HandsFree)
            {
                // He falls, burns or hangs: the gun stays in the right hand by its grip, wherever the hand goes (Bruno,
                // 2026-11-24: "the gun unglued from the hand").
                if (gripFingerBones != null)
                    for (int i = 0; i < gripFingerBones.Length; i++)
                        if (gripFingerBones[i] != null) gripFingerBones[i].localRotation = hold.gripFingers[i];
                PlaceGun();
                LastAim = muzzle.forward;
                FreeHand();
                return;
            }
            if (swing >= 0f && swing < 1f && !(health != null && health.IsDead))
            {
                // The strike: the gun comes down from over the shoulder, butt first, to the front.
                aim = Vector3.Slerp(Vector3.up * 0.9f + flatForward * 0.1f, flatForward * 0.7f + Vector3.down * 0.7f, Mathf.SmoothStep(0f, 1f, swing));
            }
            else if (windUp && !(health != null && health.IsDead))
            {
                // The wind-up: the gun rises over the shoulder while the circle closes (the telegraph of a strike).
                float up = shooter.Current == DummyShooter.State.Telegraph ? shooter.TelegraphProgress : 0f;
                aim = Vector3.Slerp(flatForward, Vector3.up * 0.9f + flatForward * 0.1f, 0.3f + 0.7f * up);
            }
            else if (hold != null && !HandsFree)
            {
                ClipHoldPose(flatForward);
                LevelRoll();
                FreeHand();
                return;
            }
            else if (shouldered && !HandsFree)
            {
                Shoulder(flatForward);
                FreeHand();
                return;
            }
            else if (pistolHeld && !HandsFree)
            {
                PistolHold(flatForward);
                FreeHand();
                return;
            }
            else if (shooter.GunRaised && shooter.CurrentAttack != DummyShooter.Attack.Melee && !(health != null && health.IsDead))
            {
                aim = shooter.AimPoint - hand.position;
            }
            else
            {
                aim = Quaternion.AngleAxis(restDownDegrees, Vector3.Cross(Vector3.up, flatForward)) * flatForward;
            }
            if (aim.sqrMagnitude < 0.0001f) aim = transform.forward;
            aim = Shake(aim);
            Point(aim);
            LastAim = aim.normalized;
            gun.position = upperBodyId == 1 ? Palm : hand.position + aim.normalized * gripForward;
            // The strike: a long gun's left hand stays on it; a pistol's goes to his side (the pistol whip is one hand), the shield stays on the arm.
            if (leftGrip != null && !HandsFree && !PistolBothHands) Reach(leftUpper, leftLower, leftHand, null, leftGrip.position, -transform.up - transform.right * 0.3f, Vector3.zero);
            else if (hold != null && (leftGrip == null || PistolBothHands) && !HandsFree) SupportHandOff(flatForward, Vector3.Cross(Vector3.up, flatForward));
            FreeHand();
        }

        private float strikeWeight;
        private const float MaxStrikeTurn = 25f; // degrees his shoulders turn off his front in a strike, PROPOSED
        private const float StrikeRate = 6f; // per second: the arms rise to the strike in a sixth of a second, PROPOSED

        /// <summary>
        /// The strike with the gun (Bruno, 2026-11-24: "the hands are clearly not holding the gun"): the arms of the fit
        /// (RunFit), the gun in the right hand by its grip and the left hand on it. Raised in the wind-up while the circle
        /// closes, then down ahead in the swing.
        /// </summary>
        private void StrikePose(float down)
        {
            float weight = Mathf.SmoothStep(0f, 1f, strikeWeight);
            StrikeElbow = weight;
            // The vendor punch turns his chest up to 100 degrees: the gun and the hands went round with it.
            Vector3 flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            RestFrame(out _, out Vector3 chestAhead);
            float turned = Vector3.SignedAngle(flat, chestAhead, Vector3.up), over = turned - Mathf.Clamp(turned, -MaxStrikeTurn, MaxStrikeTurn);
            if (aimSpine != null && Mathf.Abs(over) > 0.1f)
            {
                Quaternion back = Quaternion.AngleAxis(-over * weight, Vector3.up);
                Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                if (chest != null && chest != aimSpine)
                {
                    Quaternion half = Quaternion.Slerp(Quaternion.identity, back, 0.5f);
                    chest.rotation = half * chest.rotation;
                    aimSpine.rotation = half * aimSpine.rotation;
                }
                else aimSpine.rotation = back * aimSpine.rotation;
            }
            HoldOffsets.HoldPose pose = HoldOffsets.HoldPose.Lerp(hold.strikeUp, hold.strikeDown, down);
            PoseArms(pose, 1f - weight, hand.localRotation);
            strikeLeftElbow = pose.leftElbow;
            if (leftGrip != null)
            {
                Vector3 ahead = flat.sqrMagnitude > 1e-6f ? flat.normalized : transform.forward;
                LeftHandOn(ahead, Vector3.Cross(Vector3.up, ahead));
            }
            SpreadTwists();
            LastAim = muzzle.forward;
            StrikeElbow = 0f;
        }

        private float StrikeElbow;          // the share of the strike's left elbow in LeftOnGrip
        private Vector3 strikeLeftElbow;

        /// <summary>The escort's free hand: on the civilian's shoulder, over the gun's left hand.</summary>
        private void FreeHand()
        {
            if (FreeHandTo == null || HandsFree || leftUpper == null) return;
            Reach(leftUpper, leftLower, leftHand, null, FreeHandTo.Value, -Vector3.up - transform.right * 0.5f, Vector3.zero);
        }

        /// <summary>The middle of the palm: the pistol's grip (the gun's root) sits there, in the closed fist.</summary>
        public Vector3 Palm => middleKnuckle != null ? Vector3.Lerp(hand.position, middleKnuckle.position, PalmShare) : hand.position + LastAim * PistolGripForward;
        /// <summary>A rig with no finger bones (the T19 models): the grip this far from the wrist along the aim, PROPOSED (0.06 put it a fist-width ahead).</summary>
        public const float PistolGripForward = 0.0f;
        private Vector3 LastAim = Vector3.forward;
        private const float PalmShare = 0.6f; // of the way from the wrist to the middle finger's first joint, PROPOSED

        /// <summary>The tremble of a shaky hold: noise turns of the aim, up to shakeDegrees on each axis.</summary>
        private Vector3 Shake(Vector3 aim)
        {
            LastShake = 0f;
            if (shakeDegrees <= 0f || (health != null && health.IsDead) || HandsFree) return aim;
            float t = Time.time * shakeFrequency;
            float yaw = (Mathf.PerlinNoise(t, 3.7f) - 0.5f) * 2f * shakeDegrees;
            float pitch = (Mathf.PerlinNoise(11.3f, t) - 0.5f) * 2f * shakeDegrees;
            LastShake = Mathf.Max(Mathf.Abs(yaw), Mathf.Abs(pitch));
            Vector3 side = Vector3.Cross(Vector3.up, aim);
            if (side.sqrMagnitude < 0.0001f) side = transform.right;
            return Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, side.normalized) * aim;
        }

        /// <summary>
        /// The vendor model's barrel is not its own forward: the muzzle's forward is the barrel (Invector shoots
        /// along it). Turn the gun so the muzzle looks along the aim.
        /// </summary>
        /// <summary>
        /// The gun out of the hands: a long gun across his back, the muzzle up over the left shoulder; a pistol at the
        /// right hip, the muzzle down. In the frame of his torso, so it leans with him. False without the bones.
        /// </summary>
        private bool Sling()
        {
            if (animator == null || !animator.isHuman) return false;
            Transform chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (chest == null || hips == null) return false;
            Vector3 up = (chest.position - hips.position).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = transform.forward;
            Vector3 right = Vector3.Cross(up, forward);
            if (upperBodyId == 1)
            {
                Point(-up + forward * 0.15f);
                gun.position = hips.position + right * 0.2f - forward * 0.02f;
            }
            else
            {
                Vector3 along = (up * 0.8f - right * 0.6f).normalized;
                Point(along);
                gun.position = chest.position - forward * 0.2f - along * 0.25f;
            }
            return true;
        }

        private void Point(Vector3 aim)
        {
            Quaternion muzzleLocal = muzzle != null ? Quaternion.Inverse(gun.rotation) * muzzle.rotation : Quaternion.identity;
            gun.rotation = Quaternion.LookRotation(aim.normalized, Vector3.up) * Quaternion.Inverse(muzzleLocal);
        }

        /// <summary>
        /// A long gun on the shoulder: the butt in the right shoulder pocket, the barrel along the aim (or at a low
        /// ready, ahead, down and across the body), the right hand on the grip (the vendor gun's root), the left
        /// hand on the vendor's grip point. The elbows hang down. The animation keeps the legs and the body.
        /// </summary>
        private void Shoulder(Vector3 flatForward)
        {
            Vector3 right = Vector3.Cross(Vector3.up, flatForward);
            Vector3 pocket = rightUpper.position - right * PocketIn + flatForward * PocketForward - Vector3.up * PocketDown;
            Vector3 aim = shooter.GunRaised ? shooter.AimPoint - pocket
                : Escorting ? flatForward // the escort (round 160): "gun raised", level, to her (he faces her)
                : Quaternion.AngleAxis(-LowReadyIn, Vector3.up) * Quaternion.AngleAxis(LowReadyDown, right) * flatForward;
            if (aim.sqrMagnitude < 0.0001f) aim = flatForward;
            // The gun rises to the aim and drops to the low ready in about a fifth of a second, not in one frame.
            heldAim = heldAim.sqrMagnitude < 0.5f ? aim.normalized : Vector3.Slerp(heldAim, aim.normalized, 1f - Mathf.Exp(-RaiseRate * Time.deltaTime));
            aim = heldAim;
            Point(aim);
            gun.position += pocket - gun.TransformPoint(stockLocal);
            Vector3 gunRight = Vector3.Cross(Vector3.up, aim).normalized;
            Vector3 gunUp = Vector3.Cross(aim, gunRight);
            // Bruno, 2026-10-25: "the right arm is too high up", the left arm loose. The wrists go behind and under their
            // grips, so the palms close on them (the wrist on the grip put the fist ahead of it and lifted the forearm), and
            // the right elbow hangs closer to the body. PROPOSED (2026-10-31, from the bot's shots and RightGap/LeftGap).
            // The hands (Bruno, 2026-10-31: "the trigger hand out of position"; the T19 rigs have no finger bones, so the
            // reach set the wrist and left the hand turned wrong: the fingers up, the palm out). With the hand frames of
            // the bind pose: the grip hand lies beside the grip, the fingers forward under the receiver, the palm on the
            // grip; the support hand cups the handguard from below, the palm up, the fingers across. The wrist goes back
            // from the palm's middle.
            Vector3 rightFingers = (aim - gunUp * 0.35f).normalized, rightPalm = -gunRight;
            Vector3 rightTarget = handFrames
                ? gun.position + gunRight * PalmSide - rightFingers * PalmLength
                : gun.position - aim * WristBehind - gunUp * WristUnder;
            Reach(rightUpper, rightLower, hand, handFrames ? null : rightKnuckle, rightTarget, -Vector3.up + right * 0.25f - flatForward * 0.1f, aim * 0.8f - gunUp * 0.5f);
            if (handFrames) Turn(hand, rightHandFrame, rightFingers, rightPalm);
            RightGap = Vector3.Distance(hand.position, rightTarget);
            RightElbowLift = rightLower.position.y - rightUpper.position.y;
            if (leftGrip != null)
            {
                Vector3 leftFingers = (gunRight * 0.8f + aim * 0.45f).normalized, leftPalm = gunUp;
                Vector3 leftTarget = handFrames
                    ? leftGrip.position - gunUp * PalmSide - leftFingers * PalmLength
                    : leftGrip.position - aim * WristBehind - gunUp * WristUnder;
                LeftArm = Vector3.Distance(leftUpper.position, leftLower.position) + Vector3.Distance(leftLower.position, leftHand.position);
                LeftReach = Vector3.Distance(leftUpper.position, leftTarget);
                LeftShoulderTurn = Protract(leftClavicle, leftUpper, LeftArm, leftTarget);
                Reach(leftUpper, leftLower, leftHand, handFrames ? null : leftKnuckle, leftTarget, -Vector3.up - right * 0.15f, aim * 0.7f + gunRight * 0.5f + gunUp * 0.2f);
                if (handFrames) Turn(leftHand, leftHandFrame, leftFingers, leftPalm);
                LeftGap = Vector3.Distance(leftHand.position, leftTarget);
                LeftGripAlong = Vector3.Dot(leftGrip.position - pocket, aim.normalized);
            }
        }

        /// <summary>
        /// A pistol in the hands (Bruno, 2026-11-06: "the scientist with the gun is holding the weapon wrong"; the vendor's arm pose stood the hand
        /// upright, 56 degrees off the level gun). At the aim: the grip ahead of the chest at shoulder height, the forearm along the barrel. At
        /// rest: a low ready at the hip. The right hand lies on the grip as on a rifle; a second hand cups it from under and from the left. PROPOSED numbers.
        /// </summary>
        private void PistolHold(Vector3 flatForward)
        {
            bool aiming = shooter.GunRaised && shooter.CurrentAttack != DummyShooter.Attack.Melee;
            pistolRaise = Mathf.MoveTowards(pistolRaise, aiming ? 1f : 0f, Time.deltaTime * PistolRaiseRate);
            Vector3 right = Vector3.Cross(Vector3.up, flatForward);
            float arm = Vector3.Distance(rightUpper.position, rightLower.position) + Vector3.Distance(rightLower.position, hand.position);
            bool bothHands = twoHanded && leftUpper != null && leftLower != null && leftHand != null;
            Vector3 shoulders = bothHands ? Vector3.Lerp(leftUpper.position, rightUpper.position, 0.5f) : rightUpper.position;
            Vector3 raised = shoulders + flatForward * (arm * (bothHands ? PistolReachBoth : PistolReachOne)) - Vector3.up * PistolUnderShoulder;
            Vector3 low = rightUpper.position + flatForward * (arm * PistolLowForward) - Vector3.up * (arm * PistolLowDown) - right * (bothHands ? PistolLowIn : 0f);
            Vector3 grip = Vector3.Lerp(low, raised, Mathf.SmoothStep(0f, 1f, pistolRaise));
            Vector3 wanted = aiming ? shooter.AimPoint - grip
                : Quaternion.AngleAxis(-LowReadyIn, Vector3.up) * Quaternion.AngleAxis(LowReadyDown, right) * flatForward;
            if (wanted.sqrMagnitude < 0.0001f) wanted = flatForward;
            heldAim = heldAim.sqrMagnitude < 0.5f ? wanted.normalized : Vector3.Slerp(heldAim, wanted.normalized, 1f - Mathf.Exp(-RaiseRate * Time.deltaTime));
            Vector3 aim = Shake(heldAim);
            Point(aim);
            LastAim = aim.normalized;
            gun.position = grip;
            Vector3 gunRight = Vector3.Cross(Vector3.up, aim).normalized;
            Vector3 gunUp = Vector3.Cross(aim, gunRight);
            Vector3 rightFingers = (aim - gunUp * 0.35f).normalized;
            Vector3 rightTarget = handFrames ? grip + gunRight * PalmSide - rightFingers * PalmLength : grip - aim * WristBehind - gunUp * WristUnder;
            Reach(rightUpper, rightLower, hand, handFrames ? null : rightKnuckle, rightTarget, -Vector3.up + right * 0.35f - flatForward * 0.1f, aim * 0.8f - gunUp * 0.5f);
            if (handFrames) Turn(hand, rightHandFrame, rightFingers, -gunRight);
            RightGap = Vector3.Distance(hand.position, rightTarget);
            RightElbowLift = rightLower.position.y - rightUpper.position.y;
            if (!bothHands) return;
            Vector3 leftFingers = (aim * 0.75f + gunRight * 0.65f - gunUp * 0.1f).normalized;
            Vector3 leftPoint = grip - gunUp * PistolCupUnder - gunRight * PalmSide;
            Vector3 leftTarget = handFrames ? leftPoint - leftFingers * PalmLength : leftPoint - aim * WristBehind - gunUp * WristUnder;
            Reach(leftUpper, leftLower, leftHand, handFrames ? null : leftKnuckle, leftTarget, -Vector3.up - right * 0.35f, aim * 0.7f + gunRight * 0.5f + gunUp * 0.2f);
            if (handFrames) Turn(leftHand, leftHandFrame, leftFingers, (gunRight * 0.7f + gunUp * 0.7f).normalized);
            LeftGap = Vector3.Distance(leftHand.position, leftTarget);
        }

        // ── Option B: Invector's aim clip, Invector's grip, vIKSolver on the left hand (2026-11-17) ──────────

        private Transform aimSpine;
        private Transform[] gripFingerBones; // the right hand's fingers of the own grip (HoldOffsets.GripFingers), else null
        private Transform[] leftFingerBones; // the left hand's fingers of the own support grip (HoldOffsets.GripFingersLeft), else null
        private vIKSolver leftIK;
        private float clipWeight;
        private const float MaxAimYaw = 45f, MaxAimPitch = 60f; // degrees the chest turns to the aim point, PROPOSED
        // Round 557: the yaw of all the AimAlign calls of one frame (two passes, then one after the fitted arms). Each call took up to
        // MaxAimYaw, so the chest turned up to 135 degrees off his hips at the start of an aim at her side (the spin bot: 111).
        private float aimYawThisFrame;
        /// <summary>The barrel against the line to the aim point in the last aiming frame, degrees (0 at rest).</summary>
        public float AimError { get; private set; }
        /// <summary>The degrees the chest turned to the aim in the last frame (the vendor clip holds the gun across a bladed stance).</summary>
        public float AimTurn { get; private set; }

        /// <summary>
        /// The hold of option B. In the aim, Invector's upper-body clip (UpperBody_ID, IsAiming) sets the arms; the chest
        /// turns so the barrel follows the aim point up, down and a little to the side; the gun sits in the right hand by
        /// Invector's grip (HoldOffsets: the vBot's Handler, carried across the Humanoid hand frame); vIKSolver puts the
        /// left hand on the gun's leftHandIK, turned as the vBot's. At rest the same arms swing down about the shoulders (the
        /// low ready, LowerGun); an entry with no aim arms keeps the procedural low ready (a long gun's butt in the shoulder
        /// pocket, a pistol at the hip). The raise blends the two in a fifth of a second. A one-hand gun: the left hand on the shield, or
        /// down at the side.
        /// </summary>
        private void ClipHoldPose(Vector3 flatForward)
        {
            bool aiming = shooter.GunRaised && shooter.CurrentAttack != DummyShooter.Attack.Melee;
            aimYawThisFrame = 0f;
            clipWeight = Mathf.MoveTowards(clipWeight, aiming ? 1f : 0f, Time.deltaTime * PistolRaiseRate);
            Vector3 right = Vector3.Cross(Vector3.up, flatForward);
            // Our own grip (T55, HoldOffsets.handEuler): the hand turns at the wrist so the fingers close on the gun and the
            // gun keeps Invector's aim. Zero for the vBot's grip.
#if UNITY_EDITOR
            if (fitWanted && clipWeight <= 0f) RunFits();
#endif
            bool fitted = hold.restFitted && leftGrip != null && !Escorting;
            bool ownRest = !fitted && hold.HasAimArms && aimArmBones != null;
            if (fitted)
            {
                if (clipWeight < 1f) RestArms(clipWeight);
                else hand.localRotation *= hold.HandTurn;
            }
            else if (ownRest)
            {
                // The low ready is the aim's own hold with the muzzle down (Bruno, 2026-11-24: "one of his arms twisted into
                // a weird shape"). The arms take the aim clip's turns in place of the vendor's rest arms.
                if (clipWeight < 1f)
                    for (int i = 0; i < aimArmBones.Length; i++)
                        if (aimArmBones[i] != null && (leftGrip != null || i < RightArmBones || FreeHandTo == null))
                            aimArmBones[i].localRotation = Quaternion.Slerp(hold.aimArms[i], aimArmBones[i].localRotation, clipWeight);
                hand.localRotation *= hold.HandTurn;
            }
            else if (clipWeight < 1f)
            {
                Quaternion clipUpper = rightUpper.localRotation, clipLower = rightLower.localRotation, clipHand = hand.localRotation * hold.HandTurn;
                LowReadyGun(flatForward, right, out Vector3 gunPosition, out Quaternion gunRotation);
                Quaternion handRotation = gunRotation * Quaternion.Inverse(hold.GripRotation);
                float fore = Vector3.Distance(hand.position, rightLower.position);
                Vector3 wrist = gunPosition - gunRotation * hold.tuneGripOffset - handRotation * hold.gripOffset * fore;
                Reach(rightUpper, rightLower, hand, null, wrist, -Vector3.up + right * 0.35f - flatForward * 0.1f, Vector3.zero);
                hand.rotation = handRotation;
                if (clipWeight > 0f)
                {
                    rightUpper.localRotation = Quaternion.Slerp(rightUpper.localRotation, clipUpper, clipWeight);
                    rightLower.localRotation = Quaternion.Slerp(rightLower.localRotation, clipLower, clipWeight);
                    hand.localRotation = Quaternion.Slerp(hand.localRotation, clipHand, clipWeight);
                }
            }
            else hand.localRotation *= hold.HandTurn;
            // The fingers round the grip (HoldCalibration.FingerPose): the index on the trigger, the thumb along the frame.
            if (gripFingerBones != null)
                for (int i = 0; i < gripFingerBones.Length; i++)
                    if (gripFingerBones[i] != null) gripFingerBones[i].localRotation = hold.gripFingers[i];
            PlaceGun();
            AimError = 0f;
            AimTurn = 0f;
            if (clipWeight > 0f && aimSpine != null)
            {
                Vector3 target = aiming ? shooter.AimPoint : muzzle.position + flatForward * 10f;
                target = muzzle.position + Shake(target - muzzle.position);
                for (int i = 0; i < 2; i++)
                {
                    AimAlign(target, clipWeight);
                    PlaceGun();
                }
                if (aiming) AimError = Vector3.Angle(muzzle.forward, shooter.AimPoint - muzzle.position);
            }
            // Our own grip turns the hand at the wrist: the elbow moves so the forearm runs on with the hand's line (the
            // hand and the gun stay where they are).
            // On a long gun the wrist moves less when the left arm would no longer reach the support point (the shotgun's
            // pump: 3.4 cm short with the full move).
#if UNITY_EDITOR
            if (fitWanted && leftGrip != null && clipWeight >= 1f) RunFit(Fit.Aim);
#endif
            if (hold.aimFitted && leftGrip != null && !Escorting)
            {
                if (clipWeight > 0f)
                {
                    // The arms of the fitted aim: a straight wrist, the left hand in reach (RunFit). It comes in with the raise.
                    Quaternion upper0 = rightUpper.localRotation, lower0 = rightLower.localRotation, hand0 = hand.localRotation;
                    AimArms();
                    if (clipWeight < 1f)
                    {
                        rightUpper.localRotation = Quaternion.Slerp(upper0, rightUpper.localRotation, clipWeight);
                        rightLower.localRotation = Quaternion.Slerp(lower0, rightLower.localRotation, clipWeight);
                        hand.localRotation = Quaternion.Slerp(hand0, hand.localRotation, clipWeight);
                        PlaceGun();
                    }
                    // The gun moved to the side: the barrel back on the point.
                    if (aiming && aimSpine != null)
                    {
                        AimAlign(shooter.AimPoint, clipWeight);
                        PlaceGun();
                        AimError = Vector3.Angle(muzzle.forward, shooter.AimPoint - muzzle.position);
                    }
                    if (rightKnuckle != null) WristBend = Vector3.Angle(hand.position - rightLower.position, rightKnuckle.position - hand.position);
                }
            }
            else if (gripFingerBones != null && gripFingerBones[6] != null && !(fitted && clipWeight <= 0f))
            {
                Quaternion upper0 = rightUpper.localRotation, lower0 = rightLower.localRotation, hand0 = hand.localRotation;
                float leftArm = leftGrip != null && leftUpper != null && leftLower != null && leftHand != null
                    ? Vector3.Distance(leftUpper.position, leftLower.position) + Vector3.Distance(leftLower.position, leftHand.position) : 0f;
                foreach (float shift in WristShifts)
                {
                    rightUpper.localRotation = upper0; rightLower.localRotation = lower0; hand.localRotation = hand0;
                    WristBend = StraightenWrist(rightUpper, rightLower, hand, gripFingerBones[6], shift);
                    PlaceGun();
                    if (leftArm <= 0f || Vector3.Distance(leftUpper.position, leftGrip.position) <= leftArm + LeftReachSpare) break;
                }
                if (fitted && clipWeight < 1f)
                {
                    // The low ready has its straight wrist: the aim's move comes in with the raise.
                    rightUpper.localRotation = Quaternion.Slerp(upper0, rightUpper.localRotation, clipWeight);
                    rightLower.localRotation = Quaternion.Slerp(lower0, rightLower.localRotation, clipWeight);
                    hand.localRotation = Quaternion.Slerp(hand0, hand.localRotation, clipWeight);
                    PlaceGun();
                }
            }
            if (ownRest && clipWeight < 1f) LowerGun(flatForward, right);
            LastAim = muzzle.forward;
            RightGap = 0f;
            RightElbowLift = rightLower.position.y - rightUpper.position.y;
            LeftHandOn(flatForward, right);
            SpreadTwists();
        }

        private ArmTwist rightTwist, leftTwist;

        /// <summary>The forearms take half of the hands' roll, so the cuffs do not wring (ArmTwist).</summary>
        private void SpreadTwists()
        {
            rightTwist?.Spread();
            if (FreeHandTo == null && leftGrip != null) leftTwist?.Spread(); // not the shield's arm: its forearm is on the strap
        }

        /// <summary>The twist of the right and the left wrist and elbow now, degrees (the bot).</summary>
        public Vector4 Twists => new Vector4(rightTwist?.Wrist ?? 0f, rightTwist?.Elbow ?? 0f, leftTwist?.Wrist ?? 0f, leftTwist?.Elbow ?? 0f);

        /// <summary>The level frame of his shoulders: the low ready goes with them (the walk turns them), so the left arm keeps its reach.</summary>
        private void RestFrame(out Vector3 right, out Vector3 forward)
        {
            right = Vector3.ProjectOnPlane(rightUpper.position - leftUpper.position, Vector3.up);
            right = right.sqrMagnitude > 1e-4f ? right.normalized : transform.right;
            forward = Vector3.Cross(right, Vector3.up);
        }

        private Vector3 RestWristTarget;

        /// <summary>The level frame of the barrel.</summary>
        private Vector3 InBarrel(Vector3 v)
        {
            Vector3 f = Vector3.ProjectOnPlane(muzzle.forward, Vector3.up);
            f = f.sqrMagnitude > 1e-4f ? f.normalized : transform.forward;
            return Vector3.Cross(Vector3.up, f) * v.x + Vector3.up * v.y + f * v.z;
        }

        /// <summary>The right arm of the fitted aim: the wrist and the gun move by aimShift with their turn kept, the elbow hangs to aimElbow.</summary>
        private void AimArms()
        {
            Quaternion turn = hand.rotation;
            float arm = Vector3.Distance(rightUpper.position, rightLower.position) + Vector3.Distance(rightLower.position, hand.position);
            RestWristTarget = hand.position + InBarrel(hold.aimShift) * arm;
            Reach(rightUpper, rightLower, hand, null, RestWristTarget, InBarrel(hold.aimElbow), Vector3.zero);
            hand.rotation = turn;
            PlaceGun();
        }

        /// <summary>
        /// The low ready of a two-hand gun by its fit (RunFit): the barrel's line, the right wrist's place and the elbow in
        /// the frame of the shoulders, the hand on the gun by its grip. The weight blends to the aim clip's arm.
        /// </summary>
        private void RestArms(float aimWeight) => PoseArms(hold.Rest, aimWeight, hand.localRotation * hold.HandTurn, hold.restTilts);

        /// <summary>
        /// His chest's lean ahead now, degrees: the line from the spine bone to the neck against the vertical, in the frame of his
        /// shoulders (RestFrame). Ahead is positive.
        /// </summary>
        public float ChestLean
        {
            get
            {
                Transform spine = animator != null ? animator.GetBoneTransform(HumanBodyBones.Spine) : null;
                Transform neck = animator != null ? animator.GetBoneTransform(HumanBodyBones.Neck) : null;
                if (spine == null || neck == null || rightUpper == null || leftUpper == null) return 0f;
                RestFrame(out _, out Vector3 forward);
                Vector3 v = neck.position - spine.position;
                return Mathf.Atan2(Vector3.Dot(v, forward), v.y) * Mathf.Rad2Deg;
            }
        }

        private const float MinRestTilt = -10f, MaxRestTilt = 40f; // degrees the low ready leans with the chest, PROPOSED

        private void PoseArms(HoldOffsets.HoldPose pose, float clipWeightNow, Quaternion clipHand, bool tilts = false)
        {
            Quaternion clipUpper = rightUpper.localRotation, clipLower = rightLower.localRotation;
            RestFrame(out Vector3 fRight, out Vector3 fForward);
            // The low ready leans with the chest (2026-11-27, the T70 Guard's run): the frame of the shoulders stays level, so in a
            // run the chest leaned ahead into the hanging forearm (5.7 cm through his chest armour). The whole hold turns about his
            // shoulder line by the lean past the standing pose it was fitted on: standing, it is the fitted hold.
            Vector3 fUp = Vector3.up;
            if (tilts)
            {
                Quaternion tilt = Quaternion.AngleAxis(Mathf.Clamp(ChestLean - hold.restLeanZero, MinRestTilt, MaxRestTilt), fRight);
                fForward = tilt * fForward;
                fUp = tilt * Vector3.up;
            }
            Vector3 aim = Quaternion.AngleAxis(-pose.aim.x, fUp) * Quaternion.AngleAxis(pose.aim.y, fRight) * fForward;
            aim = Shake(aim).normalized;
            Quaternion muzzleLocal = Quaternion.Inverse(gun.rotation) * muzzle.rotation;
            Quaternion gunTurn = Quaternion.AngleAxis(pose.aim.z, aim) * Quaternion.LookRotation(aim, fUp) * Quaternion.Inverse(muzzleLocal);
            float arm = Vector3.Distance(rightUpper.position, rightLower.position) + Vector3.Distance(rightLower.position, hand.position);
            Vector3 InFrame(Vector3 v) => fRight * v.x + fUp * v.y + fForward * v.z;
            RestWristTarget = rightUpper.position + InFrame(pose.wrist) * arm;
            Reach(rightUpper, rightLower, hand, null, RestWristTarget, InFrame(pose.elbow), Vector3.zero);
            hand.rotation = gunTurn * Quaternion.Inverse(hold.GripRotation);
            if (clipWeightNow > 0f)
            {
                rightUpper.localRotation = Quaternion.Slerp(rightUpper.localRotation, clipUpper, clipWeightNow);
                rightLower.localRotation = Quaternion.Slerp(rightLower.localRotation, clipLower, clipWeightNow);
                hand.localRotation = Quaternion.Slerp(hand.localRotation, clipHand, clipWeightNow);
            }
            PlaceGun();
        }

        /// <summary>
        /// The muzzle of the low ready: both arms and the gun swing down about the line through his shoulders, so the hands,
        /// the wrists, the elbows and the left arm's reach stay as in the aim. The old low ready put the butt in the shoulder
        /// pocket and turned the forearm into the hand's line: the hand points steeply down on a lowered gun, so the right
        /// elbow rose over the shoulder (the forearm 1.6 times past its twist) and the left hand stopped 8 to 19 cm short.
        /// The escort: level, to her.
        /// </summary>
        private void LowerGun(Vector3 flatForward, Vector3 right)
        {
            float weight = 1f - clipWeight;
            Vector3 line = rightUpper.position - leftUpper.position;
            Vector3 axis = Vector3.ProjectOnPlane(line, Vector3.up);
            axis = axis.sqrMagnitude > 1e-4f ? axis.normalized : right;
            if (Escorting)
            {
                rightUpper.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(muzzle.forward, flatForward), weight) * rightUpper.rotation;
                PlaceGun();
                return;
            }
            if (leftGrip == null)
            {
                // One hand: ahead and down, not across (the clip's hold crosses the body: the gun went through the shield).
                if (shield == null) TryGetComponent(out shield); // round 477: no error string when there is none
                float clear = shield != null && shield.IsUp ? ShieldClear : 0f;
                Vector3 want = Quaternion.AngleAxis(clear, Vector3.up) * Quaternion.AngleAxis(LowReadyDown, right) * flatForward;
                rightUpper.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(muzzle.forward, Shake(want)), weight) * rightUpper.rotation;
                PlaceGun();
                return;
            }
            Vector3 raised = hand.position;
            float down = -Mathf.Asin(Mathf.Clamp(muzzle.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            float swing = Mathf.Clamp(LowReadyDown - down, -MaxLowReadySwing, MaxLowReadySwing) * weight;
            rightUpper.rotation = Quaternion.AngleAxis(swing, axis) * rightUpper.rotation;
            // The swing alone brings the hands back into the vest: part of the way back to the raised place, the gun's turn kept.
            Quaternion turn = hand.rotation;
            Reach(rightUpper, rightLower, hand, null, Vector3.Lerp(hand.position, raised, LowReadyAhead * weight), rightLower.position - rightUpper.position, Vector3.zero);
            hand.rotation = turn;
            PlaceGun();
            Vector3 aim = Shake(muzzle.forward);
            if (LastShake > 0f) { rightUpper.rotation = Quaternion.FromToRotation(muzzle.forward, aim) * rightUpper.rotation; PlaceGun(); }
        }

        private const float ShieldClear = 14f;      // degrees to his right, off the shield, PROPOSED
        private const float MaxLowReadySwing = 60f; // degrees, PROPOSED
        private const float LowReadyAhead = 0.5f;   // of the way from the swung hand to the raised hand, PROPOSED
        private const int RightArmBones = 4;        // of HoldOffsets.KnifeBones: the right arm's come first
        private Transform[] aimArmBones;            // HoldOffsets.KnifeBones of this rig, for the low ready

        /// <summary>The gun of the low ready: as the procedural hold puts it (Shoulder, PistolHold), with the tremble.</summary>
        private void LowReadyGun(Vector3 flatForward, Vector3 right, out Vector3 position, out Quaternion rotation)
        {
            Vector3 aim = Escorting ? flatForward // the escort (round 160): "gun raised", level, to her
                : Quaternion.AngleAxis(-LowReadyIn, Vector3.up) * Quaternion.AngleAxis(LowReadyDown, right) * flatForward;
            aim = Shake(aim);
            Quaternion muzzleLocal = Quaternion.Inverse(gun.rotation) * muzzle.rotation;
            rotation = Quaternion.LookRotation(aim.normalized, Vector3.up) * Quaternion.Inverse(muzzleLocal);
            if (shouldered)
            {
                Vector3 pocket = rightUpper.position - right * PocketIn + flatForward * PocketForward - Vector3.up * PocketDown;
                position = pocket - rotation * Vector3.Scale(gun.lossyScale, stockLocal);
                return;
            }
            float arm = Vector3.Distance(rightUpper.position, rightLower.position) + Vector3.Distance(rightLower.position, hand.position);
            position = rightUpper.position + flatForward * (arm * PistolLowForward) - Vector3.up * (arm * PistolLowDown) - right * (leftGrip != null ? PistolLowIn : 0f);
        }

        /// <summary>The most a gun rolls about its barrel in the hand (the held poses of the audit stay under 25 degrees).</summary>
        public const float MaxRoll = 20f;

        /// <summary>The roll of the gun about its barrel now (the tests), in degrees from level.</summary>
        public float Roll => RollNow(out _);

        /// <summary>The roll as the gun-hold audit measures it: the up of the gun's model (not of the root: on the pistol they differ) about the barrel.</summary>
        private float RollNow(out Vector3 barrel)
        {
            barrel = muzzle != null ? muzzle.forward : Vector3.forward;
            Transform model = Model != null ? Model : gun;
            if (model == null || muzzle == null || Mathf.Abs(barrel.y) > 0.94f) return 0f; // the audit skips a barrel over 70 degrees up or down
            Vector3 up = Vector3.ProjectOnPlane(model.up, barrel), level = Vector3.ProjectOnPlane(Vector3.up, barrel);
            if (up.sqrMagnitude < 1e-6f || level.sqrMagnitude < 1e-6f) return 0f;
            return Vector3.SignedAngle(level, up, barrel);
        }

        /// <summary>
        /// The gun-hold audit (2026-11-28): in the raise to the aim the hand blends from the low-ready turn to the clip's turn while the
        /// chest turns, and the gun rolled 30 to 73 degrees on its side. The gun and the hand turn back together about the barrel line
        /// until the roll is at most MaxRoll. A gun that points almost straight up or down keeps its roll.
        /// </summary>
        private void LevelRoll()
        {
            if (gun == null || muzzle == null || hand == null || Dropped) return;
            float roll = RollNow(out Vector3 barrel);
            if (Mathf.Abs(roll) <= MaxRoll) return;
            float back = roll - Mathf.Sign(roll) * MaxRoll;
            // The gun and the hand turn together about the barrel line through the wrist: the gun keeps its place in the hand, whatever
            // branch placed it (a second PlaceGun moved the pistol of the two-hand hold, the first try of this fix).
            gun.RotateAround(hand.position, barrel, -back);
            hand.rotation = Quaternion.AngleAxis(-back, barrel) * hand.rotation;
            // The fore-grip moved with the gun: the left hand goes back on it (the shotgun's left palm was 13 to 16 cm off after the turn).
            if (leftGrip != null && hold != null && leftHand != null && leftUpper != null && leftLower != null && !HandsFree && FreeHandTo == null && LeftOnGun != 0f)
            {
                Vector3 wrist = LeftWristAt;
                // The shared cup: the elbow of this frame's LeftOnGrip (the fitted low ready, or CupElbow in the aim).
                Vector3 hint = SharedCup && leftHintNow.HasValue ? leftHintNow.Value : -transform.up - transform.right * 0.3f;
                Reach(leftUpper, leftLower, leftHand, null, wrist, hint, Vector3.zero);
                leftHand.rotation = LeftHandTurn();
                if (SharedCup && clipWeight > 0f && StrikeElbow <= 0f && !Escorting) CupOnHinge(wrist, hint, clipWeight);
                if (SharedCup && !hold.aimFitted && clipWeight >= 1f && StrikeElbow <= 0f && !Escorting) CupAim(wrist);
            }
        }

        /// <summary>The gun in the right hand by Invector's grip (HoldOffsets), in the forearm's length.</summary>
        private void PlaceGun()
        {
            float fore = Vector3.Distance(hand.position, rightLower.position);
            Quaternion turn = hand.rotation * hold.GripRotation;
            gun.SetPositionAndRotation(hand.position + hand.rotation * hold.gripOffset * fore + turn * hold.tuneGripOffset, turn);
        }

        /// <summary>The chest turns (yaw about the up axis, then pitch about the body's side) so the barrel points at the target.</summary>
        private void AimAlign(Vector3 target, float weight)
        {
            Vector3 from = muzzle.forward, want = target - muzzle.position;
            if (want.sqrMagnitude < 0.01f) return;
            // The muzzle swings with the chest: a turn of the chest also moves the muzzle toward the target. A full step to the
            // angle seen from the muzzle overshoots by (distance + lever) / distance (T57: the armour's pod gun, 2.3 m ahead of the
            // chest, stayed 38 deg off after two steps). So each step takes the lever into account, before the limits.
            float lever = Mathf.Max(0f, Vector3.Dot(muzzle.position - aimSpine.position, from));
            float distance = want.magnitude;
            float gain = distance / (distance + lever);
            want.Normalize();
            Vector3 fromFlat = Vector3.ProjectOnPlane(from, Vector3.up), wantFlat = Vector3.ProjectOnPlane(want, Vector3.up);
            if (wantFlat.sqrMagnitude < 1e-4f) wantFlat = transform.forward;
            // Round 557 (the spin bot): the yaw is measured against his hips (the root), not against the muzzle. With the target far
            // to his side or behind him at the start of an aim, the muzzle's angle to it was near 180 degrees and changed its sign as
            // the chest turned: the chest whipped from -109 to +63 degrees in two frames. Now the muzzle goes to the target's
            // bearing from the root, held within MaxAimYaw of the root (the root turns to her, DummyShooter.FaceYaw, the short way).
            Vector3 rootFlat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            float yaw = 0f;
            if (fromFlat.sqrMagnitude > 1e-4f && rootFlat.sqrMagnitude > 1e-4f)
            {
                float bearing = Mathf.Clamp(Vector3.SignedAngle(rootFlat, wantFlat, Vector3.up), -MaxAimYaw, MaxAimYaw);
                float muzzleNow = Vector3.SignedAngle(rootFlat, fromFlat, Vector3.up);
                yaw = Mathf.Clamp(Mathf.DeltaAngle(muzzleNow, bearing) * gain, -MaxAimYaw, MaxAimYaw);
            }
            yaw = Mathf.Clamp(yaw, -MaxAimYaw - aimYawThisFrame, MaxAimYaw - aimYawThisFrame); // the frame's total stays in MaxAimYaw
            aimYawThisFrame += yaw;
            Vector3 turned = Quaternion.AngleAxis(yaw, Vector3.up) * from;
            // The pitch turns about the side of the turned barrel (it was the side of the target's line: with the target behind
            // him, that axis ran along his body, and the "pitch" rolled him sideways).
            Vector3 turnedFlat = Vector3.ProjectOnPlane(turned, Vector3.up);
            Vector3 side = Vector3.Cross(Vector3.up, turnedFlat.sqrMagnitude > 1e-4f ? turnedFlat.normalized : rootFlat.normalized);
            float elevation = Mathf.Asin(Mathf.Clamp(turned.normalized.y, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(want.y, -1f, 1f));
            float pitch = Mathf.Clamp(elevation * Mathf.Rad2Deg * gain, -MaxAimPitch, MaxAimPitch);
            Quaternion turn = Quaternion.AngleAxis(pitch * weight, side) * Quaternion.AngleAxis(yaw * weight, Vector3.up);
            AimTurn += Quaternion.Angle(Quaternion.identity, turn);
            // Two joints share the bend (the chest, then the upper chest), so the back curves and does not fold at one place.
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (chest != null && chest != aimSpine)
            {
                Quaternion half = Quaternion.Slerp(Quaternion.identity, turn, 0.5f);
                chest.rotation = half * chest.rotation;
                aimSpine.rotation = half * aimSpine.rotation;
            }
            else aimSpine.rotation = turn * aimSpine.rotation;
        }

        /// <summary>
        /// vIKSolver puts the left wrist on leftHandIK, the hand turned as the vBot's (HoldOffsets.leftEuler); a two-hand pistol with no
        /// support grip of its own takes the shared cup (SharedCup). The weight blends from the arm's pose now (1: on the gun).
        /// </summary>
        private void LeftOnGrip(float weight = 1f)
        {
            if (FreeHandTo != null) return; // the escort's hand is on the civilian (FreeHand)
            Vector3 target = LeftWristAt;
            LeftArm = Vector3.Distance(leftUpper.position, leftLower.position) + Vector3.Distance(leftLower.position, leftHand.position);
            LeftReach = Vector3.Distance(leftUpper.position, target);
            float protract = Protract(leftClavicle, leftUpper, LeftArm, Vector3.Lerp(leftHand.position, target, weight));
            LeftShoulderTurn = protract;
            if (leftIK == null) leftIK = new vIKSolver(animator, AvatarIKGoal.LeftHand);
            leftIK.SetIKWeight(weight);
            Vector3? hint = null; // the side of the elbow from the shoulder
            if (hold.aimFitted && clipWeight >= 1f && !Escorting)
                hint = InBarrel(hold.aimLeftElbow).normalized;
            else if (hold.restFitted && clipWeight < 1f && !Escorting)
            {
                // The low ready's elbow, toward the clip's own as the gun rises (the side vIKSolver takes with no hint).
                RestFrame(out Vector3 fRight, out Vector3 fForward);
                Vector3 rest = fRight * hold.restLeftElbow.x + Vector3.up * hold.restLeftElbow.y + fForward * hold.restLeftElbow.z;
                Vector3 whole = leftHand.position - leftUpper.position;
                Vector3 clip = Vector3.Cross(whole, Vector3.Cross(whole, leftHand.position - leftLower.position));
                if (hold.aimFitted) clip = InBarrel(hold.aimLeftElbow);
                // The shared cup: the elbow of the way (CupElbowMove), toward the aim's (CupAim moves it) late in the raise.
                else if (SharedCup) clip = Vector3.Slerp(CupElbowMove(target), CupElbow(target), clipWeight * clipWeight);
                hint = clip.sqrMagnitude > 1e-10f ? Vector3.Slerp(rest.normalized, clip.normalized, clipWeight) : rest.normalized;
                // The shared cup on the way: the elbow up off the shoulder-to-wrist line, so the forearm passes over the belly (the guard's
                // left forearm was 0.04 to 0.08 m in his vest at a sixth to a third of the raise, the wrist 0.36 m ahead and 0.33 m down,
                // 2026-12-13). Nothing at the low ready and in the aim.
                // Early in the raise the push is out to his left, later it is up: the elbow up at a twelfth of the raise put the forearm's
                // wrist end in the vest (0.08 m), the elbow down and back put its middle in it (0.035 m).
                if (SharedCup)
                {
                    float way = Mathf.Min(1f, 8f * clipWeight * (1f - clipWeight));
                    hint = (hint.Value + Vector3.up * (CupWayUp * way * way) - fRight * (CupWayOut * Mathf.Min(1f, 16f * clipWeight * (1f - clipWeight)))).normalized;
                }
            }
            if (StrikeElbow > 0f)
            {
                // The strike's elbow, by the strike's weight (2026-11-26): the arms and the gun blend from the hold to the
                // strike, so the elbow does too. At full weight on the way back, the left upper arm twisted past its limit
                // while the gun was half back at the low ready.
                RestFrame(out Vector3 fRight, out Vector3 fForward);
                Vector3 strike = (fRight * strikeLeftElbow.x + Vector3.up * strikeLeftElbow.y + fForward * strikeLeftElbow.z).normalized;
                hint = hint.HasValue && StrikeElbow < 1f ? Vector3.Slerp(hint.Value, strike, StrikeElbow) : strike;
            }
            // The pistol with no fitted elbow: the elbow where the forearm runs on in the line of the cupped fingers (CupElbow). The
            // first try put it down and out to his left: the forearm came up under the gun and the wrist bent 69 to 76 degrees.
            if (!hint.HasValue && SharedCup) hint = CupElbow(target);
            bool cupAim = SharedCup && !hold.aimFitted && weight >= 1f && clipWeight >= 1f && StrikeElbow <= 0f && !Escorting && CupAim(target);
            if (!cupAim)
            {
                if (hint.HasValue) leftIK.SetIKHintPosition(leftUpper.position + hint.Value);
                leftHintNow = hint;
                leftIK.SetIKPosition(target);
                leftIK.SetIKRotation(LeftHandTurn());
                // The raise of the shared cup, by its weight: the upper arm turns toward the hinge's roll of the aim (CupOnHinge).
                if (SharedCup && hint.HasValue && weight >= 1f && clipWeight > 0f && StrikeElbow <= 0f && !Escorting) CupOnHinge(target, hint.Value, clipWeight);
            }
            // The fingers round the fore-end (HoldCalibration.SupportGrip): the palm under it, the fingers up its right side.
            if (leftFingerBones != null)
                for (int i = 0; i < leftFingerBones.Length; i++)
                    if (leftFingerBones[i] != null) leftFingerBones[i].localRotation = Quaternion.Slerp(leftFingerBones[i].localRotation, hold.leftFingers[i], weight);
            LeftGap = Vector3.Distance(leftHand.position, target);
            LeftGripAlong = Vector3.Dot(leftGrip.position - gun.position, muzzle.forward);
        }

        /// <summary>
        /// A one-hand gun: the vendor clip holds the left hand up at the gun (or at the face at rest). It goes to the shield's
        /// inner side (the shield guard), or down at the side.
        /// </summary>
        private void SupportHandOff(Vector3 flatForward, Vector3 right)
        {
            if (FreeHandTo != null) return;
            if (leftIK == null) leftIK = new vIKSolver(animator, AvatarIKGoal.LeftHand);
            if (shield == null) TryGetComponent(out shield); // round 477: no error string when there is none
            float arm = Vector3.Distance(leftUpper.position, leftLower.position) + Vector3.Distance(leftLower.position, leftHand.position);
            leftIK.SetIKWeight(1f);
            if (shield != null && shield.IsUp && shield.HasPoints)
            {
                // The shield on the forearm (2026-11-17, the T51 shield and its real cuff): the upper arm goes down and ahead
                // from the shoulder (EnemyShield.RestElbowLine ... AimElbowLine), the forearm from that elbow through the
                // cuff to the handle. Then the shield sits on the arm, its handle at the wrist and its cuff on the forearm;
                // the fingers round the handle toward his right, the palm to the shield.
                float blend = shield.AimBlend;
                float upper = Vector3.Distance(leftUpper.position, leftLower.position), fore = Vector3.Distance(leftLower.position, leftHand.position);
                Vector3 line = transform.rotation * Vector3.Lerp(EnemyShield.RestElbowLine, EnemyShield.AimElbowLine, blend).normalized;
                Vector3 elbowAt = leftUpper.position + line * upper;
                Vector3 wrist = elbowAt - shield.CuffLine(flatForward) * fore;
                Vector3 elbow = elbowAt + (elbowAt - (leftUpper.position + wrist) * 0.5f); // the hint past the elbow, in the arm's plane
                LeftShoulderTurn = Protract(leftClavicle, leftUpper, arm, wrist);
                leftIK.SetIKHintPosition(elbow);
                leftIK.SetIKPosition(wrist);
                shield.HoldOn(leftHand.position, leftLower.position, flatForward);
                Quaternion frame = shield.Frame;
                if (handFrames) Turn(leftHand, leftHandFrame, frame * Vector3.right, frame * Vector3.forward);
                LeftGap = Vector3.Distance(leftHand.position, shield.HandAt);
                return;
            }
            Vector3 target = leftUpper.position - Vector3.up * (arm * 0.91f) - right * 0.10f + flatForward * 0.05f;
            leftIK.SetIKHintPosition(leftLower.position - right * 0.2f - flatForward * 0.1f);
            leftIK.SetIKPosition(target);
            // The hand down at his side: the fingers along the forearm, the palm to his thigh (T55, 2026-11-18). With
            // finger bones the clip's hand turn no longer fits the gloves: Bruno saw the guard's free hand palm-forward.
            if (handFrames) Turn(leftHand, leftHandFrame, leftHand.position - leftLower.position, right);
        }

        private EnemyShield shield;

        // ── The slap (the power armour, round 310) ───────────────────────

        // Numbers PROPOSED, in parts of the arm's length from the left shoulder, in his frame (forward, right, up).
        private const float SlapContact = 0.55f;        // the place on the arc where the hand meets her
        private const float SlapHoldSeconds = 0.25f;    // the follow-through holds a beat, the arm straight out at his left
        private const float SlapRecoverSeconds = 0.35f; // back to the gun
        private float slapWeight, slapArc;
        /// <summary>The slap's pose now: 0 the arm on the gun, 1 the arm in the slap. And the hand's place on the arc: 0 armed (the
        /// forearm across the chest), SlapContact in front of him, 1 the follow-through out at his left (the tests and the bot read them).</summary>
        public float SlapWeight => slapWeight;
        public float SlapArcNow => slapArc;
        /// <summary>The slap is armed now: the arm in the armed pose, held (the aim and the circle of a slap).</summary>
        public bool SlapArmed => slapWeight > 0.9f && slapArc < 0.02f;
        /// <summary>The hand's place in his frame (x right, y up, z forward) from his left shoulder, in metres, in the last frame.</summary>
        public Vector3 SlapHandLocal { get; private set; }

        /// <summary>
        /// The back-hand slap of the free (left) arm (Bruno, 2026-11-21, the reference power_armour_smack_slap.mp4). ARMED, held through
        /// the aim and the circle, as a gun points while it aims: the forearm folded across the chest, the back of the hand up beside the
        /// right shoulder, the elbow raised and pointed ahead at her, the chest turned a little to his right. THE STRIKE, when the circle
        /// ends (DummyShooter.SlapSwingStart): the chest uncoils and the arm whips out flat across the front, the back of the hand first,
        /// to her head's height (the hit lands at SlapContactSeconds), on to the FOLLOW-THROUGH: the arm straight out at his left at
        /// about shoulder height, held a beat, then back to the gun.
        /// </summary>
        /// <summary>The slap's weight and place on the arc in this frame. False when the arm is not in a slap.</summary>
        private bool SlapState()
        {
            if (!shooter.Slaps || leftUpper == null || leftLower == null || leftHand == null || animator == null) return false;
            if (HandsFree || (health != null && health.IsDead)) { slapWeight = 0f; return false; }
            bool armed = shooter.HoldsSlot && shooter.CurrentAttack == DummyShooter.Attack.Melee && !shooter.SlapSwinging;
            float since = Time.time - shooter.SlapSwingStart;
            float contact = DummyShooter.SlapContactSeconds, strike = DummyShooter.SlapStrikeSeconds;
            float arc;
            if (armed)
            {
                arc = 0f;
                slapWeight = Mathf.MoveTowards(slapWeight, 1f, Time.deltaTime * 6f); // about 0.17 s to arm
            }
            else if (since >= 0f && since < strike + SlapHoldSeconds + SlapRecoverSeconds)
            {
                arc = since < contact ? SlapContact * Mathf.SmoothStep(0f, 1f, since / contact)
                    : since < strike ? Mathf.Lerp(SlapContact, 1f, Mathf.SmoothStep(0f, 1f, (since - contact) / (strike - contact)))
                    : 1f;
                slapWeight = since < strike + SlapHoldSeconds ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (since - strike - SlapHoldSeconds) / SlapRecoverSeconds);
            }
            else
            {
                slapWeight = Mathf.MoveTowards(slapWeight, 0f, Time.deltaTime * 4f); // an aim that broke: the arm goes back
                arc = 0f;
            }
            slapArc = slapWeight > 0f ? arc : 0f;
            return slapWeight > 0f;
        }

        /// <summary>The chest coils to his right when armed and uncoils through the strike to his left.</summary>
        private void SlapTwist()
        {
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (chest == null) return;
            float twist = Mathf.Lerp(18f, -14f, slapArc) * slapWeight;
            chest.rotation = Quaternion.AngleAxis(twist, Vector3.up) * chest.rotation;
        }

        private void SlapArm()
        {
            float arc = slapArc;
            Vector3 forward = transform.forward; forward.y = 0f; forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float arm = Vector3.Distance(leftUpper.position, leftLower.position) + Vector3.Distance(leftLower.position, leftHand.position);
            Vector3 shoulder = leftUpper.position;
            // The arc: from beside the right shoulder round the front to his left side.
            Vector3 cocked = (right * 0.85f + forward * 0.5f).normalized;
            Vector3 through = (-right * 0.9f + forward * 0.25f).normalized;
            Vector3 flat = Vector3.Slerp(cocked, through, arc);
            float before = Mathf.Clamp01(arc / SlapContact), after = Mathf.Clamp01((arc - SlapContact) / (1f - SlapContact));
            float radius = arm * (arc <= SlapContact ? Mathf.Lerp(0.6f, 0.95f, before) : Mathf.Lerp(0.95f, 0.99f, after));
            float headHeight = transform.position.y + 1.45f; // her head (1.70 m)
            float low = Mathf.Max(headHeight, shoulder.y - arm * 0.7f);
            // Armed, the hand at the height of the chest under the far shoulder (not at the face: the T49 armour's forearm hid its visor).
            float y = arc <= SlapContact ? Mathf.Lerp(shoulder.y - arm * 0.2f, low, before) : Mathf.Lerp(low, shoulder.y - arm * 0.12f, after);
            Vector3 target = new Vector3(shoulder.x, y, shoulder.z) + flat * radius;
            // The elbow: raised and ahead when armed (it points at her), then behind the hand, out to the left.
            Vector3 hint = arc <= SlapContact
                ? Vector3.Lerp(forward * arm + Vector3.up * (arm * 0.1f) - right * (arm * 0.2f), -right * arm + forward * (arm * 0.3f), before)
                : -right * arm - Vector3.up * (arm * 0.3f);
            Quaternion upper0 = leftUpper.rotation, lower0 = leftLower.rotation, hand0 = leftHand.rotation;
            Reach(leftUpper, leftLower, leftHand, null, target, hint, Vector3.zero);
            // The hand: the fingers along the forearm; armed, the back of the hand up (the palm down); in the strike the back of the
            // hand leads (the palm to his right, where the hand came from).
            if (handFrames)
            {
                Vector3 fingers = (leftHand.position - leftLower.position).normalized;
                Vector3 palmWant = Vector3.Slerp(-Vector3.up, right, Mathf.SmoothStep(0f, 1f, before));
                Vector3 palm = Vector3.ProjectOnPlane(palmWant, fingers);
                if (palm.sqrMagnitude > 1e-4f) Turn(leftHand, leftHandFrame, fingers, palm.normalized);
            }
            if (slapWeight < 1f)
            {
                leftUpper.rotation = Quaternion.Slerp(upper0, leftUpper.rotation, slapWeight);
                leftLower.rotation = Quaternion.Slerp(lower0, leftLower.rotation, slapWeight);
                leftHand.rotation = Quaternion.Slerp(hand0, leftHand.rotation, slapWeight);
            }
            Vector3 local = leftHand.position - shoulder;
            SlapHandLocal = new Vector3(Vector3.Dot(local, right), local.y, Vector3.Dot(local, forward));
        }

        // ── The knife (Invector has no knife hold; 2026-11-17) ───────────────

        /// <summary>
        /// The knife in the closed hand, the blade along the forearm's line. The hand lies straight on the forearm, the
        /// handle in the middle of the palm. At rest the arm is the animation's (the blade down at his side). The wind-up
        /// raises the hand over the shoulder while the circle closes (the blade up); the strike brings it down and ahead to
        /// her chest height. The rigs have no finger bones: the hand's own sculpt is the grip.
        /// </summary>
        private void KnifeHold(Vector3 flatForward, float swing, bool windUp)
        {
            if (knifeHold != null)
            {
                InvectorKnife(swing, windUp);
                return;
            }
            Vector3 right = Vector3.Cross(Vector3.up, flatForward);
            float arm = Vector3.Distance(rightUpper.position, rightLower.position) + Vector3.Distance(rightLower.position, hand.position);
            Vector3 over = rightUpper.position + Vector3.up * (arm * KnifeOverUp) + right * (arm * 0.05f) - flatForward * (arm * 0.05f);
            Vector3 ahead = rightUpper.position + flatForward * (arm * KnifeAheadForward) - Vector3.up * (arm * KnifeAheadDown) - right * (arm * 0.12f);
            Vector3 bend = -Vector3.up + right * 0.6f;
            if (swing >= 0f && swing < 1f)
                Reach(rightUpper, rightLower, hand, null, Vector3.Lerp(over, ahead, Mathf.SmoothStep(0f, 1f, swing)), right - flatForward * 0.3f, Vector3.zero);
            else if (windUp)
            {
                float up = shooter.Current == DummyShooter.State.Telegraph ? shooter.TelegraphProgress : 0f;
                Reach(rightUpper, rightLower, hand, null, Vector3.Lerp(hand.position, over, 0.3f + 0.7f * up), bend, Vector3.zero);
            }
            // The hand straight on the forearm, its palm kept on the side it faces now.
            Vector3 forearm = (hand.position - rightLower.position).normalized;
            TryHandFrame(true, out Vector3 fingers, out Vector3 palm);
            hand.rotation = Quaternion.FromToRotation(fingers, forearm) * hand.rotation;
            TryHandFrame(true, out fingers, out palm);
            float scale = arm / KnifeArmReference;
            gun.SetPositionAndRotation(hand.position + fingers * (PalmLength * scale) + palm * (PalmSide * scale), Quaternion.LookRotation(forearm, -palm));
            LastAim = forearm;
        }

        private HoldOffsets.Entry knifeHold;
        private Transform[] knifeBones;
        private Transform knifeGrip;
        private Vector3 knifeBladeLocal = Vector3.forward;
        private float knifeGuard;

        /// <summary>
        /// The knife by Invector's one-hand sword (2026-11-17): both arms take the poses of the sword clips on this rig
        /// (HoldOffsets: the sword idle at rest and in the walk, the slash drawn back for the wind-up, the thrust for the
        /// strike), and the knife sits in the right hand by the vendor sword's grip: its grip point (the child "grip", or
        /// its root) in the palm, the line from the grip to the tip ("muzzle") along the sword's blade. A new knife model
        /// drops in with its own grip and tip. The vendor animator's unarmed arms (the fists at the face) are not used.
        /// </summary>
        private void InvectorKnife(float swing, bool windUp)
        {
            float up = windUp ? 0.3f + 0.7f * (shooter.Current == DummyShooter.State.Telegraph ? shooter.TelegraphProgress : 0f) : 0f;
            knifeGuard = Mathf.MoveTowards(knifeGuard, up, Time.deltaTime * 4f);
            float guard = Mathf.SmoothStep(0f, 1f, knifeGuard);
            bool striking = swing >= 0f && swing < 1f;
            for (int i = 0; i < knifeBones.Length; i++)
            {
                Quaternion pose = Quaternion.Slerp(knifeHold.restArms[i], knifeHold.guardArms[i], guard);
                if (striking)
                    pose = swing < KnifeThrustAt
                        ? Quaternion.Slerp(knifeHold.guardArms[i], knifeHold.strikeArms[i], Mathf.SmoothStep(0f, 1f, swing / KnifeThrustAt))
                        : Quaternion.Slerp(knifeHold.strikeArms[i], knifeHold.restArms[i], Mathf.SmoothStep(0f, 1f, (swing - KnifeThrustAt) / (1f - KnifeThrustAt)));
                knifeBones[i].localRotation = pose;
            }
            if (striking) knifeGuard = 0f;
            float fore = Vector3.Distance(hand.position, rightLower.position);
            Quaternion blade = hand.rotation * knifeHold.GripRotation;
            gun.rotation = blade * Quaternion.FromToRotation(knifeBladeLocal, Vector3.forward);
            gun.position += hand.position + hand.rotation * knifeHold.gripOffset * fore + blade * knifeHold.tuneGripOffset - knifeGrip.position;
            LastAim = blade * Vector3.forward;
        }

        private const float KnifeThrustAt = 0.45f; // of the strike: the thrust at its end, then back to the rest, PROPOSED
        private const float KnifeOverUp = 0.45f, KnifeAheadForward = 0.75f, KnifeAheadDown = 0.35f; // of the arm's length, PROPOSED
        private const float KnifeArmReference = 0.52f; // metres: the arm the palm numbers are for (the T19 soldier)

        private bool pistolHeld;
        private float pistolRaise;
        private const float PistolRaiseRate = 5f; // per second: 0.2 s from the low ready to the aim
        private const float PistolReachBoth = 0.95f, PistolReachOne = 0.98f; // of the arm's length, ahead of the shoulders
        private const float PistolUnderShoulder = 0.12f; // metres
        private const float PistolLowForward = 0.5f, PistolLowDown = 0.55f; // of the arm's length, from the right shoulder
        private const float PistolLowIn = 0.1f; // metres toward the middle, with both hands
        private const float PistolCupUnder = 0.05f; // metres: the left palm under the grip's top

        private const float PalmLength = 0.06f; // metres from the wrist to the palm's middle, along the fingers, PROPOSED
        private const float PalmSide = 0.035f;  // metres from the bone's line to the palm's skin, PROPOSED
        private bool handFrames;
        private Quaternion rightHandFrame = Quaternion.identity, leftHandFrame = Quaternion.identity;

        /// <summary>Turns the hand so its fingers point along fingers and its palm faces palm (the frame from FindHandFrame).</summary>
        private static void Turn(Transform hand, Quaternion frame, Vector3 fingers, Vector3 palm)
        {
            if (hand == null || fingers.sqrMagnitude < 0.0001f || palm.sqrMagnitude < 0.0001f) return;
            hand.rotation = Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(frame);
        }

        /// <summary>
        /// The hand's own frame: forward the fingers, up the palm's side. With finger bones it comes from them (the
        /// middle knuckle, and the index and little knuckles). Else from the skinned mesh's bind pose (the forearm's
        /// line through the wrist; a T or an A pose: the right palm faces down and in, the left too). False with no
        /// skin or bones.
        /// </summary>
        private bool FindHandFrame(Transform handBone, Transform forearm, bool rightSide, out Quaternion frame)
        {
            frame = Quaternion.identity;
            if (handBone == null || forearm == null) return false;
            // A hand with finger bones (T55, 2026-11-18): its frame comes from the fingers. The fingers point from the wrist
            // to the middle knuckle, and the palm side follows from the line of the index and little knuckles. The
            // bind-pose guess below turned the soldier's left glove palm-out on the shield handle (Bruno: "it is inverted
            // when holding onto the shield"): the old fist gloves hid that.
            if (animator != null && animator.isHuman)
            {
                Transform middle = animator.GetBoneTransform(rightSide ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
                Transform index = animator.GetBoneTransform(rightSide ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
                Transform little = animator.GetBoneTransform(rightSide ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
                if (middle != null && index != null && little != null)
                {
                    Vector3 along = (middle.position - handBone.position).normalized;
                    Vector3 across = index.position - little.position; // toward the thumb side
                    Vector3 palmSide = rightSide ? Vector3.Cross(along, across) : Vector3.Cross(across, along);
                    if (along.sqrMagnitude > 1e-6f && palmSide.sqrMagnitude > 1e-8f)
                    {
                        Quaternion toLocal = Quaternion.Inverse(handBone.rotation);
                        frame = Quaternion.LookRotation(toLocal * along, toLocal * palmSide.normalized);
                        return true;
                    }
                }
            }
            foreach (SkinnedMeshRenderer skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.sharedMesh == null) continue;
                int h = System.Array.IndexOf(skin.bones, handBone), f = System.Array.IndexOf(skin.bones, forearm);
                Matrix4x4[] bind = skin.sharedMesh.bindposes;
                if (h < 0 || f < 0 || bind.Length <= Mathf.Max(h, f)) continue;
                Matrix4x4 handMesh = bind[h].inverse, foreMesh = bind[f].inverse;
                Vector3 fingers = ((Vector3)handMesh.GetColumn(3) - (Vector3)foreMesh.GetColumn(3)).normalized;
                Vector3 front = skin.transform.InverseTransformDirection(transform.forward);
                // A bind pose that faces away from the root (HumanoidRagdoll.BodyFront): the palm's side comes from the mesh's own front.
                int lt = System.Array.IndexOf(skin.bones, animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg)), rt = System.Array.IndexOf(skin.bones, animator.GetBoneTransform(HumanBodyBones.RightUpperLeg));
                int hp = System.Array.IndexOf(skin.bones, animator.GetBoneTransform(HumanBodyBones.Hips)), hd = System.Array.IndexOf(skin.bones, animator.GetBoneTransform(HumanBodyBones.Head));
                if (lt >= 0 && rt >= 0 && hp >= 0 && hd >= 0)
                {
                    Vector3 across = (Vector3)bind[rt].inverse.GetColumn(3) - (Vector3)bind[lt].inverse.GetColumn(3);
                    Vector3 upward = (Vector3)bind[hd].inverse.GetColumn(3) - (Vector3)bind[hp].inverse.GetColumn(3);
                    Vector3 meshFront = Vector3.Cross(across, upward).normalized;
                    front = meshFront;
                }
                Vector3 palm = rightSide ? Vector3.Cross(fingers, front) : Vector3.Cross(front, fingers);
                Quaternion handRotation = Quaternion.LookRotation(handMesh.GetColumn(2), handMesh.GetColumn(1));
                Quaternion toLocal = Quaternion.Inverse(handRotation);
                frame = Quaternion.LookRotation(toLocal * fingers, toLocal * palm);
                return true;
            }
            return false;
        }

        private const float WristBehind = 0.06f, WristUnder = 0.04f; // metres: the wrist from the grip, so the palm holds it
        /// <summary>How far each wrist stays from its target after the reach (0: on it; more: the arm is too short). The bot logs it.</summary>
        public float RightGap { get; private set; }
        public float LeftGap { get; private set; }
        /// <summary>The long-gun hold: the left arm's length (shoulder to elbow to wrist), the distance from the left shoulder to the wrist's target, and the grip point ahead of the butt along the barrel (metres). The bot logs them.</summary>
        public float LeftArm { get; private set; }
        public float LeftReach { get; private set; }
        public float LeftGripAlong { get; private set; }
        /// <summary>The degrees the left shoulder came forward for the last long-gun hold (Protract; 0: the arm reached).</summary>
        public float LeftShoulderTurn { get; private set; }

        private const float MaxProtract = 20f; // degrees: the most the support shoulder comes forward, PROPOSED

        /// <summary>
        /// The support shoulder comes forward when the wrist's target is past the straight arm, as a shooter's does on a
        /// long gun. The T49 soldier (round 181): his left arm is 0.498 m from the shoulder joint to the wrist (the T19
        /// soldier 0.527 m) and his shoulder joint sits 1 cm farther out, so the straight arm stopped 7.2 cm short of the
        /// gas launcher's grip (0.569 m from the shoulder) and 2.6 cm short of the rifle's. The clavicle turns toward the
        /// target, only as far as the arm needs and at most MaxProtract degrees (about 6 cm of reach on a 0.18 m clavicle).
        /// Returns the turn in degrees.
        /// </summary>
        private static float Protract(Transform clavicle, Transform upper, float arm, Vector3 target)
        {
            if (clavicle == null || upper == null || arm < 0.01f) return 0f;
            Vector3 c = clavicle.position, bone = upper.position - c;
            float reach = arm - 0.002f;
            if ((target - upper.position).magnitude <= reach) return 0f;
            Vector3 axis = Vector3.Cross(bone, target - c);
            if (axis.sqrMagnitude < 1e-8f) return 0f;
            axis.Normalize();
            float turn = 0f;
            while (turn < MaxProtract)
            {
                turn = Mathf.Min(MaxProtract, turn + 1f);
                if ((target - (c + Quaternion.AngleAxis(turn, axis) * bone)).magnitude <= reach) break;
            }
            clavicle.rotation = Quaternion.AngleAxis(turn, axis) * clavicle.rotation;
            return turn;
        }
        /// <summary>The right elbow over the shoulder joint, in metres (above 0: the arm is up). The bot logs it.</summary>
        public float RightElbowLift { get; private set; }

        private void OnAimStarted()
        {
            if (shooter.CurrentAttack == DummyShooter.Attack.Melee) return; // a strike has no aim pose and no click
            AimClicks++;
            ShotEffects fx = ShotEffects.Load();
            AudioClip aim = fx == null ? null
                : (shooter.WeaponKind == DummyShooter.Weapon.Rifle || shooter.WeaponKind == DummyShooter.Weapon.ArmourGuns) && fx.rifleAimClip != null ? fx.rifleAimClip
                : shooter.WeaponKind != DummyShooter.Weapon.Pistol && fx.launcherAimClip != null ? fx.launcherAimClip
                : fx.aimClip;
            if (source != null && aim != null) source.PlayOneShot(aim, 0.7f);
            SetAim(true);
        }

        private void OnAimEnded() => SetAim(false);

        private void SetAim(bool on)
        {
            if (animator == null) return;
            if (hasAiming) animator.SetBool(IsAimingId, on);
            if (hasCanAim) animator.SetBool(CanAimId, on);
        }

        private Transform[] barrels;

        /// <summary>The gun's bores in their firing order (barrel_0, barrel_1, ...), or none: one muzzle.</summary>
        private static Transform[] FindBarrels(Transform gun)
        {
            var found = new System.Collections.Generic.List<Transform>();
            for (int i = 0; ; i++)
            {
                Transform t = FindDeep(gun, "barrel_" + i);
                if (t == null) break;
                found.Add(t);
            }
            return found.ToArray();
        }

        /// <summary>The clip set of the last shot (null: none, as the pod gun). The tests read it.</summary>
        public AudioClip[] LastShotSet { get; private set; }

        private void OnFired(Vector3 origin, Vector3 direction)
        {
            Shots++;
            LastFireTime = Time.time;
            if (flashes != null)
            {
                // A gun with several bores (the T57 pod: barrel_0 to barrel_8) fires them in turn (round 274: "Barrels in turn").
                Transform bore = barrels != null && barrels.Length > 0 ? barrels[(Shots - 1) % barrels.Length] : null;
                foreach (ParticleSystem flash in flashes)
                    if (flash != null)
                    {
                        if (bore != null) flash.transform.position = bore.position;
                        // T64: the spectacle flame replaces the vendor flash (its small orange three-blade sprite showed in the flame).
                        if (!GlorifiedBody.Spectacle.SpectacleFx.Enabled) flash.Play(true);
                    }
            }
            if (smoke != null) smoke.Play(true);
            if (flashLight != null)
            {
                flashLight.enabled = true;
                lightOffAt = Time.time + lightSeconds;
            }
            ShotEffects fx = ShotEffects.Load();
            AudioClip[] set = fx == null ? null
                : shooter.CurrentAttack == DummyShooter.Attack.Rocket && fx.rocketFireClips != null && fx.rocketFireClips.Length > 0 ? ShotEffects.ForRoom(fx.rocketFireClips, fx.hallRocketFireClips, transform.position)
                : DummyShooter.IsLobbed(shooter.CurrentAttack) && fx.launcherFireClips != null && fx.launcherFireClips.Length > 0 ? ShotEffects.ForRoom(fx.launcherFireClips, fx.hallLauncherFireClips, transform.position)
                : shooter.WeaponKind == DummyShooter.Weapon.ArmourGuns ? null // the pod gun buzzes instead (PodBuzz, round 274 item 7)
                : shooter.WeaponKind == DummyShooter.Weapon.Rifle && fx.rifleFireClips != null && fx.rifleFireClips.Length > 0 ? ShotEffects.ForRoom(fx.rifleFireClips, fx.hallRifleFireClips, transform.position)
                : ShotEffects.ForRoom(fx.fireClips, fx.hallFireClips, transform.position); // the hall set in a hall room (sweep item 13)
            LastShotSet = set;
            if (set != null && fx != null) ShotEffects.LastWasHall = set == fx.hallFireClips || set == fx.hallRifleFireClips || set == fx.hallLauncherFireClips || set == fx.hallRocketFireClips;
            // T64 (Bruno, 2026-11-25): the over-the-top flash, the smoke that hangs and leaves the barrel, the louder report.
            GlorifiedBody.Spectacle.GunSmoke.Fired(this, muzzle, origin, direction, source, shooter);
            if (source != null && set != null && set.Length > 0)
            {
                AudioClip clip = set[Random.Range(0, set.Length)];
                source.pitch = Random.Range(0.95f, 1.05f);
                // The heavy report: one clip of three layers (tools/spectacle_sfx.sh), so one shot is still one sound.
                // A clip with no heavy copy (the rocket and the launcher, until Bruno picks stock clips) plays as before T64.
                AudioClip heavy = clip != null ? GlorifiedBody.Spectacle.SpectacleFx.Heavy(clip, ShotEffects.LastWasHall) : null;
                bool rocket = fx != null && (set == fx.rocketFireClips || set == fx.hallRocketFireClips);
                float gain = heavy != clip ? GlorifiedBody.Spectacle.SpectacleFx.ShotVolume() : rocket ? GlorifiedBody.Spectacle.SpectacleFx.RocketGain : 1f;
                if (heavy != null) source.PlayOneShot(heavy, gain);
            }
            if (animator != null && hasShoot) animator.SetTrigger(ShootId);
        }

        private void OnMelee(bool hit)
        {
            MeleeSwings++;
            swingStart = Time.time;
            // The vendor punch turns his chest about 70 degrees to his left (the bot holds, 2026-11-17). Under the knife's
            // sword arms the right shoulder came in front of his face, and behind a shield it went into the shield. So the
            // knife strike is the sword poses alone, and a strike behind a shield is the arm's swing alone.
            // A gun with its own fitted strike (RunFit) strikes with that pose alone too (2026-11-26). The fit has no punch
            // under it, and the punch clip lasts longer than the 0.35 s swing: on the way back his shoulders went on round to
            // 50 degrees with the left hand still on the fore grip, and the left upper arm twisted to 1.5 times its limit.
            if (shield == null) TryGetComponent(out shield); // round 477: no error string when there is none
            bool shieldUp = shield != null && shield.IsUp;
            bool ownStrike = hold != null && hold.strikeFitted;
            if (animator != null && hasWeakAttack && knifeHold == null && !shieldUp && !shooter.Slaps && !ownStrike) animator.SetTrigger(WeakAttackId); // the slap is the free arm's alone
            ShotEffects fx = ShotEffects.Load();
            if (fx != null) ShotEffects.PlayAt(hit ? ShotEffects.ForRoom(fx.meleeHitClips, fx.hallMeleeHitClips, transform.position) : fx.meleeSwingClips, transform.position + Vector3.up * 1.2f);
        }
    }
}
