using System;
using System.Collections;
using UnityEngine;
using GlorifiedBody.Characters;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Destruction;
using GlorifiedBody.Enemy;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// THE SHORT (design §2.8). When the SHORT bar is full, the next power starts a short: a migraine, and
    /// electric shocks fly everywhere out of her control. They do huge damage around her, and they take about
    /// half of her HP before she stabilises. The SHORT capsule ends the short at once. Numbers are PROPOSED.
    /// It can kill her (Bruno, 2026-11-06: "the short should kill the player if their health goes to 0; if they have second
    /// wind, it'll use it and not kill them. otherwise it'll straight up kill them"): a shock at her last HP kills her
    /// (KillerId, the death screen), or takes the second wind. Then the short goes on, and it takes no more HP (Bruno: "the short
    /// goes on as normal, but it doesn't detract health while using up the second wind. reason: a player may strategically short
    /// themselves on purpose to save up on mk").
    /// Bruno, 2026-10-20: it lasts 16 s. She can walk, slowly: no run, no dodge, no powers (TankController.SlowWalk).
    /// The HP drain spreads over the short, and each shock does the same damage to the others as before.
    /// Bruno, 2026-11-16: "16 seconds is too long for the short; make it 10 seconds, it deals the same damage both to the player
    /// and the enemies overall". So 10 s (Seconds), half her HP as before, and the 480 damage of the 16 s short (40 shocks of 12)
    /// spread over the shocks of the 10 s (25 shocks of 19.2 at 0.4 s). Both are constants: a scene kept its serialized 16 s.
    /// One enemy at a time (Bruno, 2026-10-22, design §11.4: "i want the enemies to see their colleagues dying in
    /// a gruesome manner"): every shock hits one victim, the nearest live enemy in the radius, and stays on it
    /// until it dies or leaves the radius. Then the next nearest. A shock-immune target (the bosses) is never
    /// a victim.
    /// Bruno, 2026-10-25: "the freeze/pain anim on the player is only at the start of the shock, to indicate to the
    /// player that the shock status has commenced"; "the shock should also stun the victim"; "placeholder zap, then
    /// real sound". Then: "it should be 2.5 s; the world freezes as the main character plays an anim of pain on the
    /// head; the player char will also play a scream sound. the shock is their power going out of their control".
    /// So the start freezes the world for 2.5 s while Lucy holds her head (unscaled time) and screams. The shocks
    /// start after the freeze. Every shock draws an arc from her to the victim, plays the zap there, stuns it and
    /// jolts its body.
    /// </summary>
    [RequireComponent(typeof(PsychicStats))]
    public sealed class ShortController : MonoBehaviour
    {
        public const float Seconds = 10f;              // (Bruno, 2026-11-16; 16 s before)
        public const float DamageToOthersTotal = 480f; // a whole short, on the enemies: the 16 s short's 40 shocks of 12
        [SerializeField, Min(0.1f)] private float shockInterval = 0.4f;
        [SerializeField, Min(1f)] private float shockRadius = 6f;
        [SerializeField, Range(0f, 1f)] private float selfHpFraction = 0.5f;

        private const float SurgeRadius = 5f; // the lamps the short's start pops, PROPOSED
        public const float StartFreeze = 2.5f;     // s of frozen world at the start (Bruno, 2026-10-25)
        public const string ScreamCaptionKey = "short_scream";
        /// <summary>Who killed her when her own short did (DeathScreenContent).</summary>
        public const string KillerId = "short";

        private static System.Collections.IEnumerator EndScreamCaption()
        {
            yield return new WaitForSecondsRealtime(StartFreeze);
            GlorifiedBody.Subtitles.SubtitleService.Hide(ScreamCaptionKey);
        }
        private const float StartRecovery = 0.2f;  // s back to full speed
        public const string ScreamPath = "Audio/lucy_scream"; // Resources: the placeholder scream (ffmpeg, 2026-10-25)
        public const string ZapPath = "Audio/short_zap"; // Resources: the placeholder zap (ffmpeg, 2026-10-25)
        /// <summary>A shock stuns its victim a little longer than the gap to the next shock: a stun with no break.</summary>
        public float StunSeconds => shockInterval + 0.2f;

        private PsychicStats stats;
        private Health health;
        private TankController tank; // optional: the slow walk during the short
        private float pendingSelf; // Self damage that a dodge frame blocked. Lands at the next shock.
        private bool windTaken;    // this short took the second wind: it takes no more HP

        /// <summary>This short took the second wind, and it hurts her no more.</summary>
        public bool WindTaken => windTaken;

        public bool IsActive { get; private set; }
        /// <summary>The time the last short ended (the death lines: after a short, sweep item 15).</summary>
        public float EndedAt { get; private set; } = -100f;
        public float Remaining { get; private set; }
        public int ShocksFired { get; private set; }
        /// <summary>The enemy the shocks hit now. Null when nobody is in the radius.</summary>
        public Health Victim { get; private set; }
        public float Duration => Seconds;
        /// <summary>One shock on an enemy: the total over the shocks of a whole short.</summary>
        public float ShockDamage => DamageToOthersTotal / Shocks;
        private int Shocks => Mathf.Max(1, Mathf.RoundToInt(Seconds / shockInterval));

        /// <summary>The shocks a whole short fires, counted as Run counts them (10 s at 0.4 s: 26, as the float steps fall).</summary>
        public int ShocksInAShort
        {
            get
            {
                float left = Seconds;
                int n = 0;
                while (left > 0f && n < 1000) { n++; left -= shockInterval; }
                return n;
            }
        }

        /// <summary>The HP one whole short takes from her now (the drain of every shock it fires; about half her maximum).
        /// mk_sargon is refused at or under this (round 339).</summary>
        public float FullSelfDrain => health != null ? health.MaxHealth * selfHpFraction / Shocks * ShocksInAShort : 0f;
        /// <summary>The start's freeze and pain ran this many times (the tests).</summary>
        public int StartPains { get; private set; }
        public int Zaps { get; private set; }
        public int Screams { get; private set; }
        /// <summary>The pain of the start goes on (unscaled time): no shock yet.</summary>
        public bool InPain => IsActive && Time.unscaledTime < painUntil;
        private float painUntil;
        public int Arcs { get; private set; }

        public event Action OnShortBegan;
        public event Action OnShortEnded;

        private void Awake()
        {
            stats = GetComponent<PsychicStats>();
            health = GetComponent<Health>();
            tank = GetComponent<TankController>();
        }

        private void OnDisable()
        {
            if (tank != null) tank.SetSlowWalk(false);
        }

        public void Begin()
        {
            if (IsActive || health.IsDead) return;
            IsActive = true;
            Remaining = Seconds;
            ShocksFired = 0;
            Victim = null;
            pendingSelf = 0f;
            windTaken = false;
            stats.RegenPaused = true;
            if (tank != null) tank.SetSlowWalk(true);
            // Her powers leave her control: a held floater drops at once, unhurt (Bruno, 2026-10-26).
            PsychicPowers powers = GetComponent<PsychicPowers>();
            if (powers != null && powers.HeldLift != null) powers.HeldLift.Release(gameObject);
            RunTelemetry.Event("short_begin", $"hp={health.CurrentHealth:0}");
            // The surge pops the lamps near her (the breakable cover, 2026-10-24, PROPOSED).
            Breakables.Surge(transform.position + Vector3.up * 1.5f, SurgeRadius);
            StartPain();
            OnShortBegan?.Invoke();
            StartCoroutine(Run());
        }

        /// <summary>
        /// A short that ran when she went through a door (or saved) goes on here with its seconds left (2026-10-31,
        /// Bruno: "carry the short into the next room"). No new freeze, no pain, no surge: the shocks go on.
        /// </summary>
        public void GoOn(float secondsLeft)
        {
            if (IsActive || health.IsDead || secondsLeft <= 0f) return;
            IsActive = true;
            Remaining = Mathf.Min(Seconds, secondsLeft);
            Victim = null;
            pendingSelf = 0f;
            windTaken = false;
            painUntil = 0f;
            stats.RegenPaused = true;
            if (tank != null) tank.SetSlowWalk(true);
            RunTelemetry.Event("short_goes_on", $"{Remaining:0.0}s");
            OnShortBegan?.Invoke();
            StartCoroutine(Run());
        }

        /// <summary>The migraine hits: the game freezes for a moment, and Lucy's pain clip plays through it.</summary>
        private void StartPain()
        {
            StartPains++;
            painUntil = Time.unscaledTime + StartFreeze;
            ImpactFrameController.Instance?.RequestImpactFrame(StartFreeze, StartRecovery);
            if (PlayOnce(ref scream, ref screamLoaded, ScreamPath, transform.position + Vector3.up * 1.6f, 1f, GlorifiedBody.Audio.SoundChannel.Voice)) Screams++;
            // The sound has a caption too, for the frozen start only (a game-time line outlived the freeze by 2.5 s).
            GlorifiedBody.Subtitles.SubtitleService.Show(ScreamCaptionKey, GlorifiedBody.Subtitles.Speaker.NameOf(gameObject), "[screams]");
            StartCoroutine(EndScreamCaption());
            PoseClips clips = PoseClips.Load();
            Animator animator = GetComponentInChildren<Animator>();
            if (clips == null || clips.lucyPain == null || animator == null) return;
            PoseOverride pose = animator.GetComponent<PoseOverride>() ?? animator.gameObject.AddComponent<PoseOverride>();
            pose.Play(clips.lucyPain, loop: false, unscaledTime: true, from: PoseClips.PainFrom, length: StartFreeze);
        }

        /// <summary>Ends the short. The SHORT capsule ends it early (the caller lowers the bar).</summary>
        public void End(bool byDrug, string reason = null)
        {
            if (!IsActive) return;
            IsActive = false;
            EndedAt = Time.time;
            Remaining = 0f;
            stats.RegenPaused = false;
            if (tank != null) tank.SetSlowWalk(false);
            stats.ResetShort();
            RunTelemetry.Event("short_end", reason ?? (byDrug ? "drug" : "timeout"));
            OnShortEnded?.Invoke();
        }

        private IEnumerator Run()
        {
            float selfPerShock = health.MaxHealth * selfHpFraction / Shocks;
            // The pain first: the world stands still while she holds her head. Then the power goes out of control.
            while (IsActive && InPain) yield return null;
            while (IsActive && Remaining > 0f)
            {
                if (health.IsDead)
                {
                    End(byDrug: false); // no shocks from a body
                    yield break;
                }
                Shock(selfPerShock);
                if (!IsActive) yield break;
                yield return new WaitForSeconds(shockInterval);
                Remaining -= shockInterval;
            }

            if (IsActive) End(byDrug: false);
        }

        private void Shock(float selfDamage)
        {
            ShocksFired++;
            Vector3 origin = transform.position;
            if (!CanShock(Victim, origin)) Victim = NearestVictim(origin);
            Health other = Victim;
            if (other == null) ShockAThing(origin); // no one in reach: a lamp or a thing on a table (Bruno, 2026-11-15)
            if (other != null) Strike(other, origin);

            // The migraine. Invulnerable frames (the second wind, the tutorial) block a shock, so a shock that lands in them
            // waits for the next one. The total stays about half her HP.
            if (windTaken)
            {
                // Nothing more from her: the second wind paid for this short.
            }
            else if (health.IsInvulnerable)
            {
                if (!health.IsGod) pendingSelf += selfDamage; // the god cheat (round 557) drops the drain: none lands when it goes off
            }
            else
            {
                float self = selfDamage + pendingSelf;
                pendingSelf = 0f;
                // mk_sargon never kills her (round 339): with it, every short is hers, and its drain stops at 1 HP (a hit from
                // an enemy during it can still kill her).
                if (PsychicPowers.SargonUnlocked) self = Mathf.Min(self, Mathf.Max(0f, health.CurrentHealth - 1f));
                bool lethal = self >= health.CurrentHealth;
                if (lethal) GlorifiedBody.UI.DeathMenuUI.LastKillerId = KillerId;
                if (self > 0f) health.TakeDamage(self);
                if (health.IsDead)
                {
                    End(byDrug: false, "death"); // no shocks from a body
                    return;
                }
                if (lethal && health.IsSecondWindInvulnerable)
                {
                    windTaken = true;
                    RunTelemetry.Event("short_took_second_wind", $"hp={health.CurrentHealth:0}");
                }
            }

            // Round 399: the final look. Bolts crawl over her skin and leap to the floor and the walls (Rendering.BodyDischarge); they stay
            // round her body (round 286: a spark at 2.7 m sat in a ceiling camera's lens). The victim crackles too: it shows who it hits.
            GlorifiedBody.Rendering.BodyDischarge.On(gameObject).Burst(7, 3, 1.6f);
            if (other != null) GlorifiedBody.Rendering.BodyDischarge.On(other.gameObject).Burst(4, 1, 1f);
            RunTelemetry.Event("short_shock", $"{ShocksFired} hp={health.CurrentHealth:0} hit={(other != null ? other.name : "none")}");
        }

        /// <summary>A shock on one victim: the damage, the hit, and what shows who it hits (the arc, the zap, the stun, the
        /// jolt). The short and the bolt of mk_sargon both use it.</summary>
        private void Strike(Health other, Vector3 origin)
        {
            other.TakeDamage(ShockDamage);
            HitEventBus.Raise(new HitInfo
            {
                Attacker = gameObject,
                Victim = other.gameObject,
                HitTransform = other.transform,
                HitPoint = other.transform.position + Vector3.up,
                HitNormal = (other.transform.position - origin).normalized,
                DamageAmount = ShockDamage,
                DamageType = DamageType.ShortShock,
                WasFatal = other.IsDead
            });
            // Who it hits (Bruno: "as of now it is not clear who the shock is damaging"): the arc, the zap, the
            // stun, the jolt.
            Vector3 victimChest = other.transform.position + Vector3.up * GlorifiedBody.Characters.Body.ChestHeight;
            ShockArc.Show(origin + Vector3.up * GlorifiedBody.Characters.Body.ChestHeight, victimChest);
            Arcs++;
            if (PlayOnce(ref zap, ref zapLoaded, ZapPath, victimChest, UnityEngine.Random.Range(0.9f, 1.1f), GlorifiedBody.Audio.SoundChannel.Sfx)) Zaps++;
            if (!other.IsDead)
            {
                other.GetComponentInParent<IStaggerable>()?.Stagger(StunSeconds);
                Animator body = other.GetComponentInChildren<Animator>();
                if (body != null && body.isHuman)
                {
                    Tremble tremble = body.GetComponent<Tremble>() ?? body.gameObject.AddComponent<Tremble>();
                    tremble.Jolt(StunSeconds);
                }
            }
        }

        // ── mk_sargon: the controlled bolt ───────────────────────────

        /// <summary>The gap between two shocks of the short, and between two bolts of mk_sargon.</summary>
        public float ShockInterval => shockInterval;
        /// <summary>The HP one shock takes from her: a 25th of half her maximum (3 of 150).</summary>
        public float SelfPerShock => health != null ? health.MaxHealth * selfHpFraction / Shocks : 0f;
        /// <summary>The bolts of mk_sargon so far (the tests).</summary>
        public int Bolts { get; private set; }
        /// <summary>The enemy the last bolt hit, or null (a lamp, a thing, or nothing in reach).</summary>
        public Health LastBoltVictim { get; private set; }

        /// <summary>
        /// One bolt of mk_sargon (Bruno, 2026-11-23: "an instant but controlled lighting bolt that continues in the same rythmic
        /// pace as the normal uncontrolled short as the player holds the attack button"). One shock of the short, under her
        /// control: no freeze, no pain, no scream, no slow walk, no surge, and it does not make the short active. It goes to the
        /// locked target when the shock can reach it, else to the nearest enemy in reach, else to a lamp or a thing, as the short
        /// does. It does the damage of one shock of the short and takes the HP of one shock from her, never under 1 HP (round
        /// 339). A boss is never hit. With nothing to hit, it does not fire and costs nothing (Bruno, 2026-11-23: "sargon not
        /// firing on power armor enemy, but still consuming hp anyway?"): ask BoltRefusal first. PsychicPowers fires it each
        /// ShockInterval while the attack key is held. True when it fired.
        /// </summary>
        public bool Bolt(LockOnTargetable aim)
        {
            if (health == null || health.IsDead) return false;
            Vector3 origin = transform.position;
            Health aimed = Aimed(aim);
            Health other = CanShock(aimed, origin) ? aimed : NearestVictim(origin);
            if (other == null && !ShockAThing(origin)) return false; // nothing in reach: no bolt, no HP
            if (other != null) Strike(other, origin);
            Bolts++;
            LastBoltVictim = other;

            float self = Mathf.Min(SelfPerShock, Mathf.Max(0f, health.CurrentHealth - 1f));
            if (self > 0f) health.TakeDamage(self); // invulnerable frames block it, as they block any hit

            GlorifiedBody.Rendering.BodyDischarge.On(gameObject).Burst(3, 1, 1f); // round 399: her own current, smaller than the short's
            if (other != null) GlorifiedBody.Rendering.BodyDischarge.On(other.gameObject).Burst(4, 1, 1f);
            RunTelemetry.Event("sargon_bolt", $"{Bolts} hp={health.CurrentHealth:0} hit={(other != null ? other.name : "a thing")}");
            return true;
        }

        private static Health Aimed(LockOnTargetable aim) =>
            aim != null && aim.IsAlive ? aim.GetComponent<Health>() ?? aim.GetComponentInParent<Health>() ?? aim.GetComponentInChildren<Health>() : null;

        /// <summary>
        /// Why a bolt cannot fire now, or null when it has something to hit (an enemy in reach, a lamp or a thing). The lock
        /// gives the reason: a boss ("sargon_boss", the HUD: IT RESISTS), out of reach ("sargon_far", TOO FAR), or no lock
        /// ("sargon_none", NOTHING IN REACH).
        /// </summary>
        public string BoltRefusal(LockOnTargetable aim)
        {
            Vector3 origin = transform.position;
            if (CanShock(Aimed(aim), origin) || NearestVictim(origin) != null || ShockAThing(origin, apply: false)) return null;
            if (aim != null && aim.IsAlive && aim.IsShockImmune) return "sargon_boss";
            if (aim != null && aim.IsAlive) return "sargon_far";
            return "sargon_none";
        }

        /// <summary>The shocks that went to a lamp or a table's thing (no enemy in reach).</summary>
        public int ThingsShocked { get; private set; }
        public const float ThingKick = 4f; // m/s: a shocked thing jumps off its table, PROPOSED

        /// <summary>
        /// Bruno, 2026-11-15: "short should aim and destroy those lights and greebles when no enemies present". With no live
        /// enemy in the radius, the shock goes to the nearest intact lamp (it breaks), else to the nearest thing on a table (it
        /// jumps off), in her room or in a line of sight. The arc, the zap and the spark show it, as on a person. True when it
        /// found one. With apply false it only looks (the bolt of mk_sargon asks before it fires).
        /// </summary>
        private bool ShockAThing(Vector3 origin, bool apply = true)
        {
            Vector3 chest = origin + Vector3.up * GlorifiedBody.Characters.Body.ChestHeight;
            Vector3? at = null;
            float best = shockRadius * shockRadius;
            BreakableLight lamp = null;
            foreach (Breakable b in Breakable.All)
            {
                if (!(b is BreakableLight light) || b.IsBroken) continue;
                Vector3 c = b.Bounds.center;
                float d = (c - origin).sqrMagnitude;
                if (d >= best || !Reaches(origin, c)) continue;
                best = d;
                lamp = light;
                at = c;
            }
            Greeble thing = null;
            if (lamp == null)
            {
                foreach (Greeble g in Greeble.All)
                {
                    if (g == null || g.Moving) continue;
                    Vector3 c = g.transform.position;
                    float d = (c - origin).sqrMagnitude;
                    if (d >= best || !Reaches(origin, c)) continue;
                    best = d;
                    thing = g;
                    at = c;
                }
            }
            if (at == null) return false;
            if (!apply) return true;
            if (lamp != null) lamp.Break(at.Value, Vector3.down);
            else thing.Disturb(origin, ThingKick);
            ThingsShocked++;
            ShockArc.Show(chest, at.Value);
            Arcs++;
            if (PlayOnce(ref zap, ref zapLoaded, ZapPath, at.Value, UnityEngine.Random.Range(0.9f, 1.1f), GlorifiedBody.Audio.SoundChannel.Sfx)) Zaps++;
            GlorifiedBody.Destruction.DestructionFx.Glints(at.Value, 14);
            RunTelemetry.Event("short_shock_thing", lamp != null ? "lamp:" + lamp.Id : "thing:" + thing.Id);
            return true;
        }

        /// <summary>A shock reaches a point: in her room, or with no wall between.</summary>
        private static bool Reaches(Vector3 origin, Vector3 point) =>
            GlorifiedBody.Rooms.Room.Same(origin, point) || !Physics.Linecast(origin + Vector3.up, point, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore);

        /// <summary>A live enemy in the radius that the shocks can hurt.</summary>
        private bool CanShock(Health other, Vector3 origin)
        {
            if (other == null || other == health || other.IsDead) return false;
            if ((other.transform.position - origin).sqrMagnitude > shockRadius * shockRadius) return false;
            LockOnTargetable target = other.GetComponent<LockOnTargetable>() ?? other.GetComponentInParent<LockOnTargetable>();
            return target == null || !target.IsShockImmune;
        }

        private Health NearestVictim(Vector3 origin)
        {
            Health best = null;
            float bestDistance = float.MaxValue;
            foreach (Collider col in Physics.OverlapSphere(origin, shockRadius, ~0, QueryTriggerInteraction.Ignore))
            {
                Health other = col.GetComponentInParent<Health>();
                if (other == best || !CanShock(other, origin)) continue;
                if (!GlorifiedBody.Rooms.Room.Same(origin, other.transform.position)
                    && Physics.Linecast(origin + Vector3.up, other.transform.position + Vector3.up, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) continue; // no shock through a wall (2026-11-02)
                float distance = (other.transform.position - origin).sqrMagnitude;
                if (distance >= bestDistance) continue;
                best = other;
                bestDistance = distance;
            }
            return best;
        }

        private static AudioClip zap, scream;
        private static bool zapLoaded, screamLoaded;

        /// <summary>A 3D one-shot of a Resources clip on a channel (the zap: SFX, her scream: Voice). False when the clip is missing.</summary>
        private static bool PlayOnce(ref AudioClip clip, ref bool loaded, string path, Vector3 at, float pitch, GlorifiedBody.Audio.SoundChannel channel)
        {
            if (!loaded)
            {
                clip = Resources.Load<AudioClip>(path);
                loaded = true;
            }
            if (clip == null) return false;
            return GlorifiedBody.Audio.GameAudio.PlayClip(clip, at, channel, 1f, true, pitch) != null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSounds()
        {
            zap = scream = null;
            zapLoaded = screamLoaded = false;
        }
    }
}
