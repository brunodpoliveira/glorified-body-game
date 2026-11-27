using System.Linq;
using UnityEngine;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.Characters
{
    /// <summary>
    /// The overcoat of the men in black as a cloth (CANON round 455: "the coat will be a separate model, and it'll be a physics
    /// object as well"). One coat model, three textures (round 442): the import gives each agent his own coat material. At the start
    /// this adds Unity Cloth to the coat's skinned mesh (the node whose name ends with "_coat"). The skin weights stay the rest skin:
    /// each vertex may leave its skinned place by its max distance only.
    /// - Pinned (0): the collar and the shoulders (from ShoulderDrop under the shoulders up), and the sleeves (within SleeveRadius of
    ///   the arm bones): they move with the body.
    /// - The chest and the back: a little slack, TorsoSlack at the waist.
    /// - Under the hips: the skirt swings, from TorsoSlack at the hips to HemSlack at the hem (HemPerMetre a metre down).
    /// - A backstop on each free vertex (collisionSphereDistance): the cloth goes out from the skinned coat, never into the body.
    /// - Capsule colliders on the spine, the upper arms and the thighs (the production chat, 2026-11-26: the coat stands 14 mm off
    ///   the armour, and the cloth must not push it back in). Each radius is small: the nearest coat vertex at rest, less
    ///   ColliderGap, between ColliderMin and ColliderMax. They are triggers on Ignore Raycast, children of the bones: the cloth
    ///   reads their shape, the game's rays and bodies do not meet them.
    /// Round 476 (Bruno: "i don't need a full cloth simulation, i just need the capes to move in a verosimilar way"): by default the
    /// coat is no Cloth. Two spring bones under the hips (the front and the back panel) take the skirt below the hips, more of it the
    /// lower it hangs (SwayShare at SwayDepth under the hips), with the two strongest of its own leg and hip weights, so the stride still
    /// moves it. Each frame the panels swing from the motion of the hips: they trail the walk, swing on a stop or a start, flare out
    /// in a turn, and spring back (SwayStiffness, SwayDamping, SwayMax). The GPU skinning moves the vertices: no cloth solver.
    /// GB_COAT_CLOTH=1 keeps the Unity Cloth of round 455 (the comparison).
    /// Numbers PROPOSED.
    /// </summary>
    public sealed class CoatCloth : MonoBehaviour
    {
        public const string CoatSuffix = "_coat";
        public static bool UseCloth = System.Environment.GetEnvironmentVariable("GB_COAT_CLOTH") == "1";
        public const float SwayDepth = 0.45f;     // m under the hips: the skirt takes its full share of the sway here
        public const float SwayShare = 0.85f;     // the share of the panel bones at the hem
        public const float SwayStiffness = 55f, SwayDamping = 8f; // the spring of a panel (1/s^2, 1/s)
        public const float SwayMax = 24f;         // degrees out; 8 degrees into the legs
        public const float ShoulderDrop = 0.10f;   // m under the upper arms: pinned above
        public const float SleeveRadius = 0.16f;   // m round the arm bones: the sleeves are pinned
        public const float TorsoSlack = 0.04f;     // m at the waist
        public const float HemPerMetre = 0.6f;     // m of slack a metre under the hips
        public const float HemSlack = 0.32f;       // m at most
        public const float Backstop = 0.02f;       // m: the collision sphere distance of a free vertex
        public const float ColliderGap = 0.01f;    // m under the nearest coat vertex at rest
        public const float ColliderMin = 0.03f, ColliderMax = 0.14f; // m, the radius of a body capsule

        public Cloth Cloth { get; private set; }
        public SkinnedMeshRenderer Coat { get; private set; }
        public int Pinned { get; private set; }
        public int Free { get; private set; }
        public int Vertices { get; private set; }
        public string Error { get; private set; } = "";
        /// <summary>The body capsules of the cloth (spine, upper arms, thighs).</summary>
        public CapsuleCollider[] Capsules { get; private set; } = new CapsuleCollider[0];
        /// <summary>How far the top of the coat sat from his neck bone and its middle from his hips at the start, metres (small: the particle space is right).</summary>
        public float SpaceMiss { get; private set; }
        /// <summary>Metres in one unit of the cloth particles (the scale of the coat node, or 1).</summary>
        public float Units { get; private set; } = 1f;

        private Transform hipsBone;
        private Vector3[] rest; // each particle at the start, in the frame of the hips
        private Vector3 restPinnedMid; // the middle of the pinned particles at the start, in the frame of the hips

        private System.Collections.IEnumerator Start()
        {
            foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name.EndsWith(CoatSuffix)) { Coat = r; break; }
            if (Coat == null || Coat.sharedMesh == null) { Error = "no coat mesh"; Debug.LogWarning($"[CoatCloth] {name}: no mesh named *{CoatSuffix}"); yield break; }
            Animator animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) { Error = "no Humanoid rig"; yield break; }
            Rehome();
            if (!UseCloth) { Sway(animator); yield break; }
            Cloth = Coat.TryGetComponent(out Cloth had) ? had : Coat.gameObject.AddComponent<Cloth>(); // no ?? on a component: a missing one is a fake null
            Cloth.useGravity = true;
            Cloth.stretchingStiffness = 0.9f;
            Cloth.bendingStiffness = 0.5f;
            Cloth.damping = 0.25f;
            Cloth.friction = 0.5f;
            Cloth.worldVelocityScale = 0.6f;
            Cloth.worldAccelerationScale = 0.9f;
            Cloth.sleepThreshold = 0.05f;
            Cloth.clothSolverFrequency = 120f;
            // The cloth welds the vertices that share a place (1,615 particles for 1,672 mesh vertices): its particles are read
            // from the cloth itself, once it has them.
            for (int i = 0; i < 10 && (Cloth.vertices.Length == 0 || Cloth.vertices.Length != Cloth.coefficients.Length); i++) yield return null;
            Pin(animator);
        }

        /// <summary>
        /// The coat on a node of scale 1 (2026-11-26): the FBX puts the coat mesh on a node of scale 100 under the root's 1.85, and Unity
        /// Cloth on a node of scale 185 runs wild (the first test: particles 287 m off). A copy of the mesh in metres goes on a new node
        /// under the root with a world scale of 1, with the same bones (the bind poses moved by the same change). The FBX coat hides.
        /// </summary>
        private void Rehome()
        {
            SkinnedMeshRenderer old = Coat;
            var holder = new GameObject(old.name + "_cloth") { layer = old.gameObject.layer };
            holder.transform.SetParent(transform, false);
            Vector3 rootScale = transform.lossyScale;
            holder.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, rootScale.x), 1f / Mathf.Max(0.0001f, rootScale.y), 1f / Mathf.Max(0.0001f, rootScale.z));
            Matrix4x4 m = holder.transform.worldToLocalMatrix * old.transform.localToWorldMatrix; // old mesh space to the new one
            Matrix4x4 back = m.inverse;
            Mesh mesh = Instantiate(old.sharedMesh);
            mesh.name = old.sharedMesh.name + "_metres";
            Vector3[] v = mesh.vertices, n = mesh.normals;
            Vector4[] t = mesh.tangents;
            for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
            for (int i = 0; i < n.Length; i++) n[i] = m.MultiplyVector(n[i]).normalized;
            for (int i = 0; i < t.Length; i++) { Vector3 d = m.MultiplyVector(t[i]).normalized; t[i] = new Vector4(d.x, d.y, d.z, t[i].w); }
            mesh.vertices = v;
            if (n.Length == v.Length) mesh.normals = n;
            if (t.Length == v.Length) mesh.tangents = t;
            Matrix4x4[] bind = mesh.bindposes;
            for (int i = 0; i < bind.Length; i++) bind[i] = bind[i] * back;
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            SkinnedMeshRenderer coat = holder.AddComponent<SkinnedMeshRenderer>();
            coat.sharedMesh = mesh;
            coat.bones = old.bones;
            coat.rootBone = old.rootBone;
            coat.sharedMaterials = old.sharedMaterials;
            coat.shadowCastingMode = old.shadowCastingMode;
            coat.updateWhenOffscreen = UseCloth; // the sway stays inside the coat's own bounds
            old.enabled = false;
            Coat = coat;
        }

        private const int Spaces = 5;
        /// <summary>The space of the particle readings found last (0 to 4, see World).</summary>
        public int Space => mode;
        private int mode; // the space of Cloth.vertices now: 0 the coat node, 1 its place and turn, 2 the world, 3 the root bone, 4 its place and turn

        /// <summary>A cloth particle in the world, in the space found last (Detect).</summary>
        public Vector3 World(Vector3 particle) => World(particle, mode);

        private Vector3 World(Vector3 p, int space)
        {
            Transform rb = Coat.rootBone != null ? Coat.rootBone : Coat.transform;
            switch (space)
            {
                case 0: return Coat.transform.TransformPoint(p);
                case 1: return Coat.transform.position + Coat.transform.rotation * p;
                case 2: return p;
                case 3: return rb.TransformPoint(p);
                default: return rb.position + rb.rotation * p;
            }
        }

        /// <summary>
        /// Which space the particles are in now: the one that puts the top of the coat at his neck and its middle over his hips (the
        /// readings before the first step of the cloth and after it need not share one). Returns the miss of the best, metres.
        /// </summary>
        private float Detect(Vector3[] v)
        {
            float best = float.MaxValue;
            for (int space = 0; space < Spaces; space++)
            {
                float top = float.MinValue;
                Vector3 mid = Vector3.zero;
                foreach (Vector3 p in v) { Vector3 w = World(p, space); top = Mathf.Max(top, w.y); mid += w; }
                mid /= Mathf.Max(1, v.Length);
                Vector3 flat = mid - hipsBone.position;
                flat.y = 0f;
                float miss = Mathf.Abs(top - neckBone.position.y) + flat.magnitude;
                if (miss < best) { best = miss; mode = space; }
            }
            return best;
        }

        private Transform neckBone;

        /// <summary>The max distance of every vertex, from where it sits on the body now (the coat as skinned, in the world).</summary>
        private void Pin(Animator animator)
        {
            ClothSkinningCoefficient[] c = Cloth.coefficients;
            Vector3[] v = Cloth.vertices;
            Vertices = c.Length;
            if (c.Length != v.Length || c.Length == 0)
            {
                Error = $"{c.Length} coefficients for {v.Length} cloth particles";
                Debug.LogError($"[CoatCloth] {name}: {Error}: the coat stays a skinned mesh.");
                Destroy(Cloth);
                Cloth = null;
                return;
            }
            Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
            Transform lu = B(HumanBodyBones.LeftUpperArm), ru = B(HumanBodyBones.RightUpperArm);
            Transform ll = B(HumanBodyBones.LeftLowerArm), rl = B(HumanBodyBones.RightLowerArm);
            Transform lh = B(HumanBodyBones.LeftHand), rh = B(HumanBodyBones.RightHand), hips = B(HumanBodyBones.Hips);
            float shoulderY = (lu.position.y + ru.position.y) * 0.5f - ShoulderDrop;
            float hipsY = hips.position.y;
            neckBone = B(HumanBodyBones.Neck) != null ? B(HumanBodyBones.Neck) : B(HumanBodyBones.Head);
            hipsBone = hips;
            SpaceMiss = Detect(v);
            Units = 1f; // the coat node has a world scale of 1 (Rehome): the coefficients are in metres
            Pinned = Free = 0;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 w = World(v[i]);
                float max;
                if (w.y >= shoulderY || NearSegment(w, lu.position, ll.position) || NearSegment(w, ll.position, lh.position)
                    || NearSegment(w, ru.position, rl.position) || NearSegment(w, rl.position, rh.position)) max = 0f;
                else if (w.y >= hipsY) max = TorsoSlack * Mathf.InverseLerp(shoulderY, hipsY, w.y);
                else max = Mathf.Min(HemSlack, TorsoSlack + (hipsY - w.y) * HemPerMetre);
                c[i].maxDistance = max;
                c[i].collisionSphereDistance = max > 0f ? Backstop : float.MaxValue;
                if (max <= 0f) Pinned++; else Free++;
            }
            Cloth.coefficients = c;
            var world = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) world[i] = World(v[i]);
            rest = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) rest[i] = hips.InverseTransformPoint(world[i]);
            Vector3 pinnedMid = Vector3.zero;
            int pinnedCount = 0;
            for (int i = 0; i < v.Length; i++) if (c[i].maxDistance <= 0f) { pinnedMid += world[i]; pinnedCount++; }
            restPinnedMid = hips.InverseTransformPoint(pinnedMid / Mathf.Max(1, pinnedCount));
            var caps = new System.Collections.Generic.List<CapsuleCollider>();
            void Capsule(HumanBodyBones a, HumanBodyBones b, string label)
            {
                Transform ta = B(a), tb = B(b);
                if (ta == null || tb == null) return;
                caps.Add(MakeCapsule(ta, ta.position, tb.position, world, label));
            }
            Capsule(HumanBodyBones.Hips, animator.GetBoneTransform(HumanBodyBones.UpperChest) != null ? HumanBodyBones.UpperChest : HumanBodyBones.Chest, "spine");
            Capsule(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, "upper_arm_l");
            Capsule(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, "upper_arm_r");
            Capsule(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, "thigh_l");
            Capsule(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, "thigh_r");
            Capsules = caps.ToArray();
            Cloth.capsuleColliders = Capsules;
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (Vector3 w in world) { minY = Mathf.Min(minY, w.y); maxY = Mathf.Max(maxY, w.y); }
            Debug.Log($"[CoatCloth] {name}: {v.Length} particles ({Coat.sharedMesh.vertexCount} mesh vertices), {Pinned} pinned, {Free} free, " +
                      $"space {mode} (miss {SpaceMiss:0.000} m), coat y {minY:0.00}..{maxY:0.00}, shoulders {shoulderY:0.00}, hips {hipsY:0.00}; " +
                      $"capsule radii {string.Join(", ", Capsules.Select(k => $"{k.name.Replace("CoatCollider_", "")} {k.radius * k.transform.lossyScale.x:0.000}"))}");
            RunTelemetry.Event("coat_cloth", $"{name}:{v.Length} particles, {Pinned} pinned, {Free} free, {Capsules.Length} capsules, space {mode} (miss {SpaceMiss:0.000} m)");
        }

        /// <summary>A capsule from a to b on the bone, its radius from the nearest coat vertex (world places).</summary>
        private static CapsuleCollider MakeCapsule(Transform bone, Vector3 a, Vector3 b, Vector3[] coat, string label)
        {
            float nearest = float.MaxValue;
            Vector3 ab = b - a;
            foreach (Vector3 p in coat)
            {
                float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                nearest = Mathf.Min(nearest, (a + ab * t - p).magnitude);
            }
            float r = Mathf.Clamp(nearest - ColliderGap, ColliderMin, ColliderMax);
            var go = new GameObject("CoatCollider_" + label);
            go.layer = 2; // Ignore Raycast
            go.transform.SetParent(bone, false);
            go.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, ab.sqrMagnitude > 0.0001f ? ab.normalized : Vector3.up));
            float scale = Mathf.Max(0.0001f, go.transform.lossyScale.x);
            CapsuleCollider c = go.AddComponent<CapsuleCollider>();
            c.isTrigger = true;
            c.direction = 1;
            c.radius = r / scale;
            c.height = (ab.magnitude + 2f * r) / scale;
            return c;
        }

        private static bool NearSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return (a + ab * t - p).sqrMagnitude <= SleeveRadius * SleeveRadius;
        }

        /// <summary>
        /// The particles now, in the world, moved so the middle of the pinned ones sits where the hips carry it (the cloth's readings
        /// may come a step behind the body: Offset says how far). Null with no cloth.
        /// </summary>
        public Vector3[] Particles()
        {
            if (Cloth == null || rest == null) return null;
            Vector3[] now = Cloth.vertices;
            ClothSkinningCoefficient[] c = Cloth.coefficients;
            if (now.Length != rest.Length || c.Length != now.Length) return null;
            Detect(now);
            var w = new Vector3[now.Length];
            Vector3 mid = Vector3.zero;
            int n = 0;
            for (int i = 0; i < now.Length; i++)
            {
                w[i] = World(now[i]);
                if (c[i].maxDistance <= 0f) { mid += w[i]; n++; }
            }
            mid /= Mathf.Max(1, n);
            Offset = hipsBone.TransformPoint(restPinnedMid) - mid;
            for (int i = 0; i < w.Length; i++) w[i] += Offset;
            return w;
        }

        /// <summary>The coat sways on two panel bones (no Cloth).</summary>
        public bool Swaying { get; private set; }
        private Transform[] panels;
        private Vector2[] swing, swingSpeed; // x: about his right axis (the hem back), y: about his forward axis (the hem to his right), degrees
        private Vector3 lastHips, smoothVelocity, lastVelocity;
        private float lastYaw;
        private bool swayStarted;

        private void Sway(Animator animator)
        {
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Mesh mesh = Coat.sharedMesh; // the Rehome copy: ours to change
            Transform[] bones = Coat.bones;
            int hipsIndex = hips != null ? System.Array.IndexOf(bones, hips) : -1;
            if (hipsIndex < 0) { Error = "no hips bone in the coat"; Debug.LogWarning($"[CoatCloth] {name}: {Error}: the coat stays as skinned."); return; }
            hipsBone = hips;
            Matrix4x4[] bind = mesh.bindposes;
            Matrix4x4 hipsBind = bind[hipsIndex];
            Vector3 hipM = hipsBind.inverse.MultiplyPoint3x4(Vector3.zero); // the hips at bind, in the coat's space (his axes, metres)
            panels = new Transform[2];
            var allBones = new Transform[bones.Length + 2];
            var allBind = new Matrix4x4[bind.Length + 2];
            System.Array.Copy(bones, allBones, bones.Length);
            System.Array.Copy(bind, allBind, bind.Length);
            for (int k = 0; k < 2; k++)
            {
                var b = new GameObject(k == 0 ? "CoatSway_front" : "CoatSway_back").transform;
                b.SetParent(hips, false);
                Vector3 local = hipsBind.MultiplyPoint3x4(hipM + Vector3.forward * (k == 0 ? 0.1f : -0.1f));
                b.localPosition = local;
                b.localRotation = Quaternion.identity;
                b.localScale = Vector3.one;
                panels[k] = b;
                allBones[bones.Length + k] = b;
                allBind[bind.Length + k] = Matrix4x4.TRS(local, Quaternion.identity, Vector3.one).inverse * hipsBind; // the panel under the hips at bind
            }
            Vector3[] v = mesh.vertices;
            BoneWeight[] w = mesh.boneWeights;
            int front = bones.Length, back = bones.Length + 1;
            Pinned = Free = 0;
            for (int i = 0; i < v.Length && i < w.Length; i++)
            {
                float depth = hipM.y - v[i].y;
                if (depth <= 0f) { Pinned++; continue; }
                Free++;
                float s = SwayShare * Mathf.SmoothStep(0f, 1f, depth / SwayDepth);
                float backShare = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, -0.08f, v[i].z - hipM.z));
                var own = new[] { (w[i].boneIndex0, w[i].weight0), (w[i].boneIndex1, w[i].weight1), (w[i].boneIndex2, w[i].weight2), (w[i].boneIndex3, w[i].weight3) }
                    .OrderByDescending(x => x.Item2).Take(2).ToArray();
                float keep = Mathf.Max(0.0001f, own[0].Item2 + own[1].Item2);
                var all = new[] { (own[0].Item1, own[0].Item2 / keep * (1f - s)), (own[1].Item1, own[1].Item2 / keep * (1f - s)), (front, s * (1f - backShare)), (back, s * backShare) }
                    .OrderByDescending(x => x.Item2).ToArray();
                w[i] = new BoneWeight
                {
                    boneIndex0 = all[0].Item1, weight0 = all[0].Item2, boneIndex1 = all[1].Item1, weight1 = all[1].Item2,
                    boneIndex2 = all[2].Item1, weight2 = all[2].Item2, boneIndex3 = all[3].Item1, weight3 = all[3].Item2,
                };
            }
            mesh.bindposes = allBind;
            mesh.boneWeights = w;
            Coat.bones = allBones;
            Vertices = v.Length;
            swing = new Vector2[2];
            swingSpeed = new Vector2[2];
            Swaying = true;
            Debug.Log($"[CoatCloth] {name}: the coat sways on two panel bones, {Free} of {v.Length} vertices below the hips");
            RunTelemetry.Event("coat_sway", $"{name}:{Free} of {v.Length} vertices");
        }

        private void LateUpdate()
        {
            if (!Swaying || hipsBone == null) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            Vector3 p = hipsBone.position;
            float yaw = transform.eulerAngles.y;
            if (!swayStarted) { lastHips = p; lastYaw = yaw; swayStarted = true; }
            Vector3 velocity = (p - lastHips) / dt;
            lastHips = p;
            smoothVelocity = Vector3.Lerp(smoothVelocity, velocity, 1f - Mathf.Exp(-dt / 0.08f)); // the step bob of the hips out
            Vector3 accel = (smoothVelocity - lastVelocity) / dt;
            lastVelocity = smoothVelocity;
            float turn = Mathf.DeltaAngle(lastYaw, yaw) / dt;
            lastYaw = yaw;
            Vector3 fwd = transform.forward, right = transform.right;
            float vF = Vector3.Dot(smoothVelocity, fwd), vR = Vector3.Dot(smoothVelocity, right);
            float aF = Vector3.Dot(accel, fwd), aR = Vector3.Dot(accel, right);
            // The hem trails the motion and swings against a change of speed; a turn flares it out (positive x: the hem back).
            var target = new Vector2(vF * 8f + aF * 1.2f, -(vR * 8f + aR * 1.2f) - turn * 0.03f);
            for (int k = 0; k < 2; k++)
            {
                Vector2 t = k == 1 ? target * 1.15f : target;
                swingSpeed[k] += ((t - swing[k]) * SwayStiffness - swingSpeed[k] * SwayDamping) * dt;
                swing[k] += swingSpeed[k] * dt;
                // The front panel stops at the legs going back, the back panel going forward.
                float lo = k == 0 ? -SwayMax : -8f, hi = k == 0 ? 8f : SwayMax;
                if (swing[k].x < lo || swing[k].x > hi) { swing[k].x = Mathf.Clamp(swing[k].x, lo, hi); swingSpeed[k].x = 0f; }
                if (Mathf.Abs(swing[k].y) > SwayMax) { swing[k].y = Mathf.Clamp(swing[k].y, -SwayMax, SwayMax); swingSpeed[k].y = 0f; }
                panels[k].rotation = Quaternion.AngleAxis(swing[k].x, right) * Quaternion.AngleAxis(swing[k].y, fwd) * hipsBone.rotation;
            }
        }

        /// <summary>The shift Particles applied last, metres (the readings behind the body).</summary>
        public Vector3 Offset { get; private set; }

        /// <summary>
        /// The widest move of a free particle off its start place in the frame of the hips, metres, and the widest of a pinned one
        /// (small: the collar follows the chest). -1 with no cloth. A test reads it.
        /// </summary>
        public float WidestSwing(out float pinnedWidest)
        {
            pinnedWidest = -1f;
            if (Swaying)
            {
                pinnedWidest = 0f;
                float most = 0f;
                foreach (Vector2 s in swing) most = Mathf.Max(most, s.magnitude);
                return 2f * Mathf.Sin(most * Mathf.Deg2Rad * 0.5f) * SwayDepth; // the hem's move, metres
            }
            Vector3[] w = Particles();
            if (w == null) return -1f;
            ClothSkinningCoefficient[] c = Cloth.coefficients;
            float widest = 0f;
            pinnedWidest = 0f;
            for (int i = 0; i < w.Length; i++)
            {
                float d = (hipsBone.InverseTransformPoint(w[i]) - rest[i]).magnitude * hipsBone.lossyScale.x;
                if (float.IsNaN(d)) return float.NaN;
                if (c[i].maxDistance <= 0f) pinnedWidest = Mathf.Max(pinnedWidest, d);
                else widest = Mathf.Max(widest, d);
            }
            return widest;
        }

        /// <summary>The cloth particles inside a body capsule by more than depth metres now (the coat in the armour). -1 with no cloth.</summary>
        public int InsideBody(float depth)
        {
            if (Swaying) return 0; // the panels stop at the legs (no particles to test)
            Vector3[] now = Particles();
            if (now == null) return -1;
            int inside = 0;
            foreach (Vector3 w in now)
            {
                foreach (CapsuleCollider cap in Capsules)
                {
                    float s = cap.transform.lossyScale.x;
                    float r = cap.radius * s, half = Mathf.Max(0f, cap.height * s * 0.5f - r);
                    Vector3 a = cap.transform.TransformPoint(cap.center) - cap.transform.up * half, b = cap.transform.TransformPoint(cap.center) + cap.transform.up * half;
                    Vector3 ab = b - a;
                    float t = Mathf.Clamp01(Vector3.Dot(w - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                    if ((a + ab * t - w).magnitude < r - depth) { inside++; break; }
                }
            }
            return inside;
        }
    }
}
