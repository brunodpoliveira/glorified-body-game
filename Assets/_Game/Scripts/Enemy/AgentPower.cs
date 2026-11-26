using UnityEngine;
using GlorifiedBody.Characters;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Destruction;
using GlorifiedBody.Player;
using GlorifiedBody.Spectacle;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The one power of a men in black agent (DEMO_PLAN §14, CANON rounds 49, 405, 445): mk_warspite, mk_erebus or mk_orzabal. The
    /// power is the weapon: the agent carries no gun (round 405, item 10). DummyShooter runs the aim and the circle of every gun
    /// (Weapon.Power), shorter by ChargeShare: an agent charges faster than Lucy (round 405, item 4). At the end of the circle the
    /// power lands at the locked point, at once. She dodges it as she dodges a shot: out of the locked line (mk_warspite) or off the
    /// locked point (mk_erebus, mk_orzabal) before the circle closes. The effects reuse her power code: the side wave (WaveSides),
    /// the burn (BurningStatus), the fire of things (ThingFire, the LaserFire rule), the cover (Breakables), the throw (PlayerKnockdown).
    /// - mk_warspite: a pressure wave along the line. It hits her harder than her wave hits a figure, knocks her down, and its side
    ///   wave reaches farther than hers (round 445, item 2: SideRadius against WaveSides.SideRadius).
    /// - mk_erebus: a fire burst at the point. She burns longer and hotter than a figure she burns; burnable things round the point
    ///   catch fire out to SideRadius.
    /// - mk_orzabal: she is lifted and thrown (PlayerKnockdown) and lands hurt; the loose things round the point fly up.
    /// While the circle runs, his hands glow in the capsule colour of the power (round 405, item 8): white, amber, cyan.
    /// Every number here is PROPOSED (the enemy numbers live in the enemy classes, as DummyShooter's slap).
    /// </summary>
    [RequireComponent(typeof(DummyShooter))]
    public sealed class AgentPower : MonoBehaviour
    {
        public enum Kind { Warspite, Erebus, Orzabal }

        // ── The numbers, PROPOSED (round 405, item 4: stronger, faster; round 445, item 2: a wider wave) ──
        /// <summary>Times her damage at a full circle (PowerDefinition.baseDamage of her assets, CreatePowerAssets).</summary>
        public const float StrengthOverLucy = 1.5f;
        /// <summary>His aim and circle take this share of the difficulty's gun time (1.5 s on the default: 0.9 s; her full circle is 1.5 s).</summary>
        public const float ChargeShare = 0.6f;
        /// <summary>Her full circle of mk_warspite and mk_erebus (CreatePowerAssets), the measure of "faster".</summary>
        public const float LucyFullCharge = 1.5f;
        /// <summary>m to each side of the line: the side wave of an agent (hers is WaveSides.SideRadius, 2.5 m). Also the fire radius of mk_erebus.</summary>
        public const float SideRadius = 3.5f;
        /// <summary>m to each side of the line: the wave hits her inside this (her own corridor is PsychicPowers.WaveRadius, 0.75 m).</summary>
        public const float WaveHalfWidth = 1.0f;
        public const float WaveSpeed = 12f;                        // m/s of the things it throws (hers: 10 at a full circle)
        public const float WarspiteDamage = 35f * StrengthOverLucy;  // 52.5: her full mk_warspite is 35
        public const float WarspitePush = 7f, WarspiteLift = 2.5f;   // m/s: she is thrown along the line
        public const float ErebusRadius = 1.2f;                    // m round the point: she burns inside it
        public const float ErebusHeat = 5f * StrengthOverLucy;     // 7.5 at once: her full mk_erebus hits for 5
        public const float ErebusBurnPerSecond = 6f * StrengthOverLucy; // 9 a second: hers is 6
        public const float ErebusBurnSeconds = 4f;
        public const float OrzabalRadius = 1.0f;                   // m round the point: she is lifted inside it
        public const float OrzabalDamage = 40f * StrengthOverLucy; // 60 on the landing: her full mk_orzabal slam is 40
        public const float OrzabalLift = 7f, OrzabalPush = 4f;     // m/s up, and away from him
        public const float OrzabalThingsRadius = 2.5f;             // m: the loose things round the point fly up
        public const float GlowRange = 3f, GlowIntensity = 4f;

        public static readonly Color WarspiteColour = new Color(0.92f, 0.95f, 1f);
        public static readonly Color ErebusColour = new Color(1f, 0.62f, 0.18f);
        public static readonly Color OrzabalColour = new Color(0.25f, 0.95f, 1f);

        [SerializeField] private Kind kind = Kind.Warspite;

        public Kind Power { get => kind; set => kind = value; }
        public static Color ColourOf(Kind k) => k == Kind.Erebus ? ErebusColour : k == Kind.Orzabal ? OrzabalColour : WarspiteColour;
        /// <summary>The kind of a class id: agent_warspite, agent_erebus, agent_orzabal. Null for any other class.</summary>
        public static Kind? KindOf(string classId)
        {
            if (string.IsNullOrEmpty(classId) || !classId.StartsWith("agent_")) return null;
            if (classId.Contains("erebus")) return Kind.Erebus;
            if (classId.Contains("orzabal")) return Kind.Orzabal;
            if (classId.Contains("warspite")) return Kind.Warspite;
            return null;
        }
        public static bool IsAgentId(string id) => KindOf(id).HasValue;
        /// <summary>The power as its name in the game: mk_warspite, mk_erebus, mk_orzabal.</summary>
        public string PowerName => kind == Kind.Erebus ? "mk_erebus" : kind == Kind.Orzabal ? "mk_orzabal" : "mk_warspite";

        // What a test reads.
        public int Releases { get; private set; }
        public int HitsOnHer { get; private set; }
        /// <summary>her, dodged, cover, no_her (a place), dead.</summary>
        public string LastResult { get; private set; } = "";
        public float LastDamage { get; private set; }
        public int LastThingsMoved { get; private set; }
        public int LastThingsLit { get; private set; }
        public float LastReleaseTime { get; private set; } = -10f;
        public float GlowNow => glow != null && glow.enabled ? glow.intensity : 0f;

        private DummyShooter gun;
        private Animator animator;
        private Light glow;
        private Transform hand;

        private void Awake()
        {
            gun = GetComponent<DummyShooter>();
            gun.TimingScale = ChargeShare;
            animator = GetComponentInChildren<Animator>();
            hand = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            var g = new GameObject("PowerGlow");
            g.transform.SetParent(hand != null ? hand : transform, false);
            if (hand == null) g.transform.localPosition = Vector3.up * Body.ChestHeight;
            glow = g.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = ColourOf(kind);
            glow.range = GlowRange;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
            glow.enabled = false;
        }

        /// <summary>Where the power leaves him: the right palm (the Warspite gauntlet's emitter plate), else his chest.</summary>
        public Vector3 Source => hand != null ? hand.position : transform.position + Vector3.up * Body.ChestHeight;

        private void Update()
        {
            // The telegraph on him: the hands glow while the circle runs, brighter as it closes.
            bool charging = gun.HoldsSlot && gun.CurrentAttack == DummyShooter.Attack.Power;
            if (glow.enabled != charging) glow.enabled = charging;
            if (!charging) return;
            glow.color = ColourOf(kind);
            float k = gun.Current == DummyShooter.State.Telegraph ? 0.35f + 0.65f * gun.TelegraphProgress : 0.2f;
            glow.intensity = GlowIntensity * k * (1f + 0.15f * Mathf.Sin(Time.time * 40f));
        }

        /// <summary>The power at the locked point. her: the hunted figure (null for a place).</summary>
        public void Release(Vector3 point, Transform her, string killerId)
        {
            Releases++;
            LastReleaseTime = Time.time;
            LastDamage = 0f;
            LastThingsMoved = LastThingsLit = 0;
            Health herHealth = her != null ? her.GetComponentInChildren<Health>() : null;
            if (herHealth != null && herHealth.IsDead) herHealth = null;
            switch (kind)
            {
                case Kind.Warspite: Wave(point, her, herHealth, killerId); break;
                case Kind.Erebus: Burst(point, her, herHealth, killerId); break;
                case Kind.Orzabal: Lift(point, her, herHealth, killerId); break;
            }
            RunTelemetry.Event("agent_power", $"{name}:{PowerName}:{LastResult}:{LastDamage:0.0}:{LastThingsMoved}:{LastThingsLit}");
        }

        // ── mk_warspite: the wave along the line ─────────────────────

        private void Wave(Vector3 point, Transform her, Health herHealth, string killerId)
        {
            Vector3 from = transform.position + Vector3.up * Body.ChestHeight;
            Vector3 flat = Vector3.ProjectOnPlane(point - from, Vector3.up);
            if (flat.sqrMagnitude < 0.01f) flat = transform.forward;
            Vector3 dir = flat.normalized;
            float length = flat.magnitude + 1.5f; // the wave runs on past the point
            // Cover on the line takes it, as cover takes hers (Breakables.CoverOnLine).
            Breakable cover = Breakables.CoverOnLine(from, point, out Vector3 coverPoint);
            if (cover != null)
            {
                cover.Damage(WarspiteDamage, DamageType.PsychicBlast, coverPoint, dir);
                Breakables.Splash(coverPoint, 1.2f + 0.8f, WarspiteDamage * 0.6f, DamageType.PsychicBlast, cover);
                length = Vector3.ProjectOnPlane(coverPoint - from, Vector3.up).magnitude;
                LastResult = "cover";
            }
            Sfx(GlorifiedBody.Audio.Sfx.Blast, Source);
            LastThingsMoved = WaveSides.Apply(from, dir, length, transform.position.y, WaveSpeed, 1f, her != null ? her.gameObject : null, SideRadius);
            DestructionFx.Glints(from + dir * Mathf.Min(length, 3f), 14);
            if (cover != null) return;
            if (herHealth == null) { LastResult = her == null ? "no_her" : "dead"; return; }
            Vector3 chest = her.position + Vector3.up * Body.ChestHeight;
            Vector3 rel = Vector3.ProjectOnPlane(chest - from, Vector3.up);
            float along = Vector3.Dot(rel, dir);
            float aside = (rel - dir * along).magnitude;
            if (along < 0f || along > length || aside > WaveHalfWidth || herHealth.IsInvulnerable) { LastResult = "dodged"; return; }
            Vector3 push = dir * WarspitePush + Vector3.up * WarspiteLift;
            HitHer(herHealth, her, chest, -dir, WarspiteDamage, DamageType.PsychicBlast, killerId, push);
            Breakables.Splash(chest, 1.2f, WarspiteDamage * 0.6f, DamageType.PsychicBlast);
        }

        // ── mk_erebus: the fire burst at the point ───────────────────

        private void Burst(Vector3 point, Transform her, Health herHealth, string killerId)
        {
            Vector3 from = Source;
            Breakable cover = Breakables.CoverOnLine(from, point, out Vector3 coverPoint);
            if (cover != null)
            {
                cover.Damage(ErebusHeat * 2f, DamageType.PsychicFire, coverPoint, (point - from).normalized);
                point = coverPoint;
            }
            Sfx(GlorifiedBody.Audio.Sfx.Fire, point);
            Flames(point);
            Breakables.Splash(point, ErebusRadius, ErebusHeat, DamageType.PsychicFire);
            // The things that burn catch fire round the point (wood, plastic: the LaserFire rule), out to SideRadius.
            foreach (Breakable b in new System.Collections.Generic.List<Breakable>(Breakable.All))
            {
                if (b == null || b.IsBroken || !LaserFire.Burns(b.Material)) continue;
                Vector3 near = b.Bounds.ClosestPoint(point);
                if (Vector3.ProjectOnPlane(near - point, Vector3.up).magnitude > SideRadius) continue;
                if (ThingFire.Start(b.gameObject, b.Bounds) != null) LastThingsLit++;
            }
            if (cover != null) { LastResult = "cover"; return; }
            if (herHealth == null) { LastResult = her == null ? "no_her" : "dead"; return; }
            Vector3 chest = her.position + Vector3.up * Body.ChestHeight;
            if (Vector3.ProjectOnPlane(chest - point, Vector3.up).magnitude > ErebusRadius || herHealth.IsInvulnerable) { LastResult = "dodged"; return; }
            HitHer(herHealth, her, chest, (from - chest).normalized, ErebusHeat, DamageType.PsychicFire, killerId, Vector3.zero);
            if (!herHealth.IsDead) BurningStatus.Ignite(herHealth.gameObject, gameObject, GlorifiedBody.Systems.DifficultyManager.EnemyDamage(ErebusBurnPerSecond), ErebusBurnSeconds);
        }

        private void Flames(Vector3 point)
        {
            if (!SpectacleFx.Enabled) return;
            SpectacleRig rig = SpectacleRig.Get();
            if (rig == null) return;
            for (int i = 0; i < 22; i++)
            {
                Vector3 v = (Random.insideUnitSphere * 0.8f + Vector3.up * 1.2f) * Random.Range(1.2f, 3f);
                SpectacleRig.Emit(rig.Flame, point + Random.insideUnitSphere * 0.4f, v, Random.Range(0.25f, 0.5f), Random.Range(0.25f, 0.5f), new Color(1f, 0.6f, 0.22f, 0.95f));
            }
            for (int i = 0; i < 8; i++)
                SpectacleRig.Emit(rig.Smoke, point + Vector3.up * 0.6f, Vector3.up * Random.Range(0.5f, 1.2f) + Random.insideUnitSphere * 0.3f, Random.Range(0.4f, 0.7f), Random.Range(2f, 3f), new Color(0.25f, 0.23f, 0.22f, 0.5f), Random.Range(0f, 360f));
        }

        // ── mk_orzabal: she is lifted and thrown ─────────────────────

        private void Lift(Vector3 point, Transform her, Health herHealth, string killerId)
        {
            Sfx(GlorifiedBody.Audio.Sfx.Lift, point);
            DestructionFx.Glints(point, 18);
            // The loose things round the point fly up (the chaos of her own lift).
            foreach (Collider c in Physics.OverlapSphere(point, OrzabalThingsRadius, ~LayerMask.GetMask("Player"), QueryTriggerInteraction.Ignore))
            {
                Rigidbody body = c.attachedRigidbody;
                if (body == null || body.isKinematic || c.GetComponentInParent<Health>() != null) continue;
                body.WakeUp();
                body.linearVelocity += Vector3.up * Random.Range(3f, 5f) + Random.insideUnitSphere * 1.5f;
                body.angularVelocity += Random.insideUnitSphere * 4f;
                LastThingsMoved++;
            }
            if (herHealth == null) { LastResult = her == null ? "no_her" : "dead"; return; }
            Vector3 chest = her.position + Vector3.up * Body.ChestHeight;
            if (Vector3.ProjectOnPlane(chest - point, Vector3.up).magnitude > OrzabalRadius || herHealth.IsInvulnerable) { LastResult = "dodged"; return; }
            Vector3 away = Vector3.ProjectOnPlane(her.position - transform.position, Vector3.up);
            away = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
            HitHer(herHealth, her, chest, -away, OrzabalDamage, DamageType.PsychicBlast, killerId, away * OrzabalPush + Vector3.up * OrzabalLift);
        }

        // ── Shared ───────────────────────────────────────────────────

        /// <summary>The hit on her: the damage (times the difficulty), the hit on the bus, and the throw when push is not zero.</summary>
        private void HitHer(Health herHealth, Transform her, Vector3 point, Vector3 normal, float damage, DamageType type, string killerId, Vector3 push)
        {
            GlorifiedBody.UI.DeathMenuUI.SetKiller(killerId, gameObject);
            if (push != Vector3.zero) PlayerDeathFall.PushNext(push, point); // her death runs inside TakeDamage: the fall must know the push first
            float dealt = GlorifiedBody.Systems.DifficultyManager.EnemyDamage(damage);
            herHealth.TakeDamage(dealt);
            LastDamage = dealt;
            HitsOnHer++;
            LastResult = "her";
            HitEventBus.Raise(new HitInfo
            {
                Attacker = gameObject,
                Victim = herHealth.gameObject,
                HitTransform = her,
                HitPoint = point,
                HitNormal = normal,
                DamageAmount = dealt,
                DamageType = type,
                WasFatal = herHealth.IsDead,
                Charge = 1f
            });
            RunTelemetry.Event("player_hit", $"{killerId}:{PowerName}:{dealt:0}");
            if (push != Vector3.zero && !herHealth.IsDead) PlayerKnockdown.Begin(herHealth.gameObject, push, point);
        }

        private static void Sfx(string key, Vector3 at)
        {
            try { GlorifiedBody.Audio.Sfx.Play(key, at, 0.9f); }
            catch (System.Exception) { /* a test room may have no audio: the power still lands */ }
        }
    }
}
