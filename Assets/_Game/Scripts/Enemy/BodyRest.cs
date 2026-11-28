using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Core;
using GlorifiedBody.Rooms;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The dead at rest (round 483, Bruno: the bodies "need to stay since it's a gameplay mechanic, they must survive a load ... the
    /// bodies may be set to lower lod, set to static etc whatever to save up resources"). A dead body that lies frozen (EnemyRagdoll's
    /// Corpse: its bones kinematic, its colliders off) for a second goes to rest:
    /// 1. Its AI and movement scripts go off (the Invector FSM and controller, the brain, the shooter, the footsteps, the tremble, the
    ///    choke hold, the escort, the bark). They had nothing to do on a corpse, but each ran its Update every frame.
    /// 2. Each skinned mesh becomes a static mesh of the same pose (SkinnedMeshRenderer.BakeMesh, a MeshRenderer under it with its
    ///    materials, its property block and its shadows). The skinned mesh stops drawing and skinning (forceRenderingOff, no off-screen
    ///    update). RoomTracker adopts the static mesh, so it hides with its room.
    /// What the game needs of a body stays on: Health, the feed (FeedableBody, its grey reaches the static mesh), CorpseCare, the ragdoll
    /// (the drag), the lock-on, the stumps, the wound decals, the voice. The save reads the bones, which do not move.
    /// A body that leaves the Corpse state (a carer drags it) wakes in the same frame (LateUpdate, before the draw): the static meshes go,
    /// the skinned meshes draw again. When it lies frozen again it rests again. Its scripts stay off: a corpse needs none of them.
    /// </summary>
    public sealed class BodyRest : MonoBehaviour
    {
        private const float RestAfter = 1f;     // s in the Corpse state before the rest
        private const float LookEvery = 0.5f;   // s between the looks for new corpses

        /// <summary>Script types that a corpse needs none of (the names: the Invector ones are in their own assembly).</summary>
        private static readonly HashSet<string> Idle = new HashSet<string>
        {
            "vFSMBehaviourController", "vControlAI", "vControlAIShooter", "vControlAIMelee", "vAIMotor",
            "SoldierBrain", "CivilianBrain", "PatientBrain", "DummyShooter", "Footsteps", "Tremble", "ChokeHold", "CivilianEscort",
        };

        private sealed class Resting
        {
            public EnemyRagdoll ragdoll;
            public readonly List<(SkinnedMeshRenderer skin, bool offscreen, GameObject baked)> parts = new List<(SkinnedMeshRenderer, bool, GameObject)>();
            public bool baked;
        }

        private static BodyRest runner;
        private readonly Dictionary<HitReactions, float> corpseSince = new Dictionary<HitReactions, float>();
        private readonly Dictionary<HitReactions, Resting> resting = new Dictionary<HitReactions, Resting>();
        private readonly List<HitReactions> gone = new List<HitReactions>();
        private readonly List<Behaviour> behaviours = new List<Behaviour>();
        private readonly List<SkinnedMeshRenderer> skins = new List<SkinnedMeshRenderer>();
        private static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private float nextLook;

        /// <summary>Bodies at rest with static meshes now, and the static meshes (the tests).</summary>
        public static int Bodies { get; private set; }
        public static int Meshes { get; private set; }
        /// <summary>Scripts turned off on the dead so far (the tests).</summary>
        public static int ScriptsOff { get; private set; }
        /// <summary>Wakes so far (a drag of a body at rest).</summary>
        public static int Wakes { get; private set; }

        public static bool Enabled = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            Bodies = Meshes = ScriptsOff = Wakes = 0;
            if (System.Environment.GetEnvironmentVariable("GB_BODY_REST") == "0") Enabled = false;
            if (runner != null) return;
            runner = new GameObject("[BodyRest]").AddComponent<BodyRest>();
            DontDestroyOnLoad(runner.gameObject);
        }

        private void LateUpdate()
        {
            // The wake first: a body that moves again this frame must not draw its old pose.
            gone.Clear();
            foreach (KeyValuePair<HitReactions, Resting> p in resting)
            {
                if (p.Key == null || p.Value.ragdoll == null) { gone.Add(p.Key); continue; }
                if (p.Value.baked && p.Value.ragdoll.Current != EnemyRagdoll.State.Corpse) Wake(p.Value);
            }
            foreach (HitReactions f in gone) { if (resting.TryGetValue(f, out Resting r)) Unbake(r); resting.Remove(f); corpseSince.Remove(f); }

            if (!Enabled || Time.time < nextLook) return;
            nextLook = Time.time + LookEvery;
            foreach (HitReactions f in HitReactions.All)
            {
                if (f == null || !f.gameObject.activeInHierarchy || !f.TryGetComponent(out Health h) || !h.IsDead) continue;
                if (!f.TryGetComponent(out EnemyRagdoll rd) || rd.Current != EnemyRagdoll.State.Corpse) { corpseSince.Remove(f); continue; }
                if (resting.TryGetValue(f, out Resting r) && r.baked) continue;
                if (!corpseSince.TryGetValue(f, out float since)) { corpseSince[f] = Time.time; continue; }
                if (Time.time - since < RestAfter) continue;
                if (r == null) resting[f] = r = new Resting { ragdoll = rd };
                Rest(f, r);
            }
        }

        private void Rest(HitReactions f, Resting r)
        {
            // 1. The scripts (once: they stay off).
            if (r.parts.Count == 0)
            {
                behaviours.Clear();
                f.GetComponentsInChildren(true, behaviours);
                foreach (Behaviour b in behaviours)
                    if (b != null && b.enabled && Idle.Contains(b.GetType().Name)) { b.enabled = false; ScriptsOff++; }
            }
            // 2. The static meshes.
            r.parts.Clear();
            skins.Clear();
            f.GetComponentsInChildren(false, skins);
            foreach (SkinnedMeshRenderer skin in skins)
            {
                if (skin == null || skin.sharedMesh == null || skin.forceRenderingOff) continue;
                var mesh = new Mesh { name = "rest_" + skin.sharedMesh.name };
                // The figures' skins have a world scale of 180 (BakeProbe). BakeMesh(mesh, false) gives the body at its world size in the
                // skin's turn (a soldier 1.84 m tall), BakeMesh(mesh, true) divides it by that scale. So: false, and the static mesh at the
                // skin's place and turn with a world scale of 1.
                skin.BakeMesh(mesh, false);
                var go = new GameObject(skin.name + "_Rest");
                go.layer = skin.gameObject.layer;
                go.transform.SetParent(skin.transform, false);
                Vector3 ls = skin.transform.lossyScale;
                go.transform.localScale = new Vector3(Inverse(ls.x), Inverse(ls.y), Inverse(ls.z));
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = skin.sharedMaterials;
                mr.shadowCastingMode = skin.shadowCastingMode;
                mr.receiveShadows = skin.receiveShadows;
                mr.lightProbeUsage = skin.lightProbeUsage;
                mr.reflectionProbeUsage = skin.reflectionProbeUsage;
                mr.probeAnchor = skin.probeAnchor;
                mr.renderingLayerMask = skin.renderingLayerMask;
                mr.enabled = skin.enabled; // the room cull's state of the moment
                if (skin.HasPropertyBlock()) { skin.GetPropertyBlock(block); mr.SetPropertyBlock(block); }
                r.parts.Add((skin, skin.updateWhenOffscreen, go));
                skin.updateWhenOffscreen = false;
                skin.forceRenderingOff = true;
                RoomTracker.Instance?.Adopt(mr);
                Meshes++;
            }
            r.baked = true;
            Bodies++;
        }

        private static float Inverse(float v) => Mathf.Abs(v) > 1e-6f ? 1f / v : 1f;

        private static void Wake(Resting r)
        {
            Unbake(r);
            Wakes++;
        }

        private static void Unbake(Resting r)
        {
            if (!r.baked) return;
            foreach ((SkinnedMeshRenderer skin, bool offscreen, GameObject baked) in r.parts)
            {
                if (skin != null)
                {
                    // A grey of the feed that came while it rested goes back to the skin.
                    if (baked != null && baked.TryGetComponent(out MeshRenderer mr) && mr.HasPropertyBlock()) { mr.GetPropertyBlock(block); skin.SetPropertyBlock(block); }
                    skin.forceRenderingOff = false;
                    skin.updateWhenOffscreen = offscreen;
                }
                if (baked != null)
                {
                    if (baked.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null) Destroy(mf.sharedMesh);
                    Destroy(baked);
                }
                Meshes--;
            }
            r.parts.Clear();
            r.baked = false;
            Bodies--;
        }

        /// <summary>
        /// The check of the tests, against the bones (not a second bake): for each static mesh, how far its world bounds' centre lies from
        /// the body's hips, and its largest size. A body in place: under 1.5 m and under 4 m.
        /// </summary>
        public static (float far, float size) CheckPlace(out int checkedMeshes)
        {
            checkedMeshes = 0;
            float far = 0f, size = 0f;
            if (runner == null) return (0f, 0f);
            foreach (KeyValuePair<HitReactions, Resting> p in runner.resting)
            {
                if (p.Key == null || !p.Value.baked) continue;
                Animator animator = p.Key.GetComponentInChildren<Animator>();
                Transform hips = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
                if (hips == null) continue;
                foreach ((SkinnedMeshRenderer skin, bool offscreen, GameObject baked) in p.Value.parts)
                {
                    // The mesh's own bounds in the world (a renderer that the room cull turned off gives empty bounds).
                    if (baked == null || !baked.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) continue;
                    Bounds local = mf.sharedMesh.bounds;
                    Vector3 scale = baked.transform.lossyScale;
                    far = Mathf.Max(far, Vector3.Distance(baked.transform.TransformPoint(local.center), hips.position));
                    size = Mathf.Max(size, Vector3.Scale(local.size, scale).magnitude);
                    checkedMeshes++;
                }
            }
            return (far, size);
        }
    }
}
