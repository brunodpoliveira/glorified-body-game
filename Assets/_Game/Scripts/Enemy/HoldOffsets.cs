using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The gun in the hands for each class and vendor weapon set (option B, Bruno 2026-11-17: "Yes, build B"). Where the
    /// gun sits in the right hand (the Handler of an Invector character) and how the left hand turns on the gun's
    /// leftHandIK. HoldCalibration measures them on Invector's vBot in the same aim clip: the Humanoid hand frame is the
    /// same on both bodies, so the vBot's grip carries across. The tune fields are the corrections from the shots.
    /// EnemyGun reads them; a class with no entry keeps the procedural hold.
    /// </summary>
    public sealed class HoldOffsets : ScriptableObject
    {
        public const string ResourcePath = "Characters/hold_offsets";

        /// <summary>One pose of the arms on a gun, in the level frame of the shoulders (EnemyGun.PoseArms).</summary>
        [System.Serializable]
        public struct HoldPose
        {
            [Tooltip("The barrel: degrees left, degrees down, the gun's roll.")]
            public Vector3 aim;
            [Tooltip("The right wrist from the right shoulder: right, up, ahead, in lengths of the arm.")]
            public Vector3 wrist;
            [Tooltip("The side each elbow hangs to: right, up, ahead.")]
            public Vector3 elbow, leftElbow;

            public static HoldPose Lerp(HoldPose a, HoldPose b, float t) => new HoldPose
            {
                aim = Vector3.Lerp(a.aim, b.aim, t), wrist = Vector3.Lerp(a.wrist, b.wrist, t),
                elbow = Vector3.Lerp(a.elbow, b.elbow, t), leftElbow = Vector3.Lerp(a.leftElbow, b.leftElbow, t),
            };
        }

        [System.Serializable]
        public sealed class Entry
        {
            public string classId;
            [Tooltip("The vendor weapon set: 1 handgun, 2 rifle, 3 shotgun (EnemyGun.upperBodyId); 0 the knife (the vendor short sword's grip).")]
            public int upperBody;
            [Tooltip("The DummyShooter.Weapon this grip is for (our own grips differ for each stock gun). Empty: any weapon of the set.")]
            public string weapon;
            [Tooltip("Measured: the gun's grip from the wrist, in the hand bone's turn, in forearm lengths.")]
            public Vector3 gripOffset;
            [Tooltip("Measured: the gun's turn in the hand bone's turn.")]
            public Vector3 gripEuler;
            [Tooltip("Measured: the left hand bone's turn against the gun's leftHandIK.")]
            public Vector3 leftEuler;
            [Tooltip("Our own grip from the finger bones (T55): the hand's extra turn at the wrist in the aim clip, in the hand bone's axes, so the gun keeps Invector's aim. Zero: the vBot's grip.")]
            public Vector3 handEuler;
            [Tooltip("Our own grip (T55): the local turns of the right hand's finger bones round the grip (GripFingers order). Empty: the clip's fingers.")]
            public Quaternion[] gripFingers;
            [Tooltip("Our own support grip (T55): the left wrist from leftHandIK, in metres in the gun's axes (leftEuler then holds the hand's own turn).")]
            public Vector3 leftOffset;
            [Tooltip("Our own support grip (T55): the local turns of the left hand's finger bones round the fore-end (GripFingersLeft order). Empty: the clip's fingers.")]
            public Quaternion[] leftFingers;
            [Tooltip("Measured: both arms in the vendor aim clip on this class's rig (the local turns, KnifeBones order). The low ready is this hold with the muzzle down (2026-11-24). Empty: the procedural low ready.")]
            public Quaternion[] aimArms;
            [Header("The low ready of a two-hand gun (EnemyGun.RunFit, the bot holds with GB_HOLD_FIT=1), in the frame of his shoulders")]
            public bool restFitted;
            [Tooltip("The barrel: degrees left, degrees down, the gun's roll.")]
            public Vector3 restAim;
            [Tooltip("The right wrist from the right shoulder: right, up, ahead, in lengths of the arm.")]
            public Vector3 restWrist;
            [Tooltip("The side each elbow hangs to: right, up, ahead.")]
            public Vector3 restElbow, restLeftElbow;
            [Tooltip("The low ready leans with his chest (2026-11-27, the T70 Guard): in a run the chest leans ahead and its armour went into the hanging forearm. Off: the frame stays level.")]
            public bool restTilts;
            [Tooltip("His chest's lean ahead in the standing pose the low ready was fitted on, degrees (EnemyGun.ChestLean): the tilt is the lean past it.")]
            public float restLeanZero;
            /// <summary>The low ready as a pose.</summary>
            public HoldPose Rest => new HoldPose { aim = restAim, wrist = restWrist, elbow = restElbow, leftElbow = restLeftElbow };
            [Header("The strike with the gun (EnemyGun.RunFit): raised in the wind-up, then down ahead")]
            public bool strikeFitted;
            public HoldPose strikeUp, strikeDown;
            [Header("The aim of a two-hand gun (EnemyGun.RunFit): the arms' change to the clip's hold, in the frame of the barrel")]
            public bool aimFitted;
            [Tooltip("The right wrist (and the gun) moves this far: right, up, ahead, in lengths of the arm.")]
            public Vector3 aimShift;
            [Tooltip("The side each elbow hangs to: right, up, ahead.")]
            public Vector3 aimElbow, aimLeftElbow;
            [Header("Tuned from the shots")]
            [Tooltip("Metres in the gun's own axes: the gun moves this far in the hand.")]
            public Vector3 tuneGripOffset;
            [Tooltip("Degrees in the gun's own axes.")]
            public Vector3 tuneGripEuler;
            [Tooltip("Metres in the gun's own axes, added to leftHandIK.")]
            public Vector3 tuneLeftOffset;
            [Tooltip("Degrees in leftHandIK's own axes.")]
            public Vector3 tuneLeftEuler;

            [Header("The knife (upper body 0): the arms of Invector's one-hand sword clips, on this class's rig")]
            [Tooltip("Local turns of RightShoulder, RightUpperArm, RightLowerArm, RightHand, LeftShoulder, LeftUpperArm, LeftLowerArm, LeftHand (KnifeBones).")]
            public Quaternion[] restArms;   // Melee_StrafeMoveset standing_idle: the blade low at his side
            public Quaternion[] guardArms;  // WeakAttack_SwordA at 0.10: drawn back for the stab (the wind-up)
            public Quaternion[] strikeArms; // WeakAttack_SwordA at 0.55: the thrust

            /// <summary>True when the three knife poses are measured for every bone.</summary>
            public bool HasKnifeArms => restArms != null && guardArms != null && strikeArms != null
                && restArms.Length == KnifeBones.Length && guardArms.Length == KnifeBones.Length && strikeArms.Length == KnifeBones.Length;

            /// <summary>True when the arms of the aim clip are measured for every bone.</summary>
            public bool HasAimArms => aimArms != null && aimArms.Length == KnifeBones.Length;

            /// <summary>The hand's extra turn in its own axes for the grip (identity for the vBot's grip).</summary>
            public Quaternion HandTurn => Quaternion.Euler(handEuler);

            /// <summary>The gun's turn in the hand bone's turn, with the tune.</summary>
            public Quaternion GripRotation => Quaternion.Euler(gripEuler) * Quaternion.Euler(tuneGripEuler);

            /// <summary>The left hand bone's world turn on a leftHandIK with this world turn.</summary>
            public Quaternion LeftHand(Quaternion leftHandIK) => leftHandIK * Quaternion.Euler(tuneLeftEuler) * Quaternion.Euler(leftEuler);
        }

        /// <summary>The right hand's finger bones of the own grip, in the order of Entry.gripFingers.</summary>
        public static readonly HumanBodyBones[] GripFingers =
        {
            HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal,
            HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
            HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
            HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
            HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal,
        };

        /// <summary>The left hand's finger bones of the own support grip, in the order of Entry.leftFingers.</summary>
        public static readonly HumanBodyBones[] GripFingersLeft =
        {
            HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal,
            HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
            HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
            HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
            HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal,
        };

        /// <summary>The bones of the knife poses and of the aim clip's arms, in the order of Entry.restArms and Entry.aimArms.</summary>
        public static readonly HumanBodyBones[] KnifeBones =
        {
            HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
        };

        public List<Entry> entries = new List<Entry>();

        /// <summary>The entry for the class, the vendor set and the weapon: the weapon's own first, then one for any weapon of the set.</summary>
        public Entry Find(string classId, int upperBody, string weapon = null)
        {
            Entry own = string.IsNullOrEmpty(weapon) ? null : entries.Find(e => e.classId == classId && e.upperBody == upperBody && e.weapon == weapon);
            return own ?? entries.Find(e => e.classId == classId && e.upperBody == upperBody && string.IsNullOrEmpty(e.weapon))
                       ?? entries.Find(e => e.classId == classId && e.upperBody == upperBody);
        }

        private static HoldOffsets cached;

        public static HoldOffsets Load()
        {
            if (cached == null) cached = Resources.Load<HoldOffsets>(ResourcePath);
            return cached;
        }

        /// <summary>The class of a figure: its avatar is "&lt;class&gt;Avatar" (CreateCharacterAssets).</summary>
        public static string ClassOf(Animator animator)
        {
            if (animator == null || animator.avatar == null) return "";
            string name = animator.avatar.name;
            return name.EndsWith("Avatar") ? name.Substring(0, name.Length - "Avatar".Length) : name;
        }
    }
}
