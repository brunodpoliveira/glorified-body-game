#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Automation;
using GlorifiedBody.Editor.Automation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GlorifiedBody.Editor.Characters
{
    /// <summary>
    /// The measures of the heavy armour rig (round 374, Bruno: "do the fixes and test them"). The suit plays its controller
    /// in an edit-mode Animator (no Play mode, no scene), and the numbers come from its bones and its baked mesh:
    /// <list type="bullet">
    /// <item>the lean: how far the upper chest bends forward against the hips, and the head against the upper chest, in the
    /// run (Lucy's own body gives the reference);</item>
    /// <item>the pace: the speed of the planted foot at x1, and the slide of the planted foot in one cycle when the body
    /// moves at Lucy's TankController speeds (walk, run);</item>
    /// <item>the shoulder: the smallest signed distance from the shoulder pad (slabs 3 and 4) to the shoulder cap (the arm
    /// vertices above CapHeight at rest) and to the upper arm below it (negative = inside the pad);</item>
    /// </list>
    /// Used by HeavyArmourImportTests and by Report (tools/unity.sh exec GlorifiedBody.Editor.Characters.HeavyArmourMeasure.Report
    /// -gbTag before|after): the numbers to the log and shots/&lt;tag&gt;/measures.json, and the close shot of the belly.
    /// </summary>
    public static class HeavyArmourMeasure
    {
        /// <summary>The height of the cut between the shoulder cap and the upper arm (tools/heavy_armour_rig.py PLANES["cap"]).</summary>
        public const float CapHeight = 1.86f;

        [Serializable]
        public sealed class Result
        {
            public string controller;
            public float walkSpeed, runSpeed;
            public float walkPace, runPace, walkCycle, runCycle;
            public float walkFootX1, runFootX1, walkSlide, runSlide;
            public float runChestBendMax, runChestBendMean, runHeadBendMax, walkChestBendMax;
            public float runTorsoPitchMax, runTorsoPitchMean, lucyRunTorsoPitchMax; // the upper chest against the world (body pitch + bend)
            public float lucyRunChestBendMax, lucyRunHeadBendMax;
            public float capPadRest, capPadWalk, capPadRun, armPadRest, armPadWalk, armPadRun;
            public float capPadSwing, armPadSwing;
            public float lucyPaceWalkSlide, lucyPaceRunSlide; // the suit at Lucy's own controller (her pace): the fault 2 reference
        }

        /// <summary>Lucy's TankController speeds (m/s), as ApplyPace reads them.</summary>
        public static (float walk, float run, float back) LucySpeeds()
        {
            var probe = new GameObject("[Pace]");
            var tank = probe.AddComponent<GlorifiedBody.Player.TankController>();
            var so = new SerializedObject(tank);
            var speeds = (so.FindProperty("walkSpeed").floatValue, so.FindProperty("runSpeed").floatValue, so.FindProperty("backSpeed").floatValue);
            Object.DestroyImmediate(probe);
            return speeds;
        }

        /// <summary>The locomotion blend tree of a character controller (CreateCharacterAssets.BuildController): idle 0, walk 0.5, run 1.</summary>
        public static BlendTree Locomotion(AnimatorController controller)
        {
            AnimatorState state = controller.layers[0].stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Locomotion");
            return state != null ? state.motion as BlendTree : null;
        }

        public static (float pace, float length) Child(BlendTree tree, float threshold)
        {
            ChildMotion c = tree.children.First(m => Mathf.Approximately(m.threshold, threshold));
            return (c.timeScale, c.motion != null ? c.motion.averageDuration : 1f);
        }

        private const float Dt = 1f / 60f;

        private static void Settle(Animator animator, float speed)
        {
            animator.Rebind();
            animator.Update(0f);
            animator.SetFloat("Speed", speed);
            for (float t = 0f; t < 1.2f; t += Dt) animator.Update(Dt);
        }

        /// <summary>The bend (degrees, + forward) of bone b against bone a since the rest pose, in the body's front-back plane.</summary>
        private static float Bend(Quaternion aRest, Quaternion a, Quaternion bRest, Quaternion b, Transform root)
        {
            Quaternion rel = Quaternion.Inverse(a * Quaternion.Inverse(aRest)) * (b * Quaternion.Inverse(bRest));
            Vector3 u = rel * Vector3.up;
            return Mathf.Atan2(Vector3.Dot(u, root.forward), Vector3.Dot(u, Vector3.up)) * Mathf.Rad2Deg;
        }

        /// <summary>The world rotations of the human bones in the bind pose: read on a fresh instance, before any Animator update.</summary>
        private static Dictionary<HumanBodyBones, Quaternion> BindRotations(Animator animator)
        {
            var rest = new Dictionary<HumanBodyBones, Quaternion>();
            foreach (HumanBodyBones b in new[] { HumanBodyBones.Hips, HumanBodyBones.UpperChest, HumanBodyBones.Head })
                rest[b] = animator.GetBoneTransform(b).rotation;
            return rest;
        }

        /// <summary>The forward pitch (degrees) of bone b against the world since the bind pose: the body's pitch plus the bend.</summary>
        private static (float max, float mean) Pitch(GameObject figure, Animator animator, Dictionary<HumanBodyBones, Quaternion> bind, float speed, HumanBodyBones b, float seconds)
        {
            Transform tb = animator.GetBoneTransform(b);
            Quaternion bRest = bind[b];
            Settle(animator, speed);
            float max = float.MinValue, sum = 0f;
            int n = 0;
            for (float t = 0f; t < seconds; t += Dt)
            {
                animator.Update(Dt);
                float pitch = Bend(Quaternion.identity, Quaternion.identity, bRest, tb.rotation, figure.transform);
                max = Mathf.Max(max, pitch);
                sum += pitch;
                n++;
            }
            return (max, sum / Mathf.Max(1, n));
        }

        private static (float max, float mean) RunBend(GameObject figure, Animator animator, Dictionary<HumanBodyBones, Quaternion> bind, float speed, HumanBodyBones a, HumanBodyBones b, float seconds)
        {
            Transform ta = animator.GetBoneTransform(a), tb = animator.GetBoneTransform(b);
            Quaternion aRest = bind[a], bRest = bind[b];
            Settle(animator, speed);
            float max = float.MinValue, sum = 0f;
            int n = 0;
            for (float t = 0f; t < seconds; t += Dt)
            {
                animator.Update(Dt);
                float bend = Bend(aRest, ta.rotation, bRest, tb.rotation, figure.transform);
                max = Mathf.Max(max, bend);
                sum += bend;
                n++;
            }
            return (max, sum / Mathf.Max(1, n));
        }

        /// <summary>
        /// The planted foot over cycles: its speed backward at the current pace (m/s, divided by the pace gives x1) and its
        /// slide in one cycle when the body moves forward at moveSpeed (m). The planted foot is the lower one, within 3 cm
        /// of the lowest foot height of the sample.
        /// </summary>
        public static (float footSpeed, float slide) Feet(GameObject figure, Animator animator, float speed, float moveSpeed, float cycle)
        {
            Transform l = animator.GetBoneTransform(HumanBodyBones.LeftFoot), r = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Settle(animator, speed);
            var samples = new List<(Vector3 l, Vector3 r)>();
            float seconds = Mathf.Max(2f * cycle, 1f);
            for (float t = 0f; t < seconds; t += Dt)
            {
                animator.Update(Dt);
                samples.Add((figure.transform.InverseTransformPoint(l.position), figure.transform.InverseTransformPoint(r.position)));
            }
            float floor = samples.Min(s => Mathf.Min(s.l.y, s.r.y));
            // The slide: in each stance (one foot planted, without a break), how far that foot travels on the floor while
            // the body moves at moveSpeed: |the sum of (moveSpeed + its speed in the body frame) dt|. Summed over the stances.
            float speedSum = 0f, slide = 0f, stance = 0f;
            int planted = 0, foot = -1;
            for (int i = 1; i < samples.Count; i++)
            {
                bool left = samples[i].l.y <= samples[i].r.y;
                Vector3 now = left ? samples[i].l : samples[i].r, before = left ? samples[i - 1].l : samples[i - 1].r;
                int which = now.y > floor + 0.03f ? -1 : left ? 0 : 1;
                if (which != foot)
                {
                    slide += Mathf.Abs(stance);
                    stance = 0f;
                    foot = which;
                }
                if (which < 0) continue;
                float vz = (now.z - before.z) / Dt; // the body frame: + forward
                speedSum += -vz;
                stance += (moveSpeed + vz) * Dt;
                planted++;
            }
            slide += Mathf.Abs(stance);
            float cycles = seconds / Mathf.Max(0.01f, cycle);
            return (planted > 0 ? speedSum / planted : 0f, slide / cycles);
        }

        /// <summary>The signed distance (m) from point p to a closed mesh of triangles (negative inside), by the closest triangle.</summary>
        private static float Signed(Vector3 p, Vector3[] v, int[] tris, Vector3[] normals)
        {
            float best = float.MaxValue, sign = 1f;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 c = Closest(p, v[tris[i]], v[tris[i + 1]], v[tris[i + 2]]);
                float d = (p - c).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                sign = Vector3.Dot(p - c, normals[i / 3]) < 0f ? -1f : 1f;
            }
            return Mathf.Sqrt(best) * sign;
        }

        private static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            // Ericson, Real-Time Collision Detection, 5.1.5.
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float denom = 1f / (va + vb + vc);
            return a + ab * (vb * denom) + ac * (vc * denom);
        }

        private sealed class Pad
        {
            public Transform transform;
            public Vector3[] v, n;
            public int[] tris;
            public string side;
        }

        /// <summary>The smallest signed distance from each shoulder pad to the cap and to the upper arm, at rest and over a sample.</summary>
        private static (float cap, float arm) PadGaps(GameObject figure, Animator animator, float? speed, float seconds)
        {
            SkinnedMeshRenderer skin = figure.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name == "heavy_armour_base");
            var pads = new List<Pad>();
            foreach ((string name, string side) in new[] { ("slab_03_shoulder_L", "Left"), ("slab_04_shoulder_R", "Right") })
            {
                MeshFilter f = figure.GetComponentsInChildren<MeshFilter>().First(m => m.name == name);
                Mesh m = f.sharedMesh;
                Vector3[] v = m.vertices;
                int[] t = m.triangles;
                var normals = new Vector3[t.Length / 3];
                for (int i = 0; i < t.Length; i += 3) normals[i / 3] = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).normalized;
                pads.Add(new Pad { transform = f.transform, v = v, n = normals, tris = t, side = side });
            }
            // The bind pose: the mesh as stored, at the renderer (the caller passes a fresh instance first, speed null).
            var baked = new Mesh();
            Vector3[] bindVerts = skin.sharedMesh.vertices;
            var rest = new Vector3[bindVerts.Length];
            for (int i = 0; i < bindVerts.Length; i++) rest[i] = skin.transform.TransformPoint(bindVerts[i]);
            BoneWeight[] w = skin.sharedMesh.boneWeights;
            var sets = new Dictionary<string, (int[] cap, int[] arm)>();
            foreach (Pad pad in pads)
            {
                var cap = new List<int>();
                var arm = new List<int>();
                for (int i = 0; i < rest.Length; i++)
                {
                    string bone = skin.bones[w[i].boneIndex0].name;
                    if (bone != $"mixamorig:{pad.side}Arm" && bone != $"mixamorig:{pad.side}Shoulder") continue;
                    (rest[i].y >= CapHeight ? cap : arm).Add(i);
                }
                sets[pad.side] = (cap.ToArray(), arm.ToArray());
            }
            float capMin = float.MaxValue, armMin = float.MaxValue;
            void Gaps(bool bindPose)
            {
                Vector3[] v;
                if (bindPose) v = rest.Select(p => Quaternion.Inverse(skin.transform.rotation) * (p - skin.transform.position)).ToArray();
                else
                {
                    skin.BakeMesh(baked, true);
                    v = baked.vertices;
                }
                foreach (Pad pad in pads)
                {
                    foreach (int i in sets[pad.side].cap)
                        capMin = Mathf.Min(capMin, Signed(pad.transform.InverseTransformPoint(skin.transform.position + skin.transform.rotation * v[i]), pad.v, pad.tris, pad.n));
                    foreach (int i in sets[pad.side].arm)
                        armMin = Mathf.Min(armMin, Signed(pad.transform.InverseTransformPoint(skin.transform.position + skin.transform.rotation * v[i]), pad.v, pad.tris, pad.n));
                }
            }
            if (speed == null)
            {
                Gaps(true);
                return (capMin, armMin);
            }
            if (speed.Value < 0f)
            {
                // The high swing (round 369's test pose in Blender): from the bind pose, both upper arms 70 degrees forward,
                // 45 back, 60 out to the side, one at a time. A body that faces +z: the forward swing turns the arm about -x.
                // The caller passes a fresh instance: the bind pose, no Animator update.
                Transform la = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), ra = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                Transform lh = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                Quaternion l0 = la.rotation, r0 = ra.rotation;
                Vector3 hand0 = lh.position;
                // Every 5 degrees of each swing: a thin pad can be passed through between two far-apart poses.
                var swings = new List<(Vector3, float, bool)>();
                for (float d = 5f; d <= 70f; d += 5f) swings.Add((Vector3.right, -d, false));
                for (float d = 5f; d <= 45f; d += 5f) swings.Add((Vector3.right, d, false));
                for (float d = 5f; d <= 60f; d += 5f) swings.Add((Vector3.forward, d, true));
                foreach ((Vector3 axis, float angle, bool sideways) in swings)
                {
                    Vector3 a = figure.transform.TransformDirection(axis);
                    // The suit's left arm hangs at -x: out to the side is a turn of -angle about +z for it, +angle for the right arm.
                    la.rotation = Quaternion.AngleAxis(sideways ? -angle : angle, a) * l0;
                    ra.rotation = Quaternion.AngleAxis(angle, a) * r0;
                    Gaps(false);
                    if (Mathf.Abs(angle) % 35f < 0.1f || Mathf.Approximately(angle, 45f) || Mathf.Approximately(angle, 60f))
                        Debug.Log($"[HeavyArmourMeasure] swing {angle} about {axis}: the left hand moved {lh.position - hand0} m; cap {capMin * 100f:F1} cm, arm {armMin * 100f:F1} cm so far");
                }
                la.rotation = l0;
                ra.rotation = r0;
                return (capMin, armMin);
            }
            Settle(animator, speed.Value);
            for (float t = 0f; t < seconds; t += 2f * Dt)
            {
                for (int k = 0; k < 2; k++) animator.Update(Dt);
                Gaps(false);
            }
            return (capMin, armMin);
        }

        /// <summary>All the measures of a figure prefab (the heavy armour), with Lucy's run as the reference of the lean.</summary>
        public static Result Measure(GameObject prefab)
        {
            var result = new Result();
            GameObject figure = Object.Instantiate(prefab);
            try
            {
                Animator animator = figure.GetComponentInChildren<Animator>();
                Dictionary<HumanBodyBones, Quaternion> bind = BindRotations(animator);
                (result.capPadRest, result.armPadRest) = PadGaps(figure, animator, null, 0f);
                var controller = animator.runtimeAnimatorController as AnimatorController;
                result.controller = controller != null ? AssetDatabase.GetAssetPath(controller) : "none";
                (result.walkSpeed, result.runSpeed, _) = HeavyArmourAssets.SuitSpeeds(); // round 376: the outfit speeds (x0.7)
                BlendTree tree = Locomotion(controller);
                (float walkPace, float walkLength) = Child(tree, 0.5f);
                (float runPace, float runLength) = Child(tree, 1f);
                result.walkPace = walkPace;
                result.runPace = runPace;
                result.walkCycle = walkLength / walkPace;
                result.runCycle = runLength / runPace;
                (float wf, float ws) = Feet(figure, animator, 0.5f, result.walkSpeed, result.walkCycle);
                (float rf, float rs) = Feet(figure, animator, 1f, result.runSpeed, result.runCycle);
                result.walkFootX1 = wf / walkPace;
                result.runFootX1 = rf / runPace;
                result.walkSlide = ws;
                result.runSlide = rs;
                (result.runChestBendMax, result.runChestBendMean) = RunBend(figure, animator, bind, 1f, HumanBodyBones.Hips, HumanBodyBones.UpperChest, 2f * result.runCycle);
                (result.runHeadBendMax, _) = RunBend(figure, animator, bind, 1f, HumanBodyBones.UpperChest, HumanBodyBones.Head, 2f * result.runCycle);
                (result.walkChestBendMax, _) = RunBend(figure, animator, bind, 0.5f, HumanBodyBones.Hips, HumanBodyBones.UpperChest, 2f * result.walkCycle);
                (result.runTorsoPitchMax, result.runTorsoPitchMean) = Pitch(figure, animator, bind, 1f, HumanBodyBones.UpperChest, 2f * result.runCycle);
                GameObject fresh = Object.Instantiate(prefab);
                try { (result.capPadSwing, result.armPadSwing) = PadGaps(fresh, fresh.GetComponentInChildren<Animator>(), -1f, 0f); }
                finally { Object.DestroyImmediate(fresh); }
                (result.capPadWalk, result.armPadWalk) = PadGaps(figure, animator, 0.5f, 2f * result.walkCycle);
                (result.capPadRun, result.armPadRun) = PadGaps(figure, animator, 1f, 2f * result.runCycle);
            }
            finally
            {
                Object.DestroyImmediate(figure);
            }
            // The reference of fault 2: the same suit at Lucy's own controller (her pace, ApplyPace for 1.70 m).
            var lucyController = AssetDatabase.LoadAssetAtPath<AnimatorController>(HeavyArmourAssets.ControllerPath);
            if (lucyController != null)
            {
                GameObject atHerPace = Object.Instantiate(prefab);
                try
                {
                    Animator a = atHerPace.GetComponentInChildren<Animator>();
                    a.runtimeAnimatorController = lucyController;
                    BlendTree herTree = Locomotion(lucyController);
                    (float wp, float wl) = Child(herTree, 0.5f);
                    (float rp, float rl) = Child(herTree, 1f);
                    result.lucyPaceWalkSlide = Feet(atHerPace, a, 0.5f, result.walkSpeed, wl / wp).slide;
                    result.lucyPaceRunSlide = Feet(atHerPace, a, 1f, result.runSpeed, rl / rp).slide;
                }
                finally
                {
                    Object.DestroyImmediate(atHerPace);
                }
            }
            var lucyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CreateCharacterAssets.PrefabsFolder + "/lucy_bare.prefab");
            if (lucyPrefab != null)
            {
                GameObject lucy = Object.Instantiate(lucyPrefab);
                try
                {
                    Animator a = lucy.GetComponentInChildren<Animator>();
                    Dictionary<HumanBodyBones, Quaternion> lucyBind = BindRotations(a);
                    (result.lucyRunChestBendMax, _) = RunBend(lucy, a, lucyBind, 1f, HumanBodyBones.Hips, HumanBodyBones.UpperChest, 2f);
                    (result.lucyRunHeadBendMax, _) = RunBend(lucy, a, lucyBind, 1f, HumanBodyBones.UpperChest, HumanBodyBones.Head, 2f);
                    (result.lucyRunTorsoPitchMax, _) = Pitch(lucy, a, lucyBind, 1f, HumanBodyBones.UpperChest, 2f);
                }
                finally
                {
                    Object.DestroyImmediate(lucy);
                }
            }
            return result;
        }

        public static string Describe(Result r) =>
            $"controller {r.controller}\n" +
            $"lean (run): upper chest against the hips max {r.runChestBendMax:F1} deg, mean {r.runChestBendMean:F1}; head against the upper chest max {r.runHeadBendMax:F1} deg; " +
            $"walk chest max {r.walkChestBendMax:F1} deg; the upper chest against the world in the run max {r.runTorsoPitchMax:F1} deg, mean {r.runTorsoPitchMean:F1}; " +
            $"Lucy's own run: chest {r.lucyRunChestBendMax:F1}, head {r.lucyRunHeadBendMax:F1}, against the world {r.lucyRunTorsoPitchMax:F1}\n" +
            $"pace: walk x{r.walkPace:F2} (cycle {r.walkCycle:F2} s, planted foot x1 {r.walkFootX1:F2} m/s, body {r.walkSpeed} m/s, slide {r.walkSlide * 100f:F1} cm a cycle); " +
            $"run x{r.runPace:F2} (cycle {r.runCycle:F2} s, planted foot x1 {r.runFootX1:F2} m/s, body {r.runSpeed} m/s, slide {r.runSlide * 100f:F1} cm a cycle); " +
            $"the suit at Lucy's pace: walk slide {r.lucyPaceWalkSlide * 100f:F1} cm, run slide {r.lucyPaceRunSlide * 100f:F1} cm a cycle\n" +
            $"shoulder pad to cap: rest {r.capPadRest * 100f:F1} cm, walk min {r.capPadWalk * 100f:F1}, run min {r.capPadRun * 100f:F1}; " +
            $"pad to upper arm: rest {r.armPadRest * 100f:F1} cm, walk min {r.armPadWalk * 100f:F1}, run min {r.armPadRun * 100f:F1}; " +
            $"a high swing (70 forward, 45 back, 60 out): pad to cap {r.capPadSwing * 100f:F1} cm, pad to upper arm {r.armPadSwing * 100f:F1} (negative = inside the pad)";

        /// <summary>
        /// The measures and the close shots of the current prefab: -gbTag names the folder
        /// (~/MEGA/glorified/renders/tests/T63_heavy_armour/unity_import/shots/&lt;tag&gt;/): measures.json, belly_close.png,
        /// shoulder_close.png.
        /// </summary>
        public static void Report()
        {
            string tag = AutomationArgs.Get("-gbTag", "after");
            string outDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/tests/T63_heavy_armour/unity_import/shots", tag);
            Directory.CreateDirectory(outDir);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeavyArmourAssets.PrefabPath);
            Result r = Measure(prefab);
            File.WriteAllText(Path.Combine(outDir, "measures.json"), JsonUtility.ToJson(r, true));
            Debug.Log($"[HeavyArmourMeasure] {tag}:\n{Describe(r)}");
            CloseShots(prefab, outDir);
        }

        /// <summary>The belly and the left shoulder from close by (768 x 768), the suit at rest, under the stage of the shots.</summary>
        public static void CloseShots(GameObject prefab, string outDir)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ambient = new Color(0.42f, 0.42f, 0.45f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(ambient.linear);
            RenderSettings.ambientProbe = sh;
            RenderSettings.skybox = null;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Hard;
            sun.transform.rotation = Quaternion.Euler(40f, 160f, 0f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.09f, 0.1f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            PrefabUtility.InstantiatePrefab(prefab);
            foreach ((string name, Vector3 eye, Vector3 at) in new[]
                     {
                         ("belly_close", new Vector3(0.15f, 1.35f, 1.55f), new Vector3(0f, 1.25f, 0f)),
                         ("shoulder_close", new Vector3(-1.2f, 2.0f, 1.3f), new Vector3(-0.58f, 1.85f, 0f)),
                     })
            {
                cam.transform.position = eye;
                cam.transform.LookAt(at);
                ShotRenderer.Render(cam, Path.Combine(outDir, name + ".png"), 768, 768, useTargetTexture: true);
            }
            Debug.Log($"[HeavyArmourMeasure] close shots in {outDir}");
        }
    }
}
#endif
