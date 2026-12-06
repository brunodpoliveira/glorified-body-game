using UnityEngine;
using GlorifiedBody.Characters;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Destruction;
using GlorifiedBody.UI;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// A straight bullet. It moves by itself and checks the path with a ray each frame. On Lucy it names the
    /// killer for the death screen, then damages her. On anything else it dies. Lifetime 3 s.
    /// Caught by telekinesis (Return, Bruno 2026-10-20) it turns blue and flies back at its shooter, faster and
    /// twice as hard, as her projectile: an enemy it hits takes the damage and loses its aim.
    /// </summary>
    public sealed class EnemyProjectile : MonoBehaviour
    {
        private float speed;
        private float damage;
        private GameObject attacker;
        private string killerId;
        private float life = 3f;
        private CharacterController playerController;
        private bool returned;
        private bool friendly; // from a dominated figure: it never hits her
        private const float Radius = 0.075f;

        public bool Catchable => !returned;
        public bool Returned => returned;
        public string KillerId => killerId;
        /// <summary>The way and the speed in m/s (the parry reads the time to her).</summary>
        public Vector3 Velocity => transform.forward * speed;

        /// <summary>Telekinesis caught it: back at the shooter (its chest if alive, else the reverse way).</summary>
        public void Return(GameObject catcher)
        {
            if (returned) return;
            returned = true;
            Vector3 direction = -transform.forward;
            if (attacker != null)
            {
                Health shooter = attacker.GetComponentInParent<Health>() ?? attacker.GetComponentInChildren<Health>();
                if (shooter != null && !shooter.IsDead) direction = (attacker.transform.position + Vector3.up * Body.ChestHeight - transform.position).normalized;
            }
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            speed *= 1.5f;
            damage *= 2f;
            life = 3f;
            attacker = catcher;
            var renderer = GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = ShotMaterials.Get(new Color(0.3f, 0.7f, 1f)); // round 523: shared, no new material
            if (trail != null && trail.sharedMaterial == ShotMaterials.Streak()) trail.colorGradient = Heat(new Color(0.3f, 0.7f, 1f), ref returnedHeat);
        }

        // ── The look of the shot (Bruno, 2026-12-06: the tracers "look bad"; the bullets read as fire) ──
        private static Gradient tracerHeat, returnedHeat;
        private static Color tracerHeatOf;

        /// <summary>A streak of heat from the tracer colour: near white at the bullet, the colour, then a dark red tail that fades
        /// out (cached: one gradient for each colour in use).</summary>
        private static Gradient Heat(Color c, ref Gradient cache)
        {
            if (cache != null) return cache;
            cache = new Gradient();
            cache.SetKeys(
                new[] { new GradientColorKey(Color.Lerp(c, Color.white, 0.6f), 0f), new GradientColorKey(new Color(c.r, c.g * 0.65f, c.b * 0.35f), 0.3f), new GradientColorKey(new Color(c.r * 0.85f, c.g * 0.2f, c.b * 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.3f), new GradientAlphaKey(0f, 1f) });
            return cache;
        }

        // ── The pool (round 529) ─────────────────────────────────────
        private const int WarmBullets = 24;
        private static readonly System.Collections.Generic.Stack<EnemyProjectile> free = new System.Collections.Generic.Stack<EnemyProjectile>();
        private static Transform holder;
        private static Mesh sphere;
        private Renderer body;
        private TrailRenderer trail;
        /// <summary>Bullets made in play because the pool had none (the tests).</summary>
        public static int Made { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPool()
        {
            free.Clear();
            holder = null;
            Made = 0;
            tracerHeat = returnedHeat = null;
        }

        private static Transform Holder()
        {
            if (holder != null) return holder;
            free.Clear(); // the bullets of the last level went with it
            var go = new GameObject("[BulletPool]"); // in the active scene: it goes with the level
            go.SetActive(false);
            holder = go.transform;
            return holder;
        }

        private static EnemyProjectile MakeBullet()
        {
            if (sphere == null)
            {
                GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Sphere); // once: the built-in sphere mesh
                sphere = probe.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(probe);
            }
            var obj = new GameObject("EnemyProjectile");
            obj.transform.SetParent(Holder(), false);
            obj.transform.localScale = new Vector3(0.035f, 0.035f, 0.16f); // a hot slug along its flight, not a ball (2026-12-06)
            obj.AddComponent<MeshFilter>().sharedMesh = sphere;
            var renderer = obj.AddComponent<MeshRenderer>(); // no collider: the ray must never see the bullet itself
            // The streak behind the bullet (Bruno, 2026-10-23: "bullets").
            var trail = obj.AddComponent<TrailRenderer>();
            trail.time = 0.12f;
            trail.widthMultiplier = 0.06f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.25f, 0.55f), new Keyframe(1f, 0f)); // thick at the bullet, a thin tail
            trail.minVertexDistance = 0.05f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var projectile = obj.AddComponent<EnemyProjectile>();
            projectile.body = renderer;
            projectile.trail = trail;
            return projectile;
        }

        /// <summary>The loading screen: the bullets of the first shots.</summary>
        public static void Warm()
        {
            Holder();
            while (free.Count < WarmBullets) free.Push(MakeBullet());
        }

        private static EnemyProjectile Take()
        {
            Holder();
            EnemyProjectile bullet = null;
            while (bullet == null && free.Count > 0) bullet = free.Pop();
            if (bullet == null) { bullet = MakeBullet(); Made++; }
            return bullet;
        }

        /// <summary>The bullet ends (it hit, or its life ran out): back to the pool.</summary>
        private void Release()
        {
            if (!gameObject.activeInHierarchy) return; // released already this frame (it hit as its life ran out)
            attacker = null;
            if (holder == null) { Destroy(gameObject); return; } // the level is going
            transform.SetParent(holder, false);
            free.Push(this);
        }

        public static EnemyProjectile Launch(Vector3 origin, Vector3 direction, float speed, float damage, GameObject attacker, string killerId)
        {
            // Round 529: the bullet comes from a pool (each shot built a sphere, its collider, a trail and this script).
            EnemyProjectile projectile = Take();
            GameObject obj = projectile.gameObject;
            obj.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction.normalized, Vector3.up));
            ShotEffects fx = ShotEffects.Load();
            Color tracer = fx != null ? fx.tracerColour : new Color(1f, 0.85f, 0.45f);
            // The core near white and over the bloom threshold, the streak additive and fading (2026-12-06). Round 523: shared materials.
            projectile.body.sharedMaterial = ShotMaterials.Get(Color.Lerp(tracer, Color.white, 0.6f) * 1.5f);
            TrailRenderer trail = projectile.trail;
            Material streak = ShotMaterials.Streak();
            if (streak != null)
            {
                if (tracerHeat == null || tracerHeatOf != tracer) { tracerHeat = null; tracerHeatOf = tracer; }
                trail.sharedMaterial = streak;
                trail.colorGradient = Heat(tracer, ref tracerHeat);
            }
            else
            {
                trail.sharedMaterial = ShotMaterials.Get(tracer);
                trail.startColor = tracer;
                trail.endColor = new Color(tracer.r, tracer.g, tracer.b, 0f);
            }
            obj.transform.SetParent(null, true); // out of the inactive holder: it flies
            trail.Clear();
            projectile.life = 3f;
            projectile.returned = false;
            projectile.speed = speed;
            projectile.damage = damage;
            projectile.attacker = attacker;
            projectile.friendly = attacker != null && attacker.TryGetComponent(out Dominated _);
            projectile.killerId = killerId;
            return projectile;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            life -= dt;
            if (life <= 0f)
            {
                RunTelemetry.Event("projectile_expired", killerId);
                Release();
                return;
            }

            float step = speed * dt;
            Vector3 origin = transform.position;
            Vector3 next = origin + transform.forward * step;

            // Lucy first, by geometry: a ray does not register her CharacterController in every frame rate.
            // A returned bullet is hers: it leaves her and never hits her.
            Vector3 playerPoint = next;
            bool crosses = !returned && !friendly && CrossesPlayer(origin, next, out playerPoint);
            if (Physics.Raycast(origin, transform.forward, out RaycastHit hit, step + 0.1f, ~0, QueryTriggerInteraction.Ignore))
            {
                bool self = attacker != null && (hit.transform == attacker.transform || hit.transform.IsChildOf(attacker.transform));
                bool player = hit.transform.CompareTag("Player") || (hit.transform.root != null && hit.transform.root.CompareTag("Player"));
                bool ownShield = returned && hit.transform.GetComponentInParent<FloorShield>() != null; // her bullet leaves through it
                // The nearer one first: a long step (a fast round, a slow frame) must not jump her floor shield.
                if (!self && !player && !ownShield && (!crosses || hit.distance <= Vector3.Distance(origin, playerPoint)))
                {
                    Impact(hit);
                    return;
                }
            }
            if (crosses)
            {
                ImpactPlayer(playerPoint);
                return;
            }

            transform.position = next;
        }

        /// <summary>True when the bullet segment passes within the player's capsule (plus the bullet radius).</summary>
        private bool CrossesPlayer(Vector3 from, Vector3 to, out Vector3 point)
        {
            point = to;
            if (playerController == null)
            {
                GameObject playerObject = GameObject.FindWithTag("Player");
                playerController = playerObject != null ? playerObject.GetComponent<CharacterController>() : null;
                if (playerController == null) return false;
            }

            Transform t = playerController.transform;
            Vector3 center = t.TransformPoint(playerController.center);
            float half = Mathf.Max(0f, playerController.height * 0.5f - playerController.radius);
            Vector3 a = center + Vector3.up * half;
            Vector3 b = center - Vector3.up * half;
            float distance = SegmentDistance(from, to, a, b, out Vector3 onBullet);
            if (distance > playerController.radius + Radius) return false;
            point = onBullet;
            return true;
        }

        /// <summary>Closest distance between segments p0-p1 and q0-q1, and the closest point on the first.</summary>
        private static float SegmentDistance(Vector3 p0, Vector3 p1, Vector3 q0, Vector3 q1, out Vector3 onP)
        {
            Vector3 d1 = p1 - p0, d2 = q1 - q0, r = p0 - q0;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= 1e-6f && e <= 1e-6f) { onP = p0; return r.magnitude; }
            if (a <= 1e-6f) { s = 0f; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-6f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom != 0f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            onP = p0 + d1 * s;
            Vector3 onQ = q0 + d2 * t;
            return Vector3.Distance(onP, onQ);
        }

        private void ImpactPlayer(Vector3 point)
        {
            Health health = playerController.GetComponentInChildren<Health>() ?? playerController.GetComponentInParent<Health>();
            RunTelemetry.Event("projectile_impact", $"{killerId}>{playerController.name}@{point.x:0.0},{point.y:0.0},{point.z:0.0}");
            // An invulnerable Lucy (a dodge, the second wind) takes no hit: no flinch, and the floater stays (as the melee strike).
            if (health != null && !health.IsDead && !health.IsInvulnerable)
            {
                DeathMenuUI.SetKiller(killerId, attacker);
                health.TakeDamage(GlorifiedBody.Systems.DifficultyManager.EnemyDamage(damage));
                HitEventBus.Raise(new HitInfo
                {
                    Attacker = attacker,
                    Victim = health.gameObject,
                    HitCollider = playerController,
                    HitTransform = playerController.transform,
                    HitPoint = point,
                    HitNormal = -transform.forward,
                    DamageAmount = damage,
                    DamageType = DamageType.EnemyProjectile,
                    WasFatal = health.IsDead
                });
                RunTelemetry.Event("player_hit", $"{killerId}:{damage:0}");
            }

            Release();
        }

        /// <summary>
        /// A hit on the room: the particles and the sound of its surface. An intact breakable plays its own chip or
        /// break, so the impact stays silent there (one sound for one hit). The surface is read before the hit breaks it.
        /// </summary>
        private void HitRoom(RaycastHit hit, DamageType type)
        {
            SurfaceKind surface = Surfaces.Of(hit.collider);
            Breakable piece = hit.collider.GetComponentInParent<Breakable>();
            bool ownSound = piece != null && !piece.IsBroken;
            Breakables.HitCollider(hit.collider, damage, type, hit.point, transform.forward);
            ShotEffects.Impact(hit.point, hit.normal, surface, withSound: !ownSound);
            // T64 (Bruno, 2026-11-25): dust, chips, sparks, splinters, a pock that stays, the plaster that tears off.
            GlorifiedBody.Spectacle.SpectacleFx.RoomHit(hit.point, hit.normal, hit.collider, surface, ownSound);
        }

        private void Impact(RaycastHit hit)
        {
            Transform root = hit.transform.root;
            RunTelemetry.Event("projectile_impact", $"{killerId}>{hit.transform.name}@{hit.point.x:0.0},{hit.point.y:0.0},{hit.point.z:0.0}");
            bool isPlayer = hit.transform.CompareTag("Player") || (root != null && root.CompareTag("Player"));
            // Her floor shield takes the bullet and wears down (2026-10-31). It does not drop like a floater.
            FloorShield shield = !returned ? hit.transform.GetComponentInParent<FloorShield>() : null;
            if (shield != null)
            {
                shield.Absorb(damage, hit.point, transform.forward);
                ShotEffects.Impact(hit.point, hit.normal, SurfaceKind.Concrete, withSound: true);
                Release();
                return;
            }
            // An enemy bullet that hits a floater drops it, unhurt (Bruno, 2026-10-22).
            TelekinesisLift floater = !returned && !isPlayer ? hit.transform.GetComponentInParent<TelekinesisLift>() : null;
            if (floater != null && floater.CanLaunch) floater.Release(attacker);
            // A shield from the front stops a returned bullet (Bruno, 2026-10-24).
            IFrontGuard guard = (returned || friendly) && !isPlayer ? hit.transform.GetComponentInParent<IFrontGuard>() : null;
            if (guard != null && guard.Blocks(hit.point - transform.forward * 2f))
            {
                guard.Blocked(hit.point, "returned_bullet");
                Release();
                return;
            }
            // mk_edgar: the bullets of a dominated figure hurt its colleagues, and theirs hurt it. No other enemy bullet hurts a figure.
            Health figure = !returned && !isPlayer ? hit.transform.GetComponentInParent<Health>() : null;
            if (figure != null && !figure.IsDead && friendly != (figure.TryGetComponent(out Dominated _)))
            {
                figure.TakeDamage(damage);
                HitEventBus.Raise(new HitInfo
                {
                    Attacker = attacker,
                    Victim = figure.gameObject,
                    HitCollider = hit.collider,
                    HitTransform = hit.transform,
                    HitPoint = hit.point,
                    HitNormal = hit.normal,
                    DamageAmount = damage,
                    DamageType = DamageType.EnemyProjectile,
                    WasFatal = figure.IsDead
                });
                RunTelemetry.Event("figure_hit", $"{figure.name}:{damage:0}");
                Release();
                return;
            }
            if (returned && !isPlayer)
            {
                Health enemy = hit.transform.GetComponentInParent<Health>();
                if (enemy != null && !enemy.IsDead)
                {
                    enemy.TakeDamage(damage);
                    HitEventBus.Raise(new HitInfo
                    {
                        Attacker = attacker,
                        Victim = enemy.gameObject,
                        HitCollider = hit.collider,
                        HitTransform = hit.transform,
                        HitPoint = hit.point,
                        HitNormal = hit.normal,
                        DamageAmount = damage,
                        DamageType = DamageType.PsychicTelekinesis,
                        WasFatal = enemy.IsDead
                    });
                    enemy.GetComponentInParent<IStaggerable>()?.Stagger(0.8f);
                    RunTelemetry.Event("bullet_returned_hit", $"{enemy.name}:{damage:0}");
                }
                else if (enemy == null)
                {
                    HitRoom(hit, DamageType.PsychicTelekinesis);
                }
            }
            else if (!isPlayer && hit.transform.GetComponentInParent<Health>() == null)
            {
                // The room: a breakable wears down (Bruno, 2026-10-24: their bullets wear down her cover), an item flies.
                HitRoom(hit, DamageType.EnemyProjectile);
            }
            else if (isPlayer)
            {
                Health health = hit.transform.GetComponentInParent<Health>() ?? root.GetComponentInChildren<Health>();
                if (health != null && !health.IsDead)
                {
                    DeathMenuUI.SetKiller(killerId, attacker);
                    health.TakeDamage(GlorifiedBody.Systems.DifficultyManager.EnemyDamage(damage));
                    HitEventBus.Raise(new HitInfo
                    {
                        Attacker = attacker,
                        Victim = health.gameObject,
                        HitCollider = hit.collider,
                        HitTransform = hit.transform,
                        HitPoint = hit.point,
                        HitNormal = hit.normal,
                        DamageAmount = damage,
                        DamageType = DamageType.EnemyProjectile,
                        WasFatal = health.IsDead
                    });
                    RunTelemetry.Event("player_hit", $"{killerId}:{damage:0}");
                }
            }

            Release();
        }
    }
}
