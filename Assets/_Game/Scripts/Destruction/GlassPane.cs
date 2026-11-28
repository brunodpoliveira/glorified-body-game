using System;
using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.Combat;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.Destruction
{
    /// <summary>
    /// A pane of glass (rounds 487 to 492). Bruno, round 491: "there should be a helper class for windows: destructible and
    /// invincible windows"; round 492: "the glass is built on those", so every pane in a level comes from the one editor call
    /// (GlorifiedBody.Editor.Destruction.GlassPanes.Make or .Fit) and has this logic from the start.
    ///
    /// Round 489: a crack shows only where a hit lands. A hit is a bullet or a laser (Breakables.HitCollider), a blast or an
    /// explosion near it (Breakables.Splash), a power aimed at it (HitEventBus), or a physics thing that strikes it (a thrown
    /// prop, debris, a ragdoll: OnCollisionEnter). Each hit puts the T73 A decal (the spider web, round 490) at its point on the
    /// face, turned at random, and plays glass_crack. More hits add more cracks, up to the cap.
    ///
    /// Destructible (the inner glass, CANON round 484): it has health and breaks when the health runs out, or at its count of
    /// direct blasts (the H4 booth door: the first blast cracks it, the second breaks it). The break is the glass break of the
    /// room pieces (DestructionFx.Break with Breakable.Kind.Glass). Invincible (the outer windows, the laminate of a spacecraft
    /// port, CANON round 484): it cracks and never breaks. Numbers PROPOSED.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GlassPane : MonoBehaviour
    {
        public enum Kind { Destructible, Invincible }

        /// <summary>The crack decal material, under Resources (the editor call also sets it on each pane).</summary>
        public const string CrackMaterialResource = "Decals/M_GlassCrack";
        public const int DefaultMaxCracks = 8;
        public const float DefaultCrackSize = 0.6f;    // m across, the whole decal square
        public const float MinCrackSize = 0.14f;       // m: near an edge the crack shrinks to fit the face, never under this
        public const float CrackSpacing = 0.12f;       // m: a hit this near a crack adds no new one
        public const float SameHitReach = 0.4f;        // m: two reports of one hit in one frame (a blast's splash and its hit)
        public const float FaceOffset = 0.004f;        // m off the face, so the decal does not fight the glass
        public const float PhysicsImpulseToCrack = 4f; // N s: a light knock does not crack it
        public const float PhysicsDamagePerImpulse = 0.5f;
        public const float SoundGap = 0.08f;           // s between two crack sounds of one pane
        public const float BehindReach = 0.35f;        // m: a hit on a wall this near a pane's glass is a hit on the glass

        [SerializeField] private Kind kind = Kind.Destructible;
        [SerializeField, Min(1f)] private float maxHealth = 60f;
        [Tooltip("Destructible: the direct blasts that break it (0: the health alone).")]
        [SerializeField, Min(0)] private int blastsToBreak;
        [SerializeField, Min(1)] private int maxCracks = DefaultMaxCracks;
        [SerializeField, Min(0.05f)] private float crackSize = DefaultCrackSize;
        [SerializeField] private Material crackMaterial;
        [Tooltip("The renderer that shows this glass when it is not on this object (a pod window: a part of the pod's mesh).")]
        [SerializeField] private Renderer look;

        private static readonly List<GlassPane> all = new List<GlassPane>();
        public static IReadOnlyList<GlassPane> All => all;

        public Kind PaneKind => kind;
        public bool IsInvincible => kind == Kind.Invincible;
        public float MaxHealth => maxHealth;
        public int BlastsToBreak => blastsToBreak;
        public int MaxCracks => maxCracks;
        public float Health { get; private set; }
        public int Blasts { get; private set; }
        public int Hits { get; private set; }
        public int CrackSounds { get; private set; }
        public bool IsBroken { get; private set; }
        public int Cracks => cracks.Count;
        public IReadOnlyList<Transform> CrackDecals => cracks;
        public Vector3 LastHitPoint { get; private set; }
        /// <summary>The renderer that shows the glass: its own, or the one the editor call set (a pod's window).</summary>
        public Renderer Look => look != null ? look : (TryGetComponent(out Renderer own) ? own : null);

        /// <summary>A hit put a crack (or met the cap): the pane and the point on its face.</summary>
        public event Action<GlassPane, Vector3> Cracked;
        /// <summary>A destructible pane broke.</summary>
        public event Action<GlassPane> Broken;

        private readonly List<Transform> cracks = new List<Transform>();
        private Transform holder;
        private Renderer glass;
        private int hitFrame = -1;
        private Vector3 hitFramePoint;
        private float hitFrameDamage;
        private float nextSound;
        private static Mesh quad;

        /// <summary>The editor call and the tests set the pane up.</summary>
        public void Configure(Kind paneKind, float health, int blasts, int cap, float size, Material crack)
        {
            kind = paneKind;
            maxHealth = Mathf.Max(1f, health);
            blastsToBreak = Mathf.Max(0, blasts);
            maxCracks = Mathf.Max(1, cap);
            crackSize = Mathf.Max(0.05f, size);
            crackMaterial = crack;
            Health = maxHealth;
        }

        /// <summary>The glass shows on another renderer (the editor call; a pod window is a part of the pod's mesh).</summary>
        public void SetLook(Renderer renderer) => look = renderer;

        private void Awake()
        {
            Health = maxHealth;
            glass = Look;
            hasBox = false;
        }

        private void OnEnable()
        {
            all.Add(this);
            HitEventBus.OnHit += OnHit;
        }

        private void OnDisable()
        {
            all.Remove(this);
            HitEventBus.OnHit -= OnHit;
        }

        // The room cull turns the room's renderers off by a list made before any crack: the cracks follow the glass.
        private void LateUpdate()
        {
            if (holder == null || glass == null) return;
            bool show = glass.enabled && !IsBroken;
            if (holder.gameObject.activeSelf != show) holder.gameObject.SetActive(show);
        }

        // ── the ways a hit arrives ─────────────────────────────────────

        /// <summary>A bullet, a laser or a thrown body on one collider (Breakables.HitCollider). True: the collider is a pane's.</summary>
        public static bool HitCollider(Collider collider, float damage, DamageType type, Vector3 point, Vector3 direction)
        {
            if (collider == null) return false;
            // A pane with a solid wall behind its face (the Dining Hall window: the collider is Wall_S_1): the pane at the point takes it.
            GlassPane pane = collider.GetComponentInParent<GlassPane>() ?? PaneAt(point, BehindReach);
            if (pane == null || pane.IsBroken) return false;
            pane.Hit(point, direction, damage, type, direct: false);
            return true;
        }

        /// <summary>A blast, an explosion or a landing near the panes (Breakables.Splash): each pane in the radius takes it at its nearest point.</summary>
        public static int Splash(Vector3 centre, float radius, float damage, DamageType type)
        {
            if (radius <= 0f || all.Count == 0) return 0;
            int n = 0;
            var panes = new List<GlassPane>(all);
            foreach (GlassPane p in panes)
            {
                if (p == null || p.IsBroken) continue;
                Vector3 near = p.Nearest(centre);
                float distance = Vector3.Distance(near, centre);
                if (distance > radius) continue;
                Vector3 direction = near - centre;
                if (p.Hit(near, direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.zero, damage * Mathf.Lerp(1f, 0.4f, distance / radius), type, direct: false)) n++;
            }
            return n;
        }

        // A power aimed at the pane (it is a lock target: the booth door, an outer window). The point: where her line meets the face.
        private void OnHit(HitInfo hit)
        {
            if (hit == null || IsBroken || hit.Victim == null) return;
            if (hit.Victim != gameObject) return;
            Vector3 point = hit.HitPoint, direction = Vector3.zero;
            if (hit.Attacker != null)
            {
                Vector3 eye = hit.Attacker.transform.position + Vector3.up * 1.2f;
                direction = (hit.HitPoint - eye).normalized;
                if (TryGetComponent(out Collider c) && c.enabled && c.Raycast(new Ray(eye, direction), out RaycastHit onFace, 200f)) point = onFace.point;
            }
            Hit(point, direction, hit.DamageAmount, hit.DamageType, direct: true);
        }

        // A thrown prop, a piece of debris, a ragdoll (a body that is not kinematic). Her own walk does not count.
        private void OnCollisionEnter(Collision collision)
        {
            if (IsBroken || collision.rigidbody == null || collision.contactCount == 0) return;
            Transform root = collision.collider.transform.root;
            if (root != null && root.CompareTag("Player")) return;
            float impulse = collision.impulse.magnitude;
            if (impulse < PhysicsImpulseToCrack) return;
            ContactPoint contact = collision.GetContact(0);
            Vector3 direction = contact.point - collision.rigidbody.worldCenterOfMass;
            Hit(contact.point, direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.zero, impulse * PhysicsDamagePerImpulse, DamageType.PropImpact, direct: false);
        }

        // ── the hit ────────────────────────────────────────────────────

        /// <summary>
        /// One hit at a point: a crack there (under the cap, not on top of another), the crack sound, and for a destructible pane the
        /// damage and the break. Direct: a power aimed at the pane (its blasts count). Two reports of one hit in one frame (a blast
        /// splashes, then hits) make one crack and take the larger damage. True when the hit counted.
        /// </summary>
        public bool Hit(Vector3 point, Vector3 direction, float damage, DamageType type, bool direct)
        {
            if (IsBroken || !isActiveAndEnabled) return false;
            float scale = Scale(type);
            if (scale <= 0f) return false;
            damage = Mathf.Max(0f, damage * scale);
            bool sameHit = hitFrame == Time.frameCount && Vector3.Distance(point, hitFramePoint) <= SameHitReach;
            float taken = damage;
            if (sameHit) { taken = Mathf.Max(0f, damage - hitFrameDamage); hitFrameDamage = Mathf.Max(hitFrameDamage, damage); }
            else { hitFrame = Time.frameCount; hitFramePoint = point; hitFrameDamage = damage; }

            Vector3 onFace = point;
            if (!sameHit)
            {
                Hits++;
                onFace = AddCrack(point, direction);
                LastHitPoint = onFace;
                if (Time.time >= nextSound)
                {
                    nextSound = Time.time + SoundGap;
                    CrackSounds++;
                    Sfx.Play(Sfx.GlassCrack, onFace, 0.9f);
                }
                RunTelemetry.Event("glass_pane_hit", $"{name}:{kind}:{type}:{damage:0}:{Cracks}/{maxCracks}");
                Cracked?.Invoke(this, onFace);
            }
            if (kind == Kind.Invincible) return true;

            Health = Mathf.Max(0f, Health - taken);
            if (direct && type == DamageType.PsychicBlast) Blasts++;
            if (Health <= 0f || (blastsToBreak > 0 && Blasts >= blastsToBreak)) Break(onFace, direction, quiet: false);
            return true;
        }

        /// <summary>The short and the gas do not touch glass; an explosion hits it twice as hard (as the room pieces).</summary>
        private static float Scale(DamageType type)
        {
            switch (type)
            {
                case DamageType.ShortShock:
                case DamageType.EnemyGas:
                    return 0f;
                case DamageType.Explosion:
                case DamageType.Grenade:
                case DamageType.EnemyRocket:
                    return 2f;
                default:
                    return 1f;
            }
        }

        /// <summary>A destructible pane goes: the glass break, no glass, no collider, no carve, no lock target. Quiet: a load, no effects.</summary>
        public void Break(Vector3 point, Vector3 direction, bool quiet)
        {
            if (IsBroken || kind == Kind.Invincible) return;
            IsBroken = true;
            Health = 0f;
            Bounds box = WorldBox();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
            if (TryGetComponent(out UnityEngine.AI.NavMeshObstacle carve)) carve.enabled = false;
            if (TryGetComponent(out LockOnTargetable target)) target.SetSelectable(false);
            if (!quiet) DestructionFx.Break(Breakable.Kind.Glass, box.center, box.size.magnitude);
            RunTelemetry.Event("glass_pane_broken", $"{name}:{Hits} hits:{Blasts} blasts");
            Broken?.Invoke(this);
        }

        // ── the face and the decal ─────────────────────────────────────

        /// <summary>The local box of the glass: its mesh, else its box collider.</summary>
        private Bounds LocalBox()
        {
            if (hasBox) return box;
            if (TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null) box = mf.sharedMesh.bounds;
            else if (TryGetComponent(out BoxCollider bc)) box = new Bounds(bc.center, bc.size);
            else box = new Bounds(Vector3.zero, Vector3.one * 0.1f);
            hasBox = Application.isPlaying; // the stills in the editor measure each time
            return box;
        }

        private Bounds box;
        private bool hasBox;

        private Bounds WorldBox()
        {
            if (glass != null) return glass.bounds;
            if (TryGetComponent(out Collider c)) return c.bounds;
            return new Bounds(transform.position, Vector3.one * 0.5f);
        }

        /// <summary>The intact pane whose glass is within reach of a point, or null.</summary>
        public static GlassPane PaneAt(Vector3 point, float reach)
        {
            GlassPane best = null;
            float bestDistance = reach;
            for (int i = 0; i < all.Count; i++)
            {
                GlassPane p = all[i];
                if (p == null || p.IsBroken) continue;
                float d = Vector3.Distance(p.Nearest(point), point);
                if (d <= bestDistance) { bestDistance = d; best = p; }
            }
            return best;
        }

        /// <summary>The nearest point of the glass to a point (the splash).</summary>
        public Vector3 Nearest(Vector3 point)
        {
            Bounds box = LocalBox();
            Vector3 local = transform.InverseTransformPoint(point);
            return transform.TransformPoint(box.ClosestPoint(local));
        }

        /// <summary>The thin axis of the pane (its normal), by the size in metres.</summary>
        private int ThinAxis(Bounds box, Vector3 scale)
        {
            int thin = 0;
            float least = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                float metres = box.size[i] * scale[i];
                if (metres < least) { least = metres; thin = i; }
            }
            return thin;
        }

        /// <summary>Adds one decal at the point (moved onto the face the hit came from), unless the cap is met or a crack is that near. Returns the point on the face.</summary>
        private Vector3 AddCrack(Vector3 point, Vector3 direction)
        {
            Bounds box = LocalBox();
            Vector3 scale = transform.lossyScale;
            scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            int n = ThinAxis(box, scale);
            Vector3 axis = Vector3.zero;
            axis[n] = 1f;
            Vector3 normal = transform.TransformDirection(axis).normalized;
            Vector3 local = transform.InverseTransformPoint(point);
            // The side: against the travel of the hit; with no travel, the side of the camera (she sees it through the glass anyway).
            float side;
            if (direction.sqrMagnitude > 0.0001f) side = Vector3.Dot(direction, normal) > 0f ? -1f : 1f;
            else
            {
                Camera view = Camera.main;
                side = view != null && Vector3.Dot(view.transform.position - transform.position, normal) < 0f ? -1f : 1f;
            }
            float room = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                if (i == n) continue;
                local[i] = Mathf.Clamp(local[i], box.min[i], box.max[i]);
                room = Mathf.Min(room, Mathf.Min(local[i] - box.min[i], box.max[i] - local[i]) * scale[i]);
            }
            local[n] = box.center[n] + side * box.extents[n];
            Vector3 onFace = transform.TransformPoint(local);
            if (cracks.Count >= maxCracks) return onFace;
            foreach (Transform t in cracks)
                if (t != null && Vector3.Distance(t.position - normal * side * FaceOffset, onFace) < CrackSpacing) return onFace;

            Material material = crackMaterial != null ? crackMaterial : Resources.Load<Material>(CrackMaterialResource);
            if (material == null) return onFace;
            if (holder == null)
            {
                var h = new GameObject("[Cracks]");
                h.transform.SetParent(transform, false);
                // World scale 1 under a scaled box, so a turned decal stays square.
                h.transform.localScale = new Vector3(scale.x > 1e-5f ? 1f / scale.x : 1f, scale.y > 1e-5f ? 1f / scale.y : 1f, scale.z > 1e-5f ? 1f / scale.z : 1f);
                holder = h.transform;
            }
            // Round 501 ("it needs to be clearer"): the crack grows with the pane, 0.35 to 0.8 m across (a window 0.6 to 0.8 m).
            float faceArea = 1f;
            for (int i = 0; i < 3; i++) if (i != n) faceArea *= box.size[i] * scale[i];
            float size = Mathf.Clamp(0.5f * Mathf.Sqrt(faceArea), 0.35f, 0.8f) * (crackSize / DefaultCrackSize) * UnityEngine.Random.Range(0.9f, 1.1f);
            size = Mathf.Min(size, Mathf.Max(MinCrackSize, room * 2f + 0.08f)); // the alpha fades before the square's edge
            var decal = new GameObject("Crack_" + cracks.Count);
            decal.transform.SetParent(holder, false);
            decal.transform.SetPositionAndRotation(onFace + normal * side * FaceOffset,
                Quaternion.LookRotation(-normal * side, Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f)));
            decal.transform.localScale = Vector3.one * size;
            decal.AddComponent<MeshFilter>().sharedMesh = Quad();
            MeshRenderer r = decal.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (glass != null) r.renderingLayerMask = glass.renderingLayerMask;
            cracks.Add(decal.transform);
            return onFace;
        }

        /// <summary>A unit square in the xy plane, facing -z, uv 0 to 1 (the decal's texture is centred on its impact point).</summary>
        private static Mesh Quad()
        {
            if (quad != null) return quad;
            quad = new Mesh { name = "GlassCrackQuad" };
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            quad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            quad.tangents = new[] { new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1) };
            quad.RecalculateBounds();
            return quad;
        }

        // ── a glass prop (a Breakable of Kind.Glass: a cabinet, a monitor) ──

        public const int PropMaxCracks = 4;
        public const float PropCrackSize = 0.28f;

        /// <summary>
        /// A hit on a glass prop that keeps its own break (Breakables.HitCollider): the T73 A decal on its surface at the hit, up to
        /// PropMaxCracks, under its intact part (so the break takes the cracks with it). The chandelier's drops take none. True: a crack.
        /// </summary>
        public static bool CrackProp(Breakable piece, Collider collider, Vector3 point, Vector3 direction)
        {
            if (piece == null || collider == null || piece.IsBroken || piece.name.Contains("Chandelier")) return false;
            if (direction.sqrMagnitude < 0.0001f) return false;
            direction = direction.normalized;
            if (!collider.Raycast(new Ray(point - direction * 0.4f, direction), out RaycastHit hit, 0.8f)) return false;
            Transform host = piece.IntactRoot != null ? piece.IntactRoot.transform : piece.transform;
            Transform holder = host.Find("[Cracks]");
            if (holder == null)
            {
                holder = new GameObject("[Cracks]").transform;
                holder.SetParent(host, false);
                Vector3 s = host.lossyScale;
                holder.localScale = new Vector3(Mathf.Abs(s.x) > 1e-5f ? 1f / s.x : 1f, Mathf.Abs(s.y) > 1e-5f ? 1f / s.y : 1f, Mathf.Abs(s.z) > 1e-5f ? 1f / s.z : 1f);
            }
            if (holder.childCount >= PropMaxCracks) return false;
            Material material = Resources.Load<Material>(CrackMaterialResource);
            if (material == null) return false;
            var decal = new GameObject("Crack_" + holder.childCount);
            decal.transform.SetParent(holder, false);
            decal.transform.SetPositionAndRotation(hit.point + hit.normal * FaceOffset,
                Quaternion.LookRotation(-hit.normal, Mathf.Abs(hit.normal.y) > 0.9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f)));
            decal.transform.localScale = Vector3.one * PropCrackSize * UnityEngine.Random.Range(0.85f, 1.15f);
            decal.AddComponent<MeshFilter>().sharedMesh = Quad();
            MeshRenderer r = decal.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Sfx.Play(Sfx.GlassCrack, hit.point, 0.7f);
            RunTelemetry.Event("glass_prop_crack", $"{piece.Id}:{holder.childCount}");
            return true;
        }

        /// <summary>Puts a crack in the editor (the stills): the same decal as a hit, with no sound and no damage.</summary>
        public Vector3 CrackAt(Vector3 point, Vector3 direction) => AddCrack(point, direction);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => all.Clear();
    }
}
