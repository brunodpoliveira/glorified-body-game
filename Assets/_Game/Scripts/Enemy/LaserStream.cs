using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Characters;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Destruction;
using GlorifiedBody.Player;
using GlorifiedBody.Rendering;
using GlorifiedBody.UI;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The stream of a laser weapon (the National Guard laser rifle, T66; rounds 406, 407, 445, 446). The suit powers it, so
    /// it has no magazine (round 406). The gun aims as every gun does, with the same laser line, circle and time (DummyShooter,
    /// DEMO_PLAN §6 item 1). At the end of the circle the stream starts and lasts Seconds (5 s for every laser weapon). It is a
    /// hitscan, not a projectile: each frame the line from the muzzle goes out at once to the first thing on it. The stream is a
    /// continuous line, not bolts. Its end starts on the locked point of the telegraph and follows her chest at TrackSpeed
    /// (as the brain's aim), so a run or a dodge takes her out of it, and a walk does not.
    ///
    /// What the line meets: her (DamagePerSecond in ticks, the first at the frame the stream starts, and she catches fire);
    /// her floor shield (it wears down); her dome of force (LaserDeflect: the stream bends into two strands, round 408); another
    /// figure (the line ends on it, unhurt, the rule of the enemy bullets); a floater (it drops); the room (a molten spot, a
    /// scorch, heat on a breakable). Along the line the things in the mk_warspite shockwave radius heat and catch fire
    /// (LaserFire, round 445). The strands are hers, as a returned bullet: they burn the figures they strike, they set things on
    /// fire by the same rule, and they never go back to the shooter. Numbers PROPOSED.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public sealed class LaserStream : MonoBehaviour
    {
        public const float Seconds = 5f;               // CANON, round 446: every laser weapon
        public const float DamagePerSecond = 9f;       // on her, before the difficulty, PROPOSED
        public const float TrackSpeed = 1.4f;          // m/s: the end follows her chest (the brain's aim of 2026-11-08), PROPOSED
        public const float Range = 40f;
        public const float TickSeconds = 0.1f;         // the hits and the heat
        public const float HerBurnPerSecond = 3f, HerBurnSeconds = 2f; // she catches fire in the stream, PROPOSED
        public const float StrandDamagePerSecond = 14f; // her bent stream on a figure, PROPOSED
        public const float StrandRange = 25f;
        public const float BeamRadius = 0.05f;
        public const string HumSfx = "laser_stream", BurnSfx = "laser_burn", StartSfx = "laser_start";
        // The T71 sounds (Bruno's pick v1b): the power-up plays once at the muzzle, the hum comes in over its last 0.1 s and
        // fades out when the stream ends. The levels keep the placeholder's place in the mix: the import normalizes each clip
        // to its peak, so the start (peak 0.51) plays at 0.8 to meet the loop (peak 0.63) at the join. PROPOSED.
        public const float HumVolume = 1f, StartVolume = 0.8f;
        public const float HumInAt = 0.45f, HumInSeconds = 0.1f, HumOutSeconds = 0.3f;

        public enum Hit { None, Her, Dome, Shield, Figure, Room }

        private static readonly List<LaserStream> live = new List<LaserStream>();
        /// <summary>The streams that run now.</summary>
        public static IReadOnlyList<LaserStream> Live => live;

        private DummyShooter gun;
        private Transform target;
        private string killerId;
        private Vector3 end;
        private float startedAt, tickTimer;
        private int stepFrame = -1;
        private bool faded;
        private LaserBeamFx fx;
        private AudioSource hum, sizzle;
        private float humLevel, humFrom = -1f, humOutFrom = -1f;
        private GameObject sizzleHost;
        private readonly List<Vector3> beam = new List<Vector3>(2) { Vector3.zero, Vector3.zero };
        private readonly List<Vector3> arcA = new List<Vector3>(), arcB = new List<Vector3>();
        private readonly List<Vector3> strand = new List<Vector3>();

        public bool Running { get; private set; }
        public Vector3 Origin { get; private set; }
        public Vector3 Direction { get; private set; }
        /// <summary>The end of the line this frame (the contact on the dome when it bends).</summary>
        public Vector3 EndPoint { get; private set; }
        public Hit LastHit { get; private set; }
        public float Elapsed => Running ? Time.time - startedAt : lastLength;
        private float lastLength;
        /// <summary>The line (with no dome) passes within the catch radius of her chest: the dome may rise.</summary>
        public bool Threatens { get; private set; }

        // ── Counters for the tests and the bots ─────────────────────
        public int Streams { get; private set; }
        public float DamageOnHer { get; private set; }
        public int HitsOnHer { get; private set; }
        /// <summary>The time from the start of the stream to its first hit on her (0: in the frame it started).</summary>
        public float FirstHitDelay { get; private set; } = -1f;
        public int FramesBent { get; private set; }
        public int StrandHitsOnShooter { get; private set; }
        public int StrandHitsOnFigures { get; private set; }
        /// <summary>The worst line of a strand's way out toward the shooter: the cosine (below 0: away from him).</summary>
        public float WorstStrandToShooter { get; private set; } = -1f;
        public Vector3 LastStrandOutA { get; private set; }
        public Vector3 LastStrandOutB { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => live.Clear();

        /// <summary>The stream that reaches toward her now (the dome's trigger), or null.</summary>
        public static LaserStream OnHer(Transform her)
        {
            foreach (LaserStream s in live)
                if (s != null && s.Running && s.Threatens) return s;
            return null;
        }

        /// <summary>The stream starts at the end of the circle (DummyShooter.Fire). aim: the locked point; hunted: what it follows.</summary>
        public void Begin(DummyShooter shooter, Vector3 aim, Transform hunted, string id)
        {
            gun = shooter;
            target = hunted;
            killerId = id;
            end = aim;
            startedAt = Time.time;
            tickTimer = TickSeconds; // the first tick at once: a hitscan hits in the frame it fires
            Running = true;
            faded = false;
            Streams++;
            FirstHitDelay = -1f;
            if (!live.Contains(this)) live.Add(this);
            if (fx == null) fx = LaserBeamFx.Make(transform);
            fx.Begin();
            if (hum == null) hum = GlorifiedBody.Audio.Sfx.Loop(HumSfx, gameObject, HumVolume);
            if (hum != null) { hum.Stop(); SetHum(0f); }
            humOutFrom = -1f;
            if (sizzleHost == null)
            {
                sizzleHost = new GameObject("LaserBurnSound");
                sizzleHost.transform.SetParent(transform, false);
            }
            if (sizzle == null) sizzle = GlorifiedBody.Audio.Sfx.Loop(BurnSfx, sizzleHost, 0.7f);
            else sizzle.Play();
            // As a shot: the others hear it, and he may call it (SoldierBrain does this for a shot, from OnFired).
            EnemyAlert.Raise(transform.position, 25f, "laser");
            BarkVoice.Of(gameObject)?.SayNow(BarkSituation.Fires, 6f, 0.5f);
            RunTelemetry.Event("laser_stream", $"{id}:start");
            // Her dome may rise in this same frame (the key held, a press in its buffer), before the first hit.
            Measure();
            // The power-up at the muzzle, then the hum (with no power-up clip, the hum at once).
            bool powerUp = GlorifiedBody.Audio.Sfx.Has(StartSfx) && GlorifiedBody.Audio.Sfx.Play(StartSfx, Origin, StartVolume, 0f) != null;
            humFrom = Time.time + (powerUp ? HumInAt : 0f);
            StartsPlayed += powerUp ? 1 : 0;
            GameObject her = GameObject.FindWithTag("Player");
            if (her != null && Threatens) her.GetComponent<LaserDeflect>()?.OnStreamStart(this);
            Step(0f);
        }

        /// <summary>The stream ends (its 5 s, a stagger, a lift, the death, a person on the line).</summary>
        public void Stop()
        {
            if (!Running) return;
            Running = false;
            lastLength = Time.time - startedAt;
            live.Remove(this);
            if (fx != null) fx.End();
            humOutFrom = Time.time; // the hum fades out (Hum), no hard stop
            humFrom = -1f;
            if (sizzle != null) sizzle.Stop();
            RunTelemetry.Event("laser_stream", $"{killerId}:end {lastLength:0.00}s");
        }

        private void OnDisable()
        {
            Stop();
            if (hum != null) hum.Stop(); // no frame left to fade in
        }

        /// <summary>The power-up clips played (tests).</summary>
        public int StartsPlayed { get; private set; }
        /// <summary>The hum's level now, 0 to 1 of HumVolume (tests).</summary>
        public float HumLevel => humLevel;
        public bool HumPlaying => hum != null && hum.isPlaying;

        // The hum's fades: in from humFrom over HumInSeconds, out from humOutFrom over HumOutSeconds.
        private void Hum()
        {
            if (hum == null) return;
            float level = humLevel;
            if (humOutFrom >= 0f)
            {
                level = Mathf.Min(level, Mathf.Clamp01(1f - (Time.time - humOutFrom) / HumOutSeconds));
                if (level <= 0f) { hum.Stop(); humOutFrom = -1f; }
            }
            else if (humFrom >= 0f && Time.time >= humFrom)
            {
                if (!hum.isPlaying) hum.Play();
                level = HumInSeconds > 0f ? Mathf.Clamp01((Time.time - humFrom) / HumInSeconds) : 1f;
            }
            if (!Mathf.Approximately(level, humLevel)) SetHum(level);
        }

        private void SetHum(float level)
        {
            humLevel = level;
            GlorifiedBody.Audio.ChannelSource bound = null;
            foreach (GlorifiedBody.Audio.ChannelSource c in hum.GetComponents<GlorifiedBody.Audio.ChannelSource>())
                if (c.Source == hum) bound = c;
            if (bound != null) bound.Set(hum, bound.Channel, HumVolume * level);
            else hum.volume = HumVolume * level;
        }

        private void Update()
        {
            Hum();
            if (!Running)
            {
                // The last line thins out (LaserBeamFx.FadeSeconds), then hides.
                if (fx != null && fx.Ending && !faded)
                {
                    fx.Clear();
                    fx.Muzzle(Origin, Direction);
                    fx.Draw(0, beam, false, -Direction, false);
                    faded = !fx.Commit();
                }
                return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (Time.time - startedAt >= Seconds) { Stop(); return; }
            Step(dt);
        }

        // The muzzle and the line of this frame, with no dome: is she near it?
        private void Measure()
        {
            Origin = gun != null ? gun.Muzzle : transform.position + Vector3.up * Body.MuzzleHeight;
            Vector3 to = end - Origin;
            Direction = to.sqrMagnitude > 0.0001f ? to.normalized : transform.forward;
            float world = WorldCast(Origin, Direction, Range, out _, true);
            Threatens = false;
            GameObject her = GameObject.FindWithTag("Player");
            if (her == null) return;
            Vector3 chest = her.transform.position + Vector3.up * Body.ChestHeight;
            Vector3 near = LaserFire.ClosestOnLine(chest, Origin, Origin + Direction * world);
            Threatens = Vector3.Distance(near, chest) <= PsychicPowers.CatchRadius;
        }

        private void Step(float dt)
        {
            if (stepFrame == Time.frameCount) return;
            stepFrame = Time.frameCount;
            // The end follows what the gun hunts, at TrackSpeed.
            if (target != null)
            {
                Health h = target.GetComponentInChildren<Health>();
                if (h == null || !h.IsDead) end = Vector3.MoveTowards(end, target.position + Vector3.up * Body.ChestHeight, TrackSpeed * dt);
            }
            Measure();
            tickTimer += dt;
            bool tick = tickTimer >= TickSeconds;
            if (tick) tickTimer -= TickSeconds;

            GameObject herObject = GameObject.FindWithTag("Player");
            Transform her = herObject != null ? herObject.transform : null;
            // TryGetComponent (round 549): a GetComponent that finds nothing makes an error string in the editor, every frame of a stream.
            LaserDeflect dome = null;
            CharacterController herBody = null;
            if (her != null) { her.TryGetComponent(out dome); her.TryGetComponent(out herBody); }

            float worldDistance = WorldCast(Origin, Direction, Range, out RaycastHit worldHit, false);
            float herDistance = herBody != null && herBody.enabled ? HerDistance(herBody, Origin, Direction, worldDistance) : float.PositiveInfinity;
            float length = Mathf.Min(worldDistance, herDistance);
            float domeDistance = 0f;
            Vector3 contact = Vector3.zero;
            bool bent = dome != null && dome.Catches(Origin, Direction, length, out domeDistance, out contact);
            if (bent) length = domeDistance;
            EndPoint = Origin + Direction * length;
            if (gun != null) gun.SetStreamAim(Origin + Direction * Mathf.Min(length, 12f)); // the rifle follows its stream

            fx.Clear();
            fx.Muzzle(Origin, Direction);
            beam[0] = Origin;
            beam[1] = EndPoint;
            Hit hit;
            Vector3 normal = -Direction;
            if (bent)
            {
                hit = Hit.Dome;
                fx.Draw(0, beam, false, normal, false);
                if (dome.Bending(dt, contact)) Strands(dome, contact, her, tick, dt);
                else bent = false; // out of MK: it broke this frame, the next frame reaches her
            }
            else if (herDistance <= worldDistance && herBody != null)
            {
                hit = Hit.Her;
                fx.Draw(0, beam, false, normal, false);
                if (tick) OnHer(herObject, EndPoint);
                HerSparks(EndPoint, normal);
            }
            else if (worldDistance < Range && worldHit.collider != null)
            {
                hit = OnThing(worldHit, tick);
                normal = worldHit.normal;
                fx.Draw(0, beam, hit == Hit.Room || hit == Hit.Shield, normal, false);
            }
            else
            {
                hit = Hit.None;
                fx.Draw(0, beam, false, normal, false);
            }
            LastHit = hit;
            if (sizzleHost != null) sizzleHost.transform.position = EndPoint;
            if (tick)
            {
                float floorY = gun != null ? gun.transform.position.y : transform.position.y;
                LaserFire.Heat(Origin, EndPoint, floorY, TickSeconds, transform, null);
            }
            fx.Commit();
        }

        // ── What the line meets ─────────────────────────────────────

        // The first thing on the line that is not the shooter or her (her body is found by HerDistance). Range when none.
        private float WorldCast(Vector3 from, Vector3 dir, float range, out RaycastHit first, bool roomOnly)
        {
            first = default;
            int mask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player");
            RaycastHit[] hits = Physics.RaycastAll(from, dir, range, mask, QueryTriggerInteraction.Ignore);
            float best = range;
            foreach (RaycastHit h in hits)
            {
                if (h.distance >= best || h.collider == null) continue;
                if (h.transform.IsChildOf(transform)) continue;
                if (h.transform.CompareTag("Player") || (h.transform.root != null && h.transform.root.CompareTag("Player"))) continue;
                if (roomOnly && h.transform.GetComponentInParent<Health>() != null) continue;
                best = h.distance;
                first = h;
            }
            return best;
        }

        // Her capsule (the CharacterController) on the line: the distance to it, or infinity.
        private static float HerDistance(CharacterController body, Vector3 from, Vector3 dir, float range)
        {
            Transform t = body.transform;
            Vector3 centre = t.TransformPoint(body.center);
            float half = Mathf.Max(0f, body.height * 0.5f - body.radius);
            Vector3 a = centre + Vector3.up * half, b = centre - Vector3.up * half;
            float gap = SegmentGap(from, from + dir * range, a, b, out float along);
            float reach = body.radius + BeamRadius;
            if (gap > reach) return float.PositiveInfinity;
            // Back from the nearest point to the skin.
            return Mathf.Max(0f, along * range - Mathf.Sqrt(Mathf.Max(0f, reach * reach - gap * gap)));
        }

        // The least distance between two segments, and where it is on the first (0 to 1).
        private static float SegmentGap(Vector3 p0, Vector3 p1, Vector3 q0, Vector3 q1, out float s)
        {
            Vector3 d1 = p1 - p0, d2 = q1 - q0, r = p0 - q0;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float t;
            if (a <= 1e-6f) { s = 0f; t = e > 1e-6f ? Mathf.Clamp01(f / e) : 0f; }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-6f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                    s = denom != 0f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return Vector3.Distance(p0 + d1 * s, q0 + d2 * t);
        }

        private void OnHer(GameObject her, Vector3 point)
        {
            Health health = her.GetComponentInChildren<Health>() ?? her.GetComponentInParent<Health>();
            // An invulnerable Lucy (a dodge, the second wind) takes no hit, as with a bullet.
            if (health == null || health.IsDead || health.IsInvulnerable) return;
            DeathMenuUI.SetKiller(killerId, gameObject);
            float damage = DamagePerSecond * TickSeconds;
            health.TakeDamage(GlorifiedBody.Systems.DifficultyManager.EnemyDamage(damage));
            HitEventBus.Raise(new HitInfo
            {
                Attacker = gameObject,
                Victim = health.gameObject,
                HitTransform = her.transform,
                HitPoint = point,
                HitNormal = -Direction,
                DamageAmount = damage,
                DamageType = DamageType.EnemyLaser,
                WasFatal = health.IsDead
            });
            if (!health.IsDead) BurningStatus.Ignite(health.gameObject, gameObject, HerBurnPerSecond, HerBurnSeconds);
            if (FirstHitDelay < 0f) FirstHitDelay = Time.time - startedAt;
            HitsOnHer++;
            DamageOnHer += damage;
            RunTelemetry.Event("player_hit", $"{killerId}:laser:{damage:0.0}");
        }

        private float nextHerSpark;

        private void HerSparks(Vector3 point, Vector3 normal)
        {
            if (Time.time < nextHerSpark) return;
            nextHerSpark = Time.time + 0.05f;
            GlorifiedBody.Spectacle.SpectacleRig rig = GlorifiedBody.Spectacle.SpectacleRig.Get();
            for (int i = 0; i < 2; i++)
                GlorifiedBody.Spectacle.SpectacleRig.Emit(rig.Spark, point, Vector3.Slerp(normal, Random.onUnitSphere, 0.5f).normalized * Random.Range(2f, 5f),
                    Random.Range(0.01f, 0.02f), Random.Range(0.2f, 0.45f), new Color(1f, 0.6f, 0.3f, 1f));
        }

        private Hit OnThing(RaycastHit h, bool tick)
        {
            FloorShield shield = h.transform.GetComponentInParent<FloorShield>();
            if (shield != null)
            {
                if (tick) shield.Absorb(DamagePerSecond * TickSeconds, h.point, Direction);
                return Hit.Shield;
            }
            TelekinesisLift floater = h.transform.GetComponentInParent<TelekinesisLift>();
            if (floater != null && floater.CanLaunch) floater.Release(gameObject); // as a bullet: it drops, unhurt
            Health figure = h.transform.GetComponentInParent<Health>();
            if (figure != null) return Hit.Figure; // the rule of the enemy bullets: no other figure is hurt
            if (tick) Breakables.HitCollider(h.collider, DamagePerSecond * TickSeconds, DamageType.PsychicFire, h.point, Direction);
            return Hit.Room;
        }

        // ── The strands of the dome ─────────────────────────────────

        private void Strands(LaserDeflect dome, Vector3 contact, Transform her, bool tick, float dt)
        {
            FramesBent++;
            dome.Bend(contact, arcA, arcB, out Vector3 outA, out Vector3 outB);
            LastStrandOutA = outA;
            LastStrandOutB = outB;
            Vector3 toShooter = (Origin - contact).normalized;
            WorstStrandToShooter = Mathf.Max(FramesBent == 1 ? -1f : WorstStrandToShooter, Vector3.Dot(outA, toShooter), Vector3.Dot(outB, toShooter));
            Strand(1, arcA, outA, her, tick);
            Strand(2, arcB, outB, her, tick);
        }

        private void Strand(int index, List<Vector3> arc, Vector3 way, Transform her, bool tick)
        {
            Vector3 from = arc[arc.Count - 1];
            int mask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player");
            RaycastHit[] hits = Physics.RaycastAll(from, way, StrandRange, mask, QueryTriggerInteraction.Ignore);
            float best = StrandRange;
            RaycastHit first = default;
            bool found = false;
            foreach (RaycastHit h in hits)
            {
                if (h.distance >= best || h.collider == null) continue;
                if (her != null && h.transform.IsChildOf(her)) continue; // hers: it never strikes her
                best = h.distance;
                first = h;
                found = true;
            }
            Vector3 endAt = from + way * best;
            strand.Clear();
            strand.AddRange(arc);
            strand.Add(endAt);
            bool surface = false;
            Vector3 normal = -way;
            if (found)
            {
                if (first.transform.IsChildOf(transform)) StrandHitsOnShooter++;
                surface = StrandOn(first, way, her, tick);
                normal = first.normal;
            }
            fx.Draw(index, strand, surface, normal, true);
            if (tick)
            {
                float floorY = her != null ? her.position.y : from.y - 1.2f;
                LaserFire.Heat(from, endAt, floorY, TickSeconds, her, transform);
            }
        }

        // A strand on a thing: true when it is the room (the scorch and the sparks).
        private bool StrandOn(RaycastHit h, Vector3 way, Transform her, bool tick)
        {
            GameObject lucy = her != null ? her.gameObject : null;
            TelekinesisLift floater = h.transform.GetComponentInParent<TelekinesisLift>();
            if (floater != null && floater.CanLaunch) floater.Release(lucy);
            IFrontGuard guard = h.transform.GetComponentInParent<IFrontGuard>();
            if (guard != null && guard.Blocks(h.point - way * 2f))
            {
                if (tick) guard.Blocked(h.point, "laser_strand");
                return true;
            }
            Health figure = h.transform.GetComponentInParent<Health>();
            if (figure != null)
            {
                if (tick && !figure.IsDead)
                {
                    float damage = StrandDamagePerSecond * TickSeconds;
                    figure.TakeDamage(damage);
                    HitEventBus.Raise(new HitInfo
                    {
                        Attacker = lucy,
                        Victim = figure.gameObject,
                        HitCollider = h.collider,
                        HitTransform = h.transform,
                        HitPoint = h.point,
                        HitNormal = h.normal,
                        DamageAmount = damage,
                        DamageType = DamageType.PsychicFire,
                        WasFatal = figure.IsDead
                    });
                    if (!figure.IsDead) BurningStatus.Ignite(figure.gameObject, lucy, HerBurnPerSecond * 2f, 4f);
                    StrandHitsOnFigures++;
                    RunTelemetry.Event("laser_strand_hit", $"{figure.name}:{damage:0.0}");
                }
                return false;
            }
            if (tick) Breakables.HitCollider(h.collider, StrandDamagePerSecond * TickSeconds, DamageType.PsychicFire, h.point, way);
            return true;
        }

        private void OnDestroy()
        {
            live.Remove(this);
            if (sizzleHost != null) Destroy(sizzleHost);
        }
    }
}
