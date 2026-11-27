using System.Collections.Generic;
using System.Linq;
using System.Text;
using GlorifiedBody.Enemy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace GlorifiedBody.Integration.Invector.Build
{
    /// <summary>
    /// Measures the gun holds of the armed classes on Invector's vBot (option B, 2026-11-17). For each class and vendor
    /// weapon set: the vBot and the class's figure play the same vendor aim clip, the vendor gun sits at zero on the
    /// vBot's Handler (the right hand), and the Humanoid hand frame is the same on both bodies. So the gun's place from
    /// the wrist (in the class's hand bone turn, in forearm lengths), the gun's turn in the hand and the left hand's turn
    /// against the gun's leftHandIK carry across. The rigs have no finger bones; the gloves are modelled half closed.
    /// The tune fields of an entry stay as they are. Batch:
    /// tools/unity.sh exec GlorifiedBody.Integration.Invector.Build.HoldCalibration.Build
    /// </summary>
    public static class HoldCalibration
    {
        public const string AssetPath = "Assets/_Game/Resources/Characters/hold_offsets.asset";
        private const string PosesFbx = "Assets/Invector-3rdPersonController/Shooter/3DModels/Animations/Shooter_UpperBodyPoses.fbx";
        private const string VBotPrefab = "Assets/Invector-FSMAIController/Prefabs/AI - Shooter.prefab";
        private const float ClipTime = 0.1f;

        /// <summary>The armed classes (InvectorEnemyFactory.Kinds) and their vendor weapon sets.</summary>
        /// Our own grips (T55) are for each stock gun: the weapon (DummyShooter.Weapon) and the enemy kind that holds it.
        /// Every power armour holds the T57 pod gun (round 274, the launcher kind since 2026-11-24): HoldOffsets.Find gives the
        /// launchers the entry of ArmourGuns (the same class and set).
        public static readonly (string classId, int upperBody, string weapon, string kind)[] Holds =
        {
            ("soldier", 1, "Pistol", "soldier_pistol"), ("soldier", 2, "Rifle", "soldier_rifle"), ("soldier", 2, "Shotgun", "soldier_shotgun"),
            ("soldier", 3, "GrenadeLauncher", "soldier_grenades"), ("soldier", 3, "GasLauncher", "soldier_gas"),
            ("guard", 1, "Pistol", "guard_pistol"), ("toll_guard", 1, "Pistol", "toll_guard_pistol"), ("labworker", 1, "Pistol", "labworker_pistol"),
            ("power_armour", 2, "ArmourGuns", "power_armour_guns"),
            ("guard_soldier", 2, "Laser", "soldier_laser"), // T66, the Guard laser rifle (round 453), held by the T70 Guard soldier (round 468; no finger bones: Invector's grip)
        };

        /// <summary>The classes that hold a knife (InvectorEnemyFactory: labworker_knife).</summary>
        public static readonly string[] KnifeHolders = { "labworker" };
        private const string MeleeVBotPrefab = "Assets/Invector-FSMAIController/Prefabs/AI - Arena_Blue_Melee.prefab";
        private const string MeleeClips = "Assets/Invector-3rdPersonController/Melee Combat/3DModels/Animations/";
        /// <summary>The knife poses (2026-11-17, from the probe shots): the sword idle (the blade low at his side), the slash drawn back (the wind-up), the thrust.</summary>
        private static readonly (string fbx, string clip, float at)[] KnifePoses =
        {
            (MeleeClips + "Melee_StrafeMoveset.fbx", "standing_idle", 0.3f),
            (MeleeClips + "Melee_CombatSet.fbx", "WeakAttack_SwordA", 0.10f),
            (MeleeClips + "Melee_CombatSet.fbx", "WeakAttack_SwordA", 0.55f),
        };

        private static (string gun, string clip) SetOf(int upperBody)
        {
            switch (upperBody)
            {
                case 2: return (InvectorEnemyFactory.RiflePrefabPath, "Aiming@Rifle");
                case 3: return (InvectorEnemyFactory.LauncherPrefabPath, "Aiming@Shotgun");
                default: return (InvectorEnemyFactory.GunPrefabPath, "Aiming@Pistol");
            }
        }

        [MenuItem("GlorifiedBody/Content/Calibrate the Gun Holds", priority = 24)]
        public static void Build()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var set = AssetDatabase.LoadAssetAtPath<HoldOffsets>(AssetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<HoldOffsets>();
                AssetDatabase.CreateAsset(set, AssetPath);
            }
            var log = new StringBuilder("[HoldCalibration]");
            set.entries.RemoveAll(e => e.upperBody != 0 && !Holds.Any(h => h.classId == e.classId && h.upperBody == e.upperBody)); // a set the class no longer holds
            // The entries of a class and set with no weapon go where the set now has a grip for each weapon.
            set.entries.RemoveAll(e => string.IsNullOrEmpty(e.weapon) && Holds.Any(h => h.classId == e.classId && h.upperBody == e.upperBody && !string.IsNullOrEmpty(h.weapon)));
            // A weapon's grip the class no longer holds (round 468: the laser rifle went from the T49 soldier to the T70 Guard).
            set.entries.RemoveAll(e => e.upperBody != 0 && !string.IsNullOrEmpty(e.weapon) && !Holds.Any(h => h.classId == e.classId && h.upperBody == e.upperBody && h.weapon == e.weapon));
            foreach (var (classId, upperBody, weapon, kind) in Holds)
            {
                HoldOffsets.Entry entry = set.entries.Find(e => e.classId == classId && e.upperBody == upperBody && (e.weapon ?? "") == weapon);
                if (entry == null)
                {
                    entry = new HoldOffsets.Entry { classId = classId, upperBody = upperBody, weapon = weapon };
                    set.entries.Add(entry);
                }
                if (Measure(classId, upperBody, weapon, kind, entry, out string line)) log.Append("\n  ").Append(line);
                else log.Append($"\n  {classId} {upperBody} {weapon}: NOT MEASURED ({line})");
            }
            foreach (string classId in KnifeHolders)
            {
                HoldOffsets.Entry entry = set.Find(classId, 0);
                if (entry == null)
                {
                    entry = new HoldOffsets.Entry { classId = classId, upperBody = 0 };
                    set.entries.Add(entry);
                }
                log.Append("\n  ").Append(MeasureKnife(classId, entry));
            }
            set.entries.Sort((a, b) => a.classId == b.classId ? a.upperBody.CompareTo(b.upperBody) : string.CompareOrdinal(a.classId, b.classId));
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        private static bool Measure(string classId, int upperBody, string weapon, string kind, HoldOffsets.Entry entry, out string line)
        {
            var (gunPath, clipName) = SetOf(upperBody);
            handScale = HandScales.TryGetValue(classId, out float hs) ? hs : 1f;
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(PosesFbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == clipName);
            if (clip == null) { line = "no clip " + clipName; return false; }
            var graphs = new List<PlayableGraph>();
            GameObject vbot = null, figure = null, vGun = null;
            try
            {
                vbot = Spawn(VBotPrefab, new Vector3(-1.5f, 0f, 0f));
                figure = Spawn($"{CreateCharacterAssetsFolder}/{classId}.prefab", new Vector3(1.5f, 0f, 0f));
                if (vbot == null || figure == null) { line = "a prefab is missing"; return false; }
                Animator v = vbot.GetComponentInChildren<Animator>(), u = figure.GetComponentInChildren<Animator>();
                graphs.Add(Sample(v, clip));
                graphs.Add(Sample(u, clip));
                Transform vHand = v.GetBoneTransform(HumanBodyBones.RightHand), uHand = u.GetBoneTransform(HumanBodyBones.RightHand);
                Transform vFore = v.GetBoneTransform(HumanBodyBones.RightLowerArm), uFore = u.GetBoneTransform(HumanBodyBones.RightLowerArm);
                Transform vLeft = v.GetBoneTransform(HumanBodyBones.LeftHand), uLeft = u.GetBoneTransform(HumanBodyBones.LeftHand);
                Transform handler = FindDeep(vHand, "Handler");
                if (handler == null) { line = "the vBot has no Handler"; return false; }
                for (int i = handler.childCount - 1; i >= 0; i--) Object.DestroyImmediate(handler.GetChild(i).gameObject);
                vGun = Spawn(gunPath, Vector3.zero);
                vGun.transform.SetParent(handler, false);
                vGun.transform.localPosition = Vector3.zero;
                vGun.transform.localRotation = Quaternion.identity;
                float vForearm = Vector3.Distance(vHand.position, vFore.position);
                entry.gripOffset = Quaternion.Inverse(uHand.rotation) * (vGun.transform.position - vHand.position) / vForearm;
                entry.gripEuler = (Quaternion.Inverse(uHand.rotation) * vGun.transform.rotation).eulerAngles;
                entry.leftEuler = (Quaternion.Inverse(vLeft.rotation) * uLeft.rotation).eulerAngles;
                string own = "";
                // The arms of the aim clip, for the low ready (EnemyGun.ClipHoldPose): before the hand turns below.
                entry.aimArms = HoldOffsets.KnifeBones.Select(b => u.GetBoneTransform(b)).Select(t => t != null ? t.localRotation : Quaternion.identity).ToArray();
                entry.handEuler = Vector3.zero;
                entry.gripFingers = null;
                entry.leftFingers = null;
                entry.leftOffset = Vector3.zero;
                if (kind != null && Shapes.TryGetValue(weapon, out GunShape shape) && FingerGrip(u, shape, out Vector3 gunAt, out Quaternion gunTurn, out string fit)
                    && FieldOf(kind) is GunField field)
                {
                    float uForearm = Vector3.Distance(uHand.position, uFore.position);
                    entry.gripOffset = Quaternion.Inverse(uHand.rotation) * (gunAt - uHand.position) / uForearm;
                    entry.gripEuler = (Quaternion.Inverse(uHand.rotation) * gunTurn).eulerAngles;
                    // The gun keeps Invector's aim (the vBot's gun turn in the clip): the hand turns at the wrist to it.
                    Quaternion turnHand = vGun.transform.rotation * Quaternion.Inverse(gunTurn);
                    entry.handEuler = (Quaternion.Inverse(uHand.rotation) * turnHand * uHand.rotation).eulerAngles;
                    Vector3 foreLine = uHand.position - uFore.position;
                    Transform middle = u.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                    Vector3 handLine = middle.position - uHand.position;
                    turnHand.ToAngleAxis(out float turnAngle, out _);
                    // The hand turned as in the game, the gun where the game puts it: then the fingers close on the grip.
                    Vector3 gunFromHand = gunAt - uHand.position;
                    uHand.rotation = turnHand * uHand.rotation;
                    entry.gripFingers = FingerPose(u, shape, field, uHand.position + turnHand * gunFromHand, vGun.transform.rotation, out string fingers);
                    entry.leftOffset = Vector3.zero;
                    entry.leftFingers = null;
                    string supportLog = "";
                    // The two-hand pistol (the lab worker): the left hand cups the right one, not a fore-end. It keeps the vBot's turn.
                    string supportLine = field.HasSupport ? "" : "no support point";
                    // An upright front grip (the gas launcher): the left hand wraps it as the right hand wraps a pistol grip.
                    bool gripped = false;
                    // The lab worker's pistol in two hands: the left hand wraps the right hand's fingers on the grip (2026-11-24).
                    bool cup = classId == "labworker" && weapon == "Pistol";
                    field.Skin = cup ? CupFingers : 0f;
                    if (field.HasSupport && FrontGrips.TryGetValue(cup ? "PistolCup" : weapon, out FrontGrip front)) gripped = UprightGrip(u, front, field, entry, out supportLine);
                    else if (field.HasSupport && weapon != "Pistol") gripped = SupportGrip(u, shape, field, entry, out supportLine);
                    field.Skin = 0f;
                    if (gripped) supportLog = "; " + supportLine;
                    else
                    {
                        supportLog = $"; SUPPORT NONE ({supportLine})";
                        if (field.HasSupport) { entry.leftEuler = (Quaternion.Inverse(vLeft.rotation) * uLeft.rotation).eulerAngles; entry.leftOffset = Vector3.zero; }
                    }
                    own = $"; OWN GRIP from the fingers: {fit}; {fingers}{supportLog}; the hand turns {turnAngle:0} deg at the wrist to Invector's aim (the wrist bend {Vector3.Angle(foreLine, handLine):0} -> {Vector3.Angle(foreLine, turnHand * handLine):0} deg)";
                }
                line = $"{classId} {upperBody} {weapon} ({clipName}): grip {entry.gripOffset} forearms, turn {entry.gripEuler}, left {entry.leftEuler}; " +
                       $"the hand bones differ by {Quaternion.Angle(vHand.rotation, uHand.rotation):0.0} deg (right) and {Quaternion.Angle(vLeft.rotation, uLeft.rotation):0.0} deg (left){own}";
                return true;
            }
            finally
            {
                foreach (PlayableGraph g in graphs) if (g.IsValid()) g.Destroy();
                if (vbot != null) Object.DestroyImmediate(vbot);
                if (figure != null) Object.DestroyImmediate(figure);
                if (vGun != null) Object.DestroyImmediate(vGun);
            }
        }

        /// <summary>
        /// A stock gun's grip in the frame of the gun's root (x right, y up, z the aim; metres), read from its mesh
        /// (HoldBaseline.DumpGuns, 2026-11-18): the index pad's middle on the trigger's face, the grip's lean back from the
        /// gun's up, the knuckles' line right of the gun's middle plane (half the grip and half a finger), the grip's half
        /// width, and the thumb's last joint and tip along the left side (PROPOSED).
        /// </summary>
        private sealed class GunShape
        {
            public Vector3 trigger, thumbJoint, thumbTip;
            public float rake, knuckleSide, halfWidth;
        }

        private static readonly Dictionary<string, GunShape> Shapes = new Dictionary<string, GunShape>
        {
            // W1a, 0.267 m: the trigger's face at z 8.8 cm, 5 cm over the root; the grip 3.4 cm wide, 14 degrees back.
            ["Pistol"] = new GunShape { trigger = new Vector3(0f, 0.050f, 0.096f), rake = 14f, knuckleSide = 0.027f, halfWidth = 0.017f,
                thumbJoint = new Vector3(-0.026f, 0.072f, -0.004f), thumbTip = new Vector3(-0.026f, 0.066f, 0.026f) },
            // W2b: the root at the grip's foot; the grip leans 28 degrees; the trigger's face at z 12.2, y 8.7 cm.
            ["Rifle"] = new GunShape { trigger = new Vector3(0f, 0.087f, 0.131f), rake = 28f, knuckleSide = 0.023f, halfWidth = 0.013f,
                thumbJoint = new Vector3(-0.022f, 0.105f, 0.030f), thumbTip = new Vector3(-0.022f, 0.100f, 0.060f) },
            // W3a: a straight stock; the hand on its wrist; the trigger's face at z 7.8, y 5.5 cm.
            ["Shotgun"] = new GunShape { trigger = new Vector3(0f, 0.055f, 0.087f), rake = 40f, knuckleSide = 0.022f, halfWidth = 0.013f,
                thumbJoint = new Vector3(-0.021f, 0.092f, 0.000f), thumbTip = new Vector3(-0.021f, 0.088f, 0.030f) },
            // W4b: a short grip at z 2 to 5 cm; the trigger's face at z 11.5, y 5 cm.
            ["GrenadeLauncher"] = new GunShape { trigger = new Vector3(0f, 0.050f, 0.124f), rake = 28f, knuckleSide = 0.020f, halfWidth = 0.010f,
                thumbJoint = new Vector3(-0.019f, 0.075f, 0.020f), thumbTip = new Vector3(-0.019f, 0.072f, 0.050f) },
            // W5a: a thumbhole stock, its grip nearly upright; the trigger's face at z 7.7, y 9.5 cm.
            ["GasLauncher"] = new GunShape { trigger = new Vector3(0f, 0.095f, 0.086f), rake = 8f, knuckleSide = 0.024f, halfWidth = 0.014f,
                thumbJoint = new Vector3(-0.023f, 0.095f, 0.000f), thumbTip = new Vector3(-0.023f, 0.092f, 0.030f) },
            // T57, the pod gun of the power armour (round 274), from its Blender script (build_gun.py), for a gauntlet three times
            // a glove: the root at the middle of the pistol grip; the grip 9.6 cm wide, 15 degrees back; the trigger's face at
            // z 18.5, y 11 cm; the trigger housing's bottom at y 16.5 cm, the receiver's bottom at y 25 cm.
            ["ArmourGuns"] = new GunShape { trigger = new Vector3(0f, 0.110f, 0.212f), rake = 15f, knuckleSide = 0.076f, halfWidth = 0.048f,
                thumbJoint = new Vector3(-0.075f, 0.130f, 0.020f), thumbTip = new Vector3(-0.075f, 0.120f, 0.100f) },
            // T66, the Guard laser rifle (round 453), from its Blender script (build_rifle.py): the root at the middle of the
            // pistol grip; the grip 3.2 cm wide, about 12 degrees back; the trigger's front face at z 7.9 cm, its middle at y 5 cm;
            // the receiver (7.2 cm wide) over the grip from y 5.7 cm. The thumb along the grip's left side under the receiver.
            ["Laser"] = new GunShape { trigger = new Vector3(0f, 0.050f, 0.088f), rake = 12f, knuckleSide = 0.025f, halfWidth = 0.016f,
                thumbJoint = new Vector3(-0.024f, 0.045f, -0.010f), thumbTip = new Vector3(-0.022f, 0.042f, 0.022f) },
        };

        /// <summary>
        /// The size of a class's fingers against a glove's (FingerRadius and the margins of FingerPose). The T55 gauntlet of
        /// the power armour is about 26 cm across the knuckles, three times the soldier's glove (8.6 cm), PROPOSED.
        /// </summary>
        private static readonly Dictionary<string, float> HandScales = new Dictionary<string, float> { ["power_armour"] = 3f };
        private static float handScale = 1f;

        private static bool FingerGrip(Animator a, GunShape shape, out Vector3 at, out Quaternion turn, out string log)
        {
            at = Vector3.zero; turn = Quaternion.identity; log = "";
            Transform B(HumanBodyBones b) => a.GetBoneTransform(b);
            Transform hand = B(HumanBodyBones.RightHand);
            Transform i1 = B(HumanBodyBones.RightIndexProximal), i2 = B(HumanBodyBones.RightIndexIntermediate), i3 = B(HumanBodyBones.RightIndexDistal);
            Transform m1 = B(HumanBodyBones.RightMiddleProximal), m2 = B(HumanBodyBones.RightMiddleIntermediate), m3 = B(HumanBodyBones.RightMiddleDistal);
            Transform r1 = B(HumanBodyBones.RightRingProximal), l1 = B(HumanBodyBones.RightLittleProximal), l2 = B(HumanBodyBones.RightLittleIntermediate);
            Transform t1 = B(HumanBodyBones.RightThumbProximal), t3 = B(HumanBodyBones.RightThumbDistal);
            if (hand == null || i1 == null || i2 == null || i3 == null || m1 == null || m2 == null || m3 == null || r1 == null || l1 == null || l2 == null) return false;
            Vector3 along = (m1.position - hand.position).normalized;
            Vector3 across = i1.position - l1.position; // from the little knuckle to the index knuckle: up the grip
            Vector3 palm = Vector3.Cross(along, across).normalized;
            Vector3 right = -palm;
            Vector3 gripUp = Vector3.ProjectOnPlane(across, right).normalized;
            Vector3 gripLocal = Quaternion.AngleAxis(shape.rake, Vector3.right) * Vector3.up; // up the grip leans forward
            turn = Quaternion.LookRotation(Vector3.Cross(right, gripUp), gripUp) * Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(Vector3.right, gripLocal), gripLocal));
            Vector3 pad = i3.childCount > 0 ? Vector3.Lerp(i3.position, i3.GetChild(0).position, 0.5f) : i3.position + (i3.position - i2.position) * 0.42f;
            at = pad - turn * shape.trigger;
            Vector3 knuckles = (i1.position + m1.position + r1.position + l1.position) * 0.25f;
            float side = Vector3.Dot(knuckles - at, right) - shape.knuckleSide;
            at += right * side;
            Quaternion toGun = Quaternion.Inverse(turn);
            Vector3 root = at;
            string G(Transform t) => t != null ? (toGun * (t.position - root) * 100f).ToString("F1") : "-";
            log = $"index pad {(toGun * (pad - root) * 100f).ToString("F1")} cm (the trigger {(shape.trigger * 100f).ToString("F1")}), the knuckles moved {side * 100f:0.0} cm to the side; " +
                  $"wrist {G(hand)}, knuckles index {G(i1)} little {G(l1)}, middle PIP {G(m2)} DIP {G(m3)}, little PIP {G(l2)}, thumb {G(t1)} tip joint {G(t3)} cm";
            return true;
        }

        private const float FingerRadius = 0.009f;
        private static readonly Dictionary<string, GunField> Fields = new Dictionary<string, GunField>();

        /// <summary>The distance field of the stock gun of an enemy kind (built once a run), or null.</summary>
        private static GunField FieldOf(string kind)
        {
            if (Fields.TryGetValue(kind, out GunField known)) return known;
            GunField field = null;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{InvectorEnemyFactory.PrefabFolder}/{kind}.prefab");
            if (source != null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
                EnemyGun enemyGun = go.GetComponentInChildren<EnemyGun>(true);
                Transform gun = enemyGun != null ? new SerializedObject(enemyGun).FindProperty("gun").objectReferenceValue as Transform : null;
                if (gun != null)
                {
                    field = GunField.Build(gun, handScale);
                    Transform left = FindDeep(gun, "leftHandIK");
                    if (left != null) field.SetSupport(Quaternion.Inverse(gun.rotation) * (left.position - gun.position), Quaternion.Inverse(gun.rotation) * left.rotation);
                }
                Object.DestroyImmediate(go);
            }
            Fields[kind] = field;
            return field;
        }

        /// <summary>
        /// Our own support grip for the left hand (T55, 2026-11-18): the palm under the fore-end at the support point
        /// (leftHandIK), facing up and a little to the right; the hand's line forward and a little to the right; then the
        /// fingers up the fore-end's right side and the thumb along its left side (FingerPose). Fills the entry's leftOffset,
        /// leftEuler and leftFingers. False with no support point, no fore-end under it, or no finger bones.
        /// </summary>
        private static bool SupportGrip(Animator a, GunShape shape, GunField field, HoldOffsets.Entry entry, out string log)
        {
            log = "";
            if (field == null || !field.HasSupport) return false;
            Transform hand = a.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform i1 = a.GetBoneTransform(HumanBodyBones.LeftIndexProximal), m1 = a.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            Transform r1 = a.GetBoneTransform(HumanBodyBones.LeftRingProximal), l1 = a.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
            if (hand == null || i1 == null || m1 == null || r1 == null || l1 == null) return false;
            Vector3 support = field.Support;
            float bottom = float.NaN;
            for (float y = support.y; y < support.y + 0.20f; y += 0.002f)
                if (field.Distance(new Vector3(0f, y, support.z)) <= 0.003f) { bottom = y; break; } // a thin shell (the handguard) reads a little over zero
            if (float.IsNaN(bottom)) { log = "no fore-end over the support point"; return false; }
            Vector3 along = (m1.position - hand.position).normalized;
            Vector3 palm = Vector3.Cross(i1.position - l1.position, along).normalized;
            Quaternion frameLocal = Quaternion.Inverse(hand.rotation) * Quaternion.LookRotation(along, palm); // the hand's own frame in the bone
            Vector3 up = new Vector3(SupportPalmRight, 1f, 0f).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(new Vector3(SupportFingersRight, 0f, 1f), up).normalized;
            Quaternion handInGun = Quaternion.LookRotation(forward, up) * Quaternion.Inverse(frameLocal);
            Vector3 knuckles = (i1.position + m1.position + r1.position + l1.position) * 0.25f;
            Vector3 palmMiddle = Quaternion.Inverse(hand.rotation) * ((hand.position + knuckles) * 0.5f + palm * PalmSkin - hand.position);
            Vector3 wrist = new Vector3(0f, bottom, support.z) - handInGun * palmMiddle;
            entry.leftOffset = wrist - support;
            entry.leftEuler = (Quaternion.Inverse(field.SupportTurn) * handInGun).eulerAngles;
            // The fingers in a gun frame round the hand where it stands: the hand's bone gets its turn in that frame.
            Quaternion gunTurn = hand.rotation * Quaternion.Inverse(handInGun);
            Vector3 gunAt = hand.position - gunTurn * wrist;
            entry.leftFingers = FingerPose(a, shape, field, gunAt, gunTurn, out string fingers, true, bottom);
            log = $"SUPPORT: the fore-end's bottom {bottom * 100f:0.0} cm at z {support.z * 100f:0.0} cm, the wrist {(entry.leftOffset * 100f).ToString("F1")} cm from leftHandIK; {fingers}";
            return entry.leftFingers != null;
        }

        /// <summary>
        /// An upright front grip in the gun's frame (metres): its middle line from the foot to the top, the height of the
        /// index knuckle (under the barrel), how far forward of the middle line the knuckles sit, and the hand's numbers
        /// (halfWidth, knuckleSide, the thumb's last joint and tip; trigger and rake are not used). Read from the mesh
        /// (HoldBaseline.DumpGuns, 2026-11-18), PROPOSED.
        /// </summary>
        private sealed class FrontGrip
        {
            public Vector3 foot, top;
            public float indexKnuckle, knuckleForward;
            public GunShape hand;
        }

        private static readonly Dictionary<string, FrontGrip> FrontGrips = new Dictionary<string, FrontGrip>
        {
            // W5a: the front grip at z 31.3 to 36.3 cm, y 0.5 to 10 cm, 2.7 cm wide; the barrel's bottom at y 11 cm.
            // The left thumb round the back of the grip, along its right side under the barrel (the right hand's thumb, mirrored).
            ["GasLauncher"] = new FrontGrip
            {
                foot = new Vector3(-0.0015f, 0.005f, 0.332f), top = new Vector3(-0.0015f, 0.090f, 0.343f), indexKnuckle = 0.088f, knuckleForward = 0.008f,
                hand = new GunShape { halfWidth = 0.0135f, knuckleSide = 0.024f,
                    thumbJoint = new Vector3(0.020f, 0.082f, 0.326f), thumbTip = new Vector3(0.020f, 0.086f, 0.352f) },
            },
            // W1a in two hands: the pistol's own grip, with the right hand's fingers round it (CupFingers thick). The index knuckle
            // under the trigger guard, the left thumb along the left side under the slide.
            ["PistolCup"] = new FrontGrip
            {
                foot = new Vector3(0f, -0.030f, 0.028f), top = new Vector3(0f, 0.040f, 0.045f), indexKnuckle = 0.034f, knuckleForward = 0.016f,
                hand = new GunShape { halfWidth = 0.033f, knuckleSide = 0.047f,
                    thumbJoint = new Vector3(-0.030f, 0.056f, 0.012f), thumbTip = new Vector3(-0.030f, 0.060f, 0.042f) },
            },
            // T57, the armour's pod gun: the fore grip at z 74.5 cm, y -8 to 17.5 cm, 10.4 cm wide (ribs 11.2); the pod's mount at y 17.5 cm.
            ["ArmourGuns"] = new FrontGrip
            {
                foot = new Vector3(0f, -0.080f, 0.745f), top = new Vector3(0f, 0.175f, 0.745f), indexKnuckle = 0.145f, knuckleForward = 0.025f,
                hand = new GunShape { halfWidth = 0.054f, knuckleSide = 0.082f,
                    thumbJoint = new Vector3(0.066f, 0.135f, 0.698f), thumbTip = new Vector3(0.070f, 0.140f, 0.785f) },
            },
        };

        /// <summary>
        /// Our own left grip on an upright front grip (2026-11-18, Bruno: "Yes, do it", on the gas launcher's left hand):
        /// the palm on the grip's left side, the line of the knuckles along the grip, the index knuckle under the barrel;
        /// then the fingers round the front to the right side and the thumb round the back (FingerPose, upright). Fills the
        /// entry's leftOffset, leftEuler and leftFingers.
        /// </summary>
        private static bool UprightGrip(Animator a, FrontGrip front, GunField field, HoldOffsets.Entry entry, out string log)
        {
            log = "";
            Transform hand = a.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform i1 = a.GetBoneTransform(HumanBodyBones.LeftIndexProximal), m1 = a.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            Transform r1 = a.GetBoneTransform(HumanBodyBones.LeftRingProximal), l1 = a.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
            if (hand == null || i1 == null || m1 == null || r1 == null || l1 == null) return false;
            Vector3 along = (m1.position - hand.position).normalized;
            Vector3 across = i1.position - l1.position; // up the grip
            Vector3 right = Vector3.Cross(across, along).normalized; // the left palm faces the gun's right
            Vector3 gripUp = Vector3.ProjectOnPlane(across, right).normalized;
            Vector3 gripLocal = (front.top - front.foot).normalized;
            Quaternion turn = Quaternion.LookRotation(Vector3.Cross(right, gripUp), gripUp) * Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(Vector3.right, gripLocal), gripLocal));
            Vector3 knuckles = (i1.position + m1.position + r1.position + l1.position) * 0.25f;
            float y = front.indexKnuckle - Vector3.Dot(i1.position - knuckles, gripUp);
            Vector3 line = Vector3.Lerp(front.foot, front.top, (y - front.foot.y) / (front.top.y - front.foot.y));
            // The knuckles' place along the gun: the given one, then 1 cm back to 3 cm forward of it (a glove scale); the
            // place with the lowest finger cost wins (the first try had the knuckles 1.5 cm behind the grip's front face).
            HumanBodyBones[] order = HoldOffsets.GripFingersLeft;
            var rest = new Quaternion[order.Length];
            for (int i = 0; i < order.Length; i++) rest[i] = a.GetBoneTransform(order[i]) is Transform t ? t.localRotation : Quaternion.identity;
            float bestCost = float.MaxValue, bestForward = front.knuckleForward;
            for (float forward = front.knuckleForward - 0.010f * handScale; forward <= front.knuckleForward + 0.0301f * handScale; forward += 0.005f * handScale)
            {
                for (int i = 0; i < order.Length; i++) if (a.GetBoneTransform(order[i]) is Transform t) t.localRotation = rest[i];
                Vector3 tryAt = knuckles - turn * new Vector3(line.x - front.hand.knuckleSide, y, line.z + forward);
                if (FingerPose(a, front.hand, field, tryAt, turn, out _, true, 0f, true) == null) return false;
                if (lastPoseCost < bestCost) { bestCost = lastPoseCost; bestForward = forward; }
            }
            for (int i = 0; i < order.Length; i++) if (a.GetBoneTransform(order[i]) is Transform t) t.localRotation = rest[i];
            Vector3 knucklesInGun = new Vector3(line.x - front.hand.knuckleSide, y, line.z + bestForward);
            Vector3 gunAt = knuckles - turn * knucklesInGun;
            Quaternion toGun = Quaternion.Inverse(turn);
            Quaternion handInGun = toGun * hand.rotation;
            Vector3 wrist = toGun * (hand.position - gunAt);
            entry.leftOffset = wrist - field.Support;
            entry.leftEuler = (Quaternion.Inverse(field.SupportTurn) * handInGun).eulerAngles;
            entry.leftFingers = FingerPose(a, front.hand, field, gunAt, turn, out string fingers, true, 0f, true);
            log = $"SUPPORT UPRIGHT: the knuckles at {(knucklesInGun * 100f).ToString("F1")} cm ({(bestForward - front.knuckleForward) * 100f:+0.0;-0.0} cm from the given place, finger cost {bestCost * 1e4f:0.0} cm2), the wrist {(entry.leftOffset * 100f).ToString("F1")} cm from leftHandIK; {fingers}";
            return entry.leftFingers != null;
        }

        private static float lastPoseCost; // the sum of the fingers' costs of the last FingerPose (UprightGrip compares knuckle places)

        private const float CupFingers = 0.015f;         // metres: the right hand's fingers on a pistol's grip, under the left hand, PROPOSED
        private const float SupportPalmRight = 0.35f;    // the left palm faces up and this much to the right (about 19 degrees), PROPOSED
        private const float SupportFingersRight = 0.35f; // the left fingers point forward and this much to the right, PROPOSED
        private const float PalmSkin = 0.02f;            // metres from the hand's bone line to the palm's skin

        /// <summary>
        /// The fingers round the grip (T55, 2026-11-18, Bruno: "not a finger even close to the trigger", "that thumb is mighty
        /// crooked"). For each finger, a search over two angles: the curl (the same bend at each joint, toward the palm) and
        /// the spread (at the knuckle, about the palm's normal). The middle, ring and little fingers: each joint and the tip a
        /// finger's half thickness from the grip. The index: its pad on the trigger. The thumb: its last joint and its tip
        /// along the frame's left side, under the slide. No point inside the gun. Returns the local turns (GripFingers order).
        /// </summary>
        private static Quaternion[] FingerPose(Animator a, GunShape shape, GunField field, Vector3 gunAt, Quaternion gunTurn, out string log,
            bool support = false, float bottom = 0f, bool upright = false)
        {
            float fingerR = FingerRadius * handScale; // a gauntlet has thicker fingers (HandScales)
            lastPoseCost = 0f;
            HumanBodyBones[] order = support ? HoldOffsets.GripFingersLeft : HoldOffsets.GripFingers;
            var bones = new Transform[order.Length];
            for (int i = 0; i < order.Length; i++)
            {
                bones[i] = a.GetBoneTransform(order[i]);
                if (bones[i] == null) { log = "no finger bones"; return null; }
            }
            Transform hand = a.GetBoneTransform(support ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Vector3 along = (bones[6].position - hand.position).normalized;
            Vector3 across = bones[3].position - bones[12].position;
            Vector3 palm = (support ? Vector3.Cross(across, along) : Vector3.Cross(along, across)).normalized;
            Quaternion toGun = Quaternion.Inverse(gunTurn);
            Vector3 G(Vector3 world) => toGun * (world - gunAt);
            var text = new StringBuilder("fingers");
            string[] names = { "thumb", "index", "middle", "ring", "little" };
            // A gauntlet's fist on an upright grip: one curl for the four fingers, the best for their sum (2026-11-24). Each finger
            // alone found a place of its own: one curled into the palm, one pointed up.
            bool fist = upright && handScale > 1f;
            const int FistSteps = 35;
            var fistCost = new float[FistSteps, FistSteps];
            float fistBase = 0f, fistCurl = 0f;
            for (int turn = fist ? 0 : 1; turn < 2; turn++)
            for (int f = fist && turn == 0 ? 1 : 0; f < 5; f++)
            {
                Transform p = bones[f * 3], m = bones[f * 3 + 1], d = bones[f * 3 + 2];
                Quaternion[] start = { p.localRotation, m.localRotation, d.localRotation };
                Vector3 Tip() => d.childCount > 0 ? d.GetChild(0).position : d.position + (d.position - m.position) * 0.85f;
                void Pose(float baseCurl, float curl, float spread)
                {
                    p.localRotation = start[0]; m.localRotation = start[1]; d.localRotation = start[2];
                    // The thumb's spread turns about the axis across its own bone (its line is not in the palm's plane).
                    Vector3 spreadAxis = palm;
                    if (f == 0)
                    {
                        Vector3 line = m.position - p.position;
                        spreadAxis = Vector3.Cross(line, Vector3.Cross(line, palm)).normalized;
                    }
                    p.rotation = Quaternion.AngleAxis(spread, spreadAxis) * p.rotation;
                    Transform[] chain = { p, m, d };
                    for (int j = 0; j < 3; j++)
                    {
                        Vector3 next = j < 2 ? chain[j + 1].position : Tip();
                        Vector3 axis = Vector3.Cross(next - chain[j].position, palm);
                        if (axis.sqrMagnitude < 1e-10f) continue;
                        chain[j].rotation = Quaternion.AngleAxis(j == 0 ? baseCurl : curl, axis.normalized) * chain[j].rotation;
                    }
                }
                float Cost()
                {
                    Vector3 pk = G(p.position), mk = G(m.position), dk = G(d.position), tk = G(Tip());
                    Vector3[] samples = { (pk + mk) * 0.5f, mk, (mk + dk) * 0.5f, dk, (dk + tk) * 0.5f, tk };
                    float cost = 0f;
                    foreach (Vector3 q in samples)
                    {
                        float inside = fingerR * 0.7f - field.Distance(q);
                        if (inside > 0f) cost += 20f * inside * inside;
                    }
                    if (upright) // the left hand on an upright grip: the right hand's pistol grip, mirrored (palm on the left side)
                    {
                        if (f == 0)
                        {
                            cost += (dk - shape.thumbJoint).sqrMagnitude + (tk - shape.thumbTip).sqrMagnitude;
                            foreach (Vector3 q in samples)
                            {
                                float over = q.y - (shape.thumbJoint.y + 0.015f * handScale);
                                if (over > 0f) cost += 4f * over * over;
                            }
                        }
                        else
                        {
                            foreach (Vector3 q in new[] { mk, dk, tk })
                            {
                                float gap = field.Distance(q) - fingerR;
                                cost += gap * gap;
                            }
                            float side = shape.halfWidth - tk.x;
                            if (side > 0f) cost += 4f * side * side;
                            if (dk.x < 0f) cost += 4f * dk.x * dk.x;
                            // Level round the grip: the tip at its knuckle's height, not fanned up or down the grip.
                            cost += 2f * (tk.y - pk.y) * (tk.y - pk.y);
                        }
                    }
                    else if (support) // the left hand under the fore-end: the fingers up its right side, the thumb along its left side
                    {
                        if (f == 0)
                            foreach (Vector3 q in new[] { dk, tk })
                            {
                                float gap = field.Distance(q) - fingerR;
                                cost += gap * gap;
                                if (q.x > -0.005f) cost += 4f * (q.x + 0.005f) * (q.x + 0.005f);
                                if (q.y < bottom + 0.01f) cost += 4f * (bottom + 0.01f - q.y) * (bottom + 0.01f - q.y);
                            }
                        else
                        {
                            foreach (Vector3 q in new[] { mk, dk, tk })
                            {
                                float gap = field.Distance(q) - fingerR;
                                cost += gap * gap;
                            }
                            if (tk.x < 0.005f) cost += 4f * (0.005f - tk.x) * (0.005f - tk.x);
                            // Round the fore-end, up its side: the last joint and the tip over its bottom, not hanging under it.
                            foreach (Vector3 q in new[] { dk, tk })
                                if (q.y < bottom + 0.01f) cost += 4f * (bottom + 0.01f - q.y) * (bottom + 0.01f - q.y);
                        }
                    }
                    else if (f == 1) // the index: the pad (the middle of the last bone) on the trigger
                        cost += ((dk + tk) * 0.5f - shape.trigger).sqrMagnitude;
                    else if (f == 0) // the thumb: its last joint and its tip along the frame's left side, under the slide
                    {
                        cost += (dk - shape.thumbJoint).sqrMagnitude + (tk - shape.thumbTip).sqrMagnitude;
                        // No part of it over the slide (Bruno: "that thumb is mighty crooked"): it goes round the grip's side.
                        foreach (Vector3 q in samples)
                        {
                            float over = q.y - (shape.thumbJoint.y + 0.015f * handScale);
                            if (over > 0f) cost += 4f * over * over;
                        }
                    }
                    else // round the grip: each joint and the tip on the grip, the tip on its left side (not round to the back)
                    {
                        foreach (Vector3 q in new[] { mk, dk, tk })
                        {
                            float gap = field.Distance(q) - fingerR;
                            cost += gap * gap;
                        }
                        float side = tk.x + shape.halfWidth;
                        if (side > 0f) cost += 4f * side * side;
                        if (dk.x > 0f) cost += 4f * dk.x * dk.x;
                    }
                    return cost;
                }
                float best = float.MaxValue, bestBase = 0f, bestCurl = 0f, bestSpread = 0f;
                float spreadRange = f == 0 ? 90f : 30f, baseLow = f == 0 || support ? -90f : -70f, baseHigh = f == 0 || support ? 90f : 40f, step = f == 0 ? 3f : 2.5f;
                float curlLow = support ? -90f : -70f, curlHigh = support ? 90f : 40f;
                // An upright grip: the left fingers bend toward the palm only (a negative curl bends them back).
                if (upright) { baseLow = f == 0 ? -60f : -20f; baseHigh = 100f; curlLow = -10f; curlHigh = 100f; }
                // A gauntlet's thick fingers: a closed fist (2026-11-24: the index pointed up past the fore grip).
                if (fist && turn == 0)
                {
                    for (int i = 0; i < FistSteps; i++)
                        for (int j = 0; j < FistSteps; j++)
                        {
                            Pose(15f + i * 2.5f, 15f + j * 2.5f, 0f);
                            fistCost[i, j] += Cost();
                        }
                    p.localRotation = start[0]; m.localRotation = start[1]; d.localRotation = start[2];
                    if (f < 4) continue;
                    float least = float.MaxValue;
                    for (int i = 0; i < FistSteps; i++)
                        for (int j = 0; j < FistSteps; j++)
                            if (fistCost[i, j] < least) { least = fistCost[i, j]; fistBase = 15f + i * 2.5f; fistCurl = 15f + j * 2.5f; }
                    continue;
                }
                if (fist && f > 0) { baseLow = baseHigh = fistBase; curlLow = curlHigh = fistCurl; spreadRange = 5f; }
                for (float baseCurl = baseLow; baseCurl <= baseHigh; baseCurl += step)
                    for (float curl = curlLow; curl <= curlHigh; curl += 2.5f)
                        for (float spread = -spreadRange; spread <= spreadRange; spread += 5f)
                        {
                            Pose(baseCurl, curl, spread);
                            float c = Cost();
                            if (c < best) { best = c; bestBase = baseCurl; bestCurl = curl; bestSpread = spread; }
                        }
                Pose(bestBase, bestCurl, bestSpread);
                lastPoseCost += best;
                Vector3 tipAt = G(Tip());
                text.Append($" {names[f]} curl {bestBase:0}/{bestCurl:0} spread {bestSpread:0} (off {Mathf.Sqrt(best) * 100f:0.0} cm, tip {(tipAt * 100f).ToString("F1")} cm, {field.Distance(tipAt) * 100f:0.0} cm from the gun)");
            }
            var pose = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) pose[i] = bones[i].localRotation;
            log = text.ToString();
            return pose;
        }

        /// <summary>
        /// The knife: the grip and the blade's line of the vendor short sword in the melee vBot's right hand (its Handler)
        /// in the sword idle, carried across the Humanoid hand frame; and the arms of the class's own rig in the three
        /// sword poses (the clip retargeted onto it), as local bone turns.
        /// </summary>
        private static string MeasureKnife(string classId, HoldOffsets.Entry entry)
        {
            var poses = new List<Quaternion[]>();
            for (int p = 0; p < KnifePoses.Length; p++)
            {
                var (fbx, clipName, at) = KnifePoses[p];
                AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == clipName);
                if (clip == null) return $"{classId} knife: NOT MEASURED (no clip {clipName})";
                var graphs = new List<PlayableGraph>();
                GameObject vbot = null, figure = null;
                try
                {
                    vbot = Spawn(MeleeVBotPrefab, new Vector3(-1.5f, 0f, 0f));
                    figure = Spawn($"{CreateCharacterAssetsFolder}/{classId}.prefab", new Vector3(1.5f, 0f, 0f));
                    if (vbot == null || figure == null) return $"{classId} knife: NOT MEASURED (a prefab is missing)";
                    Animator v = vbot.GetComponentInChildren<Animator>(), u = figure.GetComponentInChildren<Animator>();
                    graphs.Add(Sample(v, clip, at * clip.length));
                    graphs.Add(Sample(u, clip, at * clip.length));
                    var arms = new Quaternion[HoldOffsets.KnifeBones.Length];
                    for (int i = 0; i < arms.Length; i++)
                    {
                        Transform bone = u.GetBoneTransform(HoldOffsets.KnifeBones[i]);
                        arms[i] = bone != null ? bone.localRotation : Quaternion.identity;
                    }
                    poses.Add(arms);
                    if (p != 0) continue;
                    // The grip, from the sword idle.
                    Transform vHand = v.GetBoneTransform(HumanBodyBones.RightHand), uHand = u.GetBoneTransform(HumanBodyBones.RightHand);
                    Transform vFore = v.GetBoneTransform(HumanBodyBones.RightLowerArm);
                    Transform handler = FindDeep(vHand, "Handler");
                    Transform sword = handler != null ? FindDeep(handler, "SwordV_short") : null;
                    if (sword == null) return $"{classId} knife: NOT MEASURED (no sword in the melee vBot's Handler)";
                    BladeAxes(sword, out Vector3 blade, out Vector3 width);
                    entry.gripOffset = Quaternion.Inverse(uHand.rotation) * (sword.position - vHand.position) / Vector3.Distance(vHand.position, vFore.position);
                    entry.gripEuler = (Quaternion.Inverse(uHand.rotation) * Quaternion.LookRotation(blade, width)).eulerAngles;
                    entry.leftEuler = Vector3.zero;
                }
                finally
                {
                    foreach (PlayableGraph g in graphs) if (g.IsValid()) g.Destroy();
                    if (vbot != null) Object.DestroyImmediate(vbot);
                    if (figure != null) Object.DestroyImmediate(figure);
                }
            }
            entry.restArms = poses[0];
            entry.guardArms = poses[1];
            entry.strikeArms = poses[2];
            return $"{classId} knife: grip {entry.gripOffset} forearms, turn {entry.gripEuler}; arms from {string.Join(", ", KnifePoses.Select(k => $"{k.clip} {k.at:0.00}"))}";
        }

        /// <summary>The sword's blade line (from its pivot to the far end of its long side) and its width, in the world.</summary>
        private static void BladeAxes(Transform sword, out Vector3 blade, out Vector3 width)
        {
            Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
            foreach (MeshFilter mf in sword.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 local = sword.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    min = Vector3.Min(min, local);
                    max = Vector3.Max(max, local);
                }
            }
            Vector3 size = max - min, middle = (min + max) * 0.5f;
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            int along = 0, thin = 0;
            for (int i = 1; i < 3; i++)
            {
                if (size[i] > size[along]) along = i;
                if (size[i] < size[thin]) thin = i;
            }
            int across = 3 - along - thin;
            blade = sword.TransformDirection(axes[along] * Mathf.Sign(middle[along] == 0f ? 1f : middle[along])).normalized;
            width = sword.TransformDirection(axes[across]).normalized;
        }

        private const string CreateCharacterAssetsFolder = "Assets/_Game/Characters/Prefabs";

        private static GameObject Spawn(string path, Vector3 position)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.transform.SetPositionAndRotation(position, Quaternion.identity);
            for (int pass = 0; pass < 6; pass++)
                foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) Object.DestroyImmediate(mb);
            foreach (Joint j in go.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(j);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (Rigidbody r in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(r);
            Animator animator = go.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = null;
            }
            return go;
        }

        private static PlayableGraph Sample(Animator animator, AnimationClip clip) => Sample(animator, clip, ClipTime);

        private static PlayableGraph Sample(Animator animator, AnimationClip clip, float time)
        {
            PlayableGraph graph = PlayableGraph.Create("hold calibration");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "pose", animator);
            var play = AnimationClipPlayable.Create(graph, clip);
            play.SetApplyFootIK(false);
            play.SetTime(time);
            output.SetSourcePlayable(play);
            graph.Evaluate(0f);
            return graph;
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
    }
}
