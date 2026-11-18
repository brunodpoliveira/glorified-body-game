using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Enemy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace GlorifiedBody.Integration.Invector.Build
{
    /// <summary>
    /// The baseline of the pistol hold (Bruno, 2026-11-18: "import a placeholder invector model + gun to see if they hold
    /// the gun correctly in the first place"). Each subject plays the vendor clip Aiming@Pistol at the calibration time:
    /// the vBot with the vendor pistol on its Handler, the vBot with our stock pistol on its Handler, and each pistol
    /// class with the stock pistol where the game puts it (HoldOffsets, as EnemyGun.PlaceGun). Three close-ups each, one
    /// PNG a view, and the numbers in the log: the hand mesh against the grip, in the gun's frame.
    /// Batch: tools/unity.sh exec GlorifiedBody.Integration.Invector.Build.HoldBaseline.Render [-gbOut folder]
    /// </summary>
    public static class HoldBaseline
    {
        private const string VBotPrefab = "Assets/Invector-FSMAIController/Prefabs/AI - Shooter.prefab";
        private const string PosesFbx = "Assets/Invector-3rdPersonController/Shooter/3DModels/Animations/Shooter_UpperBodyPoses.fbx";
        private const string ClipName = "Aiming@Pistol";
        private const float ClipTime = 0.1f; // HoldCalibration.ClipTime
        private const int Size = 512;
        private static readonly string[] Kinds = { "guard_pistol", "toll_guard_pistol", "labworker_pistol", "soldier_pistol", "soldier_rifle", "soldier_shotgun", "soldier_grenades", "soldier_gas", "power_armour_guns" };
        private static string ClipOf(int upperBody) => upperBody == 2 ? "Aiming@Rifle" : upperBody == 3 ? "Aiming@Shotgun" : ClipName;

        public static void Render()
        {
            string output = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbOut", Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile),
                "MEGA/glorified/renders/game/hold_baseline_2026-11-18"));
            Directory.CreateDirectory(output);
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera camera = Camera.main;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.56f, 0.6f);
            camera.fieldOfView = 30f;
            camera.nearClipPlane = 0.02f;
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(PosesFbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == ClipName);
            HoldOffsets holds = AssetDatabase.LoadAssetAtPath<HoldOffsets>(HoldCalibration.AssetPath);
            if (clip == null || holds == null) { Debug.LogError("[HoldBaseline] no clip or no hold_offsets"); return; }

            var graphs = new List<PlayableGraph>();
            float x = 0f;
            // The stock pistol as the game builds it: the gun of the guard's prefab (the vendor root at the grip, the stock model under it).
            GameObject stockSource = Spawn($"{InvectorEnemyFactory.PrefabFolder}/guard_pistol.prefab", new Vector3(-50f, 0f, 0f), out Transform stockGun);

            // 1. The vBot and the vendor pistol: Invector's own hold.
            {
                GameObject vbot = Spawn(VBotPrefab, new Vector3(x, 0f, 0f), out _);
                Animator v = vbot.GetComponentInChildren<Animator>();
                graphs.Add(Sample(v, clip));
                Transform handler = FindDeep(v.GetBoneTransform(HumanBodyBones.RightHand), "Handler");
                for (int i = handler.childCount - 1; i >= 0; i--) Object.DestroyImmediate(handler.GetChild(i).gameObject);
                GameObject gun = Spawn(InvectorEnemyFactory.GunPrefabPath, Vector3.zero, out _);
                gun.transform.SetParent(handler, false);
                gun.transform.localPosition = Vector3.zero;
                gun.transform.localRotation = Quaternion.identity;
                Shoot(camera, output, "01_vbot_vendor_pistol", v, gun.transform);
                x += 3f;
            }
            // 2. The vBot and our stock pistol on the same Handler.
            {
                GameObject vbot = Spawn(VBotPrefab, new Vector3(x, 0f, 0f), out _);
                Animator v = vbot.GetComponentInChildren<Animator>();
                graphs.Add(Sample(v, clip));
                Transform handler = FindDeep(v.GetBoneTransform(HumanBodyBones.RightHand), "Handler");
                for (int i = handler.childCount - 1; i >= 0; i--) Object.DestroyImmediate(handler.GetChild(i).gameObject);
                GameObject gun = Object.Instantiate(stockGun.gameObject);
                Vector3 scale = stockGun.lossyScale;
                gun.transform.SetParent(handler, false);
                gun.transform.localPosition = Vector3.zero;
                gun.transform.localRotation = Quaternion.identity;
                Vector3 parent = handler.lossyScale;
                gun.transform.localScale = new Vector3(scale.x / parent.x, scale.y / parent.y, scale.z / parent.z);
                Shoot(camera, output, "02_vbot_stock_pistol", v, gun.transform);
                x += 3f;
            }
            // 3. Each pistol class, the stock pistol where EnemyGun.PlaceGun puts it.
            int n = 3;
            foreach (string kind in Kinds)
            {
                GameObject figure = Spawn($"{InvectorEnemyFactory.PrefabFolder}/{kind}.prefab", new Vector3(x, 0f, 0f), out Transform gun, out int upperBody, out string weapon);
                x += 3f;
                if (figure == null || gun == null) { Debug.LogError($"[HoldBaseline] {kind}: no prefab or no gun"); continue; }
                Animator u = figure.GetComponentInChildren<Animator>();
                AnimationClip own = AssetDatabase.LoadAllAssetsAtPath(PosesFbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == ClipOf(upperBody));
                graphs.Add(Sample(u, own != null ? own : clip));
                HoldOffsets.Entry entry = holds.Find(HoldOffsets.ClassOf(u), upperBody, weapon);
                if (entry == null) { Debug.LogError($"[HoldBaseline] {kind}: no hold entry for {HoldOffsets.ClassOf(u)}"); continue; }
                Transform hand = u.GetBoneTransform(HumanBodyBones.RightHand), fore = u.GetBoneTransform(HumanBodyBones.RightLowerArm);
                hand.localRotation *= entry.HandTurn; // as EnemyGun.ClipHoldPose
                if (entry.gripFingers != null && entry.gripFingers.Length == HoldOffsets.GripFingers.Length)
                    for (int i = 0; i < entry.gripFingers.Length; i++)
                    {
                        Transform bone = u.GetBoneTransform(HoldOffsets.GripFingers[i]);
                        if (bone != null) bone.localRotation = entry.gripFingers[i];
                    }
                float length = Vector3.Distance(hand.position, fore.position);
                Quaternion turn = hand.rotation * entry.GripRotation;
                gun.SetPositionAndRotation(hand.position + hand.rotation * entry.gripOffset * length + turn * entry.tuneGripOffset, turn);
                Transform middle = u.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                if (entry.gripFingers != null && middle != null)
                {
                    float before = Vector3.Angle(hand.position - fore.position, middle.position - hand.position);
                    float after = EnemyGun.StraightenWrist(u.GetBoneTransform(HumanBodyBones.RightUpperArm), fore, hand, middle);
                    turn = hand.rotation * entry.GripRotation;
                    gun.SetPositionAndRotation(hand.position + hand.rotation * entry.gripOffset * length + turn * entry.tuneGripOffset, turn);
                    Debug.Log($"[HoldBaseline] {kind}: the wrist bend {before:0} -> {after:0} deg (StraightenWrist)");
                }
                Shoot(camera, output, $"{n:00}_{kind}", u, gun);
                // The left hand on the gun (our own support grip), as EnemyGun.LeftOnGrip puts it: the hand bone alone (the arm
                // is not solved here), for the close-ups of the left grip.
                Transform leftGrip = FindDeep(gun, "leftHandIK");
                if (leftGrip != null && entry.leftFingers != null && entry.leftFingers.Length == HoldOffsets.GripFingersLeft.Length)
                {
                    Transform leftHand = u.GetBoneTransform(HumanBodyBones.LeftHand);
                    leftHand.SetPositionAndRotation(leftGrip.position + gun.rotation * (entry.leftOffset + entry.tuneLeftOffset), entry.LeftHand(leftGrip.rotation));
                    for (int i = 0; i < entry.leftFingers.Length; i++)
                    {
                        Transform bone = u.GetBoneTransform(HoldOffsets.GripFingersLeft[i]);
                        if (bone != null) bone.localRotation = entry.leftFingers[i];
                    }
                    Shoot(camera, output, $"{n:00}_{kind}_left", u, gun, true);
                }
                n++;
            }
            foreach (PlayableGraph g in graphs) if (g.IsValid()) g.Destroy();
            Object.DestroyImmediate(stockSource);
            Debug.Log($"[HoldBaseline] wrote {output}");
        }

        /// <summary>
        /// The stock pistol's vertices in the frame of the gun's root (the grip point; x right, y up, z the aim; metres), as
        /// the guard's prefab holds it, one "x y z" line each. Batch: ... HoldBaseline.DumpPistol -gbOut file.
        /// </summary>
        public static void DumpPistol() => DumpGun(GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbOut", "pistol_vertices.txt"), "guard_pistol");

        /// <summary>Every soldier gun's vertices (DumpGun): -gbOut folder, one &lt;kind&gt;_vertices.txt each.</summary>
        public static void DumpGuns()
        {
            string folder = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbOut", ".");
            Directory.CreateDirectory(folder);
            foreach (string kind in new[] { "soldier_rifle", "soldier_shotgun", "soldier_grenades", "soldier_gas", "soldier_pistol" })
                DumpGun(Path.Combine(folder, kind + "_vertices.txt"), kind);
        }

        private static void DumpGun(string output, string kind)
        {
            GameObject source = Spawn($"{InvectorEnemyFactory.PrefabFolder}/{kind}.prefab", Vector3.zero, out Transform gun);
            Transform muzzle = FindDeep(gun, "muzzle");
            Quaternion frame = Quaternion.LookRotation(muzzle.forward, gun.up);
            Quaternion toGun = Quaternion.Inverse(frame);
            var sb = new System.Text.StringBuilder();
            Transform support = FindDeep(gun, "leftHandIK");
            sb.AppendLine($"# muzzle {(toGun * (muzzle.position - gun.position)).ToString("F4")} support {(support != null ? (toGun * (support.position - gun.position)).ToString("F4") : "none")} gun.forward {(toGun * gun.forward).ToString("F3")} gun.up {(toGun * gun.up).ToString("F3")}");
            var faces = new System.Text.StringBuilder();
            int first = 0;
            foreach (MeshFilter mf in gun.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Vector3[] vertices = mf.sharedMesh.vertices;
                foreach (Vector3 v in vertices)
                {
                    Vector3 d = toGun * (mf.transform.TransformPoint(v) - gun.position);
                    sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0000} {1:0.0000} {2:0.0000}", d.x, d.y, d.z));
                }
                int[] t = mf.sharedMesh.triangles;
                for (int i = 0; i + 2 < t.Length; i += 3) faces.AppendLine($"{first + t[i]} {first + t[i + 1]} {first + t[i + 2]}");
                first += vertices.Length;
            }
            File.WriteAllText(output, sb.ToString());
            File.WriteAllText(Path.ChangeExtension(output, ".faces"), faces.ToString());
            Object.DestroyImmediate(source);
            Debug.Log($"[HoldBaseline] pistol vertices: {output}");
        }

        /// <summary>Three close-ups of the right hand on the gun, and the hand mesh against the grip in the log.</summary>
        private static void Shoot(Camera camera, string folder, string name, Animator animator, Transform gun, bool left = false)
        {
            Transform muzzle = FindDeep(gun, "muzzle");
            Vector3 f = muzzle != null ? muzzle.forward : gun.forward;
            Vector3 r = Vector3.Cross(Vector3.up, f).normalized, u = Vector3.Cross(f, r);
            Vector3 g = gun.position;
            Transform hand = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var drawn = new List<(Mesh mesh, Material[] materials)>();
            float top = float.MinValue, bottom = float.MaxValue, back = float.MaxValue, front = float.MinValue;
            int count = 0;
            foreach (SkinnedMeshRenderer skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || skin.sharedMesh == null) continue;
                Mesh mesh = Skin(skin);
                drawn.Add((mesh, skin.sharedMaterials));
                skin.enabled = false;
                int index = System.Array.IndexOf(skin.bones, hand);
                if (index < 0) continue;
                Vector3[] v = mesh.vertices;
                BoneWeight[] w = skin.sharedMesh.boneWeights;
                for (int i = 0; i < v.Length && i < w.Length; i++)
                {
                    float weight = w[i].boneIndex0 == index ? w[i].weight0 : w[i].boneIndex1 == index ? w[i].weight1 : w[i].boneIndex2 == index ? w[i].weight2 : w[i].boneIndex3 == index ? w[i].weight3 : 0f;
                    if (weight < 0.5f) continue;
                    Vector3 d = v[i] - g;
                    float y = Vector3.Dot(d, u), z = Vector3.Dot(d, f);
                    top = Mathf.Max(top, y); bottom = Mathf.Min(bottom, y);
                    back = Mathf.Min(back, z); front = Mathf.Max(front, z);
                    count++;
                }
            }
            // The gun's mesh in its frame: the grip's bottom is the lowest point behind the trigger guard.
            float gunBottom = float.MaxValue, gunTop = float.MinValue, gunBack = float.MaxValue;
            foreach (MeshFilter mf in gun.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                foreach (Vector3 p in mf.sharedMesh.vertices)
                {
                    Vector3 d = mf.transform.TransformPoint(p) - g;
                    gunBottom = Mathf.Min(gunBottom, Vector3.Dot(d, u));
                    gunTop = Mathf.Max(gunTop, Vector3.Dot(d, u));
                    gunBack = Mathf.Min(gunBack, Vector3.Dot(d, f));
                }
            }
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[HoldBaseline] {0}: hand mesh ({1} vertices) up {2:+0.000;-0.000} .. {3:+0.000;-0.000} m, along {4:+0.000;-0.000} .. {5:+0.000;-0.000} m; gun up {6:+0.000;-0.000} .. {7:+0.000;-0.000} m, back {8:+0.000;-0.000} m (from the gun's root, the aim forward); wrist {9} from the root; hand bone to the gun {10:0.0} deg",
                name, count, bottom, top, back, front, gunBottom, gunTop, gunBack,
                (Quaternion.Inverse(Quaternion.LookRotation(f, u)) * (hand.position - g)).ToString("F3"),
                Quaternion.Angle(hand.rotation, gun.rotation)));

            Debug.Log($"[HoldBaseline] {name}: {Frames(animator, f, u, r)}");
            var target = new RenderTexture(Size, Size, 24);
            var read = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            // A gauntlet (the power armour, about 43 cm tall against a glove's 15) gets the same framing from further away.
            float k = top - bottom > 0.3f ? (top - bottom) / 0.15f : 1f;
            Vector3 look = Vector3.Lerp(hand.position, g, 0.6f) + f * 0.03f * k; // the hand round the grip
            (string view, Vector3 eye)[] views =
            {
                ("outside", look + (r * 0.65f + u * 0.12f + f * 0.10f) * k), // his right: the back of the hand
                ("inside", look + (-r * 0.65f + u * 0.12f + f * 0.16f) * k),  // his left: the thumb and the trigger finger
                ("arm", look + (r * 0.75f + u * 0.25f - f * 0.35f) * k),     // the forearm and the wrist
            };
            if (left)
            {
                Transform middle = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
                look = middle != null ? Vector3.Lerp(hand.position, middle.position, 0.8f) : hand.position;
                views = new[]
                {
                    ("outside", look + (-r * 0.6f + u * 0.05f + f * 0.10f) * k), // his left: the back of the hand
                    ("inside", look + (r * 0.6f - u * 0.10f + f * 0.10f) * k),   // his right, under the barrel: the fingertips
                    ("front", look + (f * 0.6f - u * 0.15f - r * 0.10f) * k),    // from the front, low
                };
            }
            camera.targetTexture = target;
            foreach ((string view, Vector3 eye) in views)
            {
                camera.transform.position = eye;
                camera.transform.LookAt(look, Vector3.up);
                foreach ((Mesh mesh, Material[] materials) in drawn)
                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                        Graphics.DrawMesh(mesh, Matrix4x4.identity, materials[Mathf.Min(sub, materials.Length - 1)], 0, camera, sub);
                camera.Render();
                RenderTexture.active = target;
                read.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                read.Apply();
                File.WriteAllBytes(Path.Combine(folder, $"{name}_{view}.png"), read.EncodeToPNG());
            }
            camera.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(target);
            foreach ((Mesh mesh, Material[] _) in drawn) Object.DestroyImmediate(mesh);
            foreach (SkinnedMeshRenderer skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.enabled = true;
        }

        /// <summary>
        /// The hand from its finger bones, in the gun's frame (x right, y up, z the aim): the hand line (wrist to the middle
        /// knuckle), the palm side, the wrist bend (forearm line to hand line), and the curl of each finger (hand line to
        /// the proximal, the proximal to the middle bone).
        /// </summary>
        private static string Frames(Animator a, Vector3 f, Vector3 u, Vector3 r)
        {
            Transform fore = a.GetBoneTransform(HumanBodyBones.RightLowerArm), hand = a.GetBoneTransform(HumanBodyBones.RightHand);
            Transform middle = a.GetBoneTransform(HumanBodyBones.RightMiddleProximal), index = a.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            Transform little = a.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            if (middle == null || index == null || little == null) return "no finger bones";
            Quaternion toGun = Quaternion.Inverse(Quaternion.LookRotation(f, u));
            Vector3 along = (middle.position - hand.position).normalized;
            Vector3 palm = Vector3.Cross(along, index.position - little.position).normalized;
            Vector3 foreLine = (hand.position - fore.position).normalized;
            var sb = new System.Text.StringBuilder();
            sb.Append($"hand line {(toGun * along).ToString("F2")}, palm {(toGun * palm).ToString("F2")}, forearm {(toGun * foreLine).ToString("F2")}, wrist bend {Vector3.Angle(foreLine, along):0} deg; curl");
            foreach (var (p, m, label) in new[] {
                (HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, "index"),
                (HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, "middle"),
                (HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, "little") })
            {
                Transform pb = a.GetBoneTransform(p), mb = a.GetBoneTransform(m), db = mb != null && mb.childCount > 0 ? mb.GetChild(0) : null;
                if (pb == null || mb == null) continue;
                float k1 = Vector3.SignedAngle(along, mb.position - pb.position, Vector3.Cross(along, palm));
                float k2 = db != null ? Vector3.SignedAngle(mb.position - pb.position, db.position - mb.position, Vector3.Cross(along, palm)) : float.NaN;
                sb.Append($" {label} {k1:0}/{k2:0}");
            }
            return sb.ToString();
        }

        /// <summary>The prefab with no scripts, colliders or bodies, the animator free. gun: EnemyGun's gun, read before the scripts go.</summary>
        private static GameObject Spawn(string path, Vector3 position, out Transform gun) => Spawn(path, position, out gun, out _, out _);

        private static GameObject Spawn(string path, Vector3 position, out Transform gun, out int upperBody, out string weapon)
        {
            gun = null; upperBody = 1; weapon = null;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.transform.SetPositionAndRotation(position, Quaternion.identity);
            EnemyGun enemyGun = go.GetComponentInChildren<EnemyGun>(true);
            if (enemyGun != null)
            {
                var so = new SerializedObject(enemyGun);
                gun = so.FindProperty("gun").objectReferenceValue as Transform;
                upperBody = so.FindProperty("upperBodyId").intValue;
            }
            DummyShooter shooter = go.GetComponentInChildren<DummyShooter>(true);
            if (shooter != null) weapon = shooter.WeaponKind.ToString();
            for (int pass = 0; pass < 6; pass++)
                foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) Object.DestroyImmediate(mb);
            foreach (Joint j in go.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(j);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (Rigidbody r in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(r);
            foreach (ParticleSystem p in go.GetComponentsInChildren<ParticleSystem>(true)) Object.DestroyImmediate(p.gameObject);
            Animator animator = go.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = null;
            }
            return go;
        }

        private static PlayableGraph Sample(Animator animator, AnimationClip clip)
        {
            PlayableGraph graph = PlayableGraph.Create("hold baseline");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "pose", animator);
            var play = AnimationClipPlayable.Create(graph, clip);
            play.SetApplyFootIK(false);
            play.SetTime(ClipTime);
            output.SetSourcePlayable(play);
            graph.Evaluate(0f);
            return graph;
        }

        /// <summary>The skinned mesh in world space, skinned on the CPU (edit mode does not skin again after a bone change: PoseProbe).</summary>
        private static Mesh Skin(SkinnedMeshRenderer skin)
        {
            Mesh source = skin.sharedMesh;
            Transform[] bones = skin.bones;
            Matrix4x4[] bind = source.bindposes;
            var matrices = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) matrices[i] = bones[i] != null ? bones[i].localToWorldMatrix * bind[i] : skin.transform.localToWorldMatrix;
            Vector3[] vertices = source.vertices, normals = source.normals;
            BoneWeight[] weights = source.boneWeights;
            var outV = new Vector3[vertices.Length];
            var outN = new Vector3[vertices.Length];
            bool rigid = weights.Length != vertices.Length;
            for (int v = 0; v < vertices.Length; v++)
            {
                Matrix4x4 m;
                if (rigid) m = skin.transform.localToWorldMatrix;
                else
                {
                    BoneWeight w = weights[v];
                    m = Add(Add(Scale(matrices[w.boneIndex0], w.weight0), Scale(matrices[w.boneIndex1], w.weight1)),
                            Add(Scale(matrices[w.boneIndex2], w.weight2), Scale(matrices[w.boneIndex3], w.weight3)));
                }
                outV[v] = m.MultiplyPoint3x4(vertices[v]);
                if (normals.Length == vertices.Length) outN[v] = m.MultiplyVector(normals[v]).normalized;
            }
            var mesh = new Mesh { indexFormat = source.indexFormat, vertices = outV, normals = outN, uv = source.uv, subMeshCount = source.subMeshCount };
            for (int sub = 0; sub < source.subMeshCount; sub++) mesh.SetTriangles(source.GetTriangles(sub), sub);
            return mesh;
        }

        private static Matrix4x4 Scale(Matrix4x4 m, float k)
        {
            for (int i = 0; i < 16; i++) m[i] *= k;
            return m;
        }

        private static Matrix4x4 Add(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++) a[i] += b[i];
            return a;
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
