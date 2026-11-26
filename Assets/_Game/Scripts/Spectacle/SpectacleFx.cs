using System;
using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Combat;
using GlorifiedBody.Destruction;

namespace GlorifiedBody.Spectacle
{
    /// <summary>
    /// THE COMBAT SPECTACLE (T64, Bruno 2026-11-25: "more over the top ... all four to give a more spectacular result; look
    /// up the matrix and f.e.a.r for more references"; the research: ~/MEGA/glorified/research/gunfight_spectacle_matrix_fear.md).
    /// The entry points the game calls:
    /// - Muzzle: a large star for one or two frames (a random turn), jets along the barrel, side petals, sparks, a strong
    ///   short light, a heavy smoke puff that hangs, and one puff of room haze (item 2 and 4).
    /// - RoomHit: a bullet on the room. A fast puff and a slow dust cloud, 3 to 8 chips that bounce, sparks on metal,
    ///   splinters on wood, a pock that stays, and the plaster tears of WallDamage (item 1).
    /// - BreakBurst: a breakable goes: splinters (wood), sparks and bent plates (metal), chunks (plastic), glints (glass),
    ///   a dust cloud (plaster) (item 1 and 1.1).
    /// - Explosion: the walls near it tear, a big dust cloud, haze.
    /// - Heavy: the heavy gun report of a fire clip (item 2.1, tools/spectacle_sfx.sh), one clip for one shot.
    /// Enabled false gives the look before T64 (the bots shoot "now" and "new" in the same build). Numbers PROPOSED.
    /// </summary>
    public static class SpectacleFx
    {
        /// <summary>The whole pass. A bot sets it false for the "now" shots.</summary>
        public static bool Enabled = true;

        // ── Numbers, PROPOSED ──────────────────────────────────────
        public const float StarSize = 2.2f;         // m across, a pistol; a rifle 1.3 times, a launcher 1.6 times (round 2: 3 times pass 1)
        public const float FlashLight = 16f;        // the flash light's intensity, a pistol
        public const float FlashRange = 9f;         // m
        public const float FlashSeconds = 0.04f;    // one or two frames
        public const float SmokeLife = 7f;          // s, the muzzle puff hangs
        public const float HazeLife = 46f;          // s: a puff lives 34 to 53 s, so the haze is gone 40 to 60 s after the last shot (Bruno, round 2)

        // ── Counters for the tests ─────────────────────────────────
        public static int Flashes, SmokePuffs, HazePuffs, RoomHits, ChipsEmitted, SplintersEmitted, SparksEmitted, BreakBursts, Explosions, HeavyPlayed;
        public static string LastHeavy = "";
        public static event Action<Vector3> OnMuzzle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            Enabled = true;
            Flashes = SmokePuffs = HazePuffs = RoomHits = ChipsEmitted = SplintersEmitted = SparksEmitted = BreakBursts = Explosions = HeavyPlayed = 0;
            LastHeavy = "";
            OnMuzzle = null;
            System.Array.Clear(recentShots, 0, recentShots.Length);
            hazeCells.Clear();
            HazeCapped = 0;
            heavy.Clear();
        }

        private static readonly Color FlashColour = new Color(1f, 0.74f, 0.4f);
        private static readonly Color SmokeColour = new Color(0.8f, 0.8f, 0.82f, 0.6f);
        private static readonly Color HazeColour = new Color(0.75f, 0.75f, 0.77f, 0.28f); // round 2: the haze itself reads, not only the smoke // unlit: a dim grey, it never glows
        private static readonly Color ConcreteDust = new Color(0.95f, 0.93f, 0.88f, 0.82f);
        private static readonly Color WoodDust = new Color(0.55f, 0.45f, 0.34f, 0.55f);
        private static readonly Color MetalDust = new Color(0.45f, 0.45f, 0.48f, 0.45f);
        private static readonly Color SparkColour = new Color(1f, 0.78f, 0.42f, 1f);
        private static readonly Color GlintColour = new Color(0.82f, 0.92f, 1f, 1f);
        private static readonly Color Plaster = new Color(0.86f, 0.84f, 0.8f, 1f);
        private static readonly Color Core = new Color(0.55f, 0.54f, 0.52f, 1f);
        private static readonly Color Wood = new Color(0.62f, 0.48f, 0.32f, 1f);
        private static readonly Color WoodPale = new Color(0.82f, 0.7f, 0.52f, 1f);
        private static readonly Color Steel = new Color(0.55f, 0.57f, 0.6f, 1f);
        private static readonly Color PlasticDark = new Color(0.2f, 0.2f, 0.22f, 1f);

        private static float R(float a, float b) => UnityEngine.Random.Range(a, b);

        private static Vector3 Cone(Vector3 axis, float degrees)
        {
            Vector3 random = UnityEngine.Random.onUnitSphere;
            return Vector3.Slerp(axis, random, degrees / 180f).normalized;
        }

        // ── Muzzle (items 2 and 4) ──────────────────────────────────

        /// <summary>The flash and the smoke of one shot at the muzzle, along the barrel. Power: 1 a pistol, 1.3 a rifle, 1.8 a launcher.</summary>
        public static void Muzzle(Vector3 at, Vector3 dir, float power)
        {
            if (!Enabled) return;
            SpectacleRig rig = SpectacleRig.Get();
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
            Flashes++;
            float star = StarSize * power;
            // The star: one big, a hot small core over it, each at a random turn (the research: a random frame and rotation).
            SpectacleRig.Emit(rig.Star, at + dir * star * 0.25f, dir * 1.5f, star * R(0.85f, 1.15f), R(0.035f, 0.05f), Color.white, R(0f, 360f));
            SpectacleRig.Emit(rig.Star, at + dir * star * 0.12f, dir, star * 0.45f, 0.03f, new Color(1f, 0.95f, 0.85f, 1f), R(0f, 360f));
            // The flame: a long tongue along the barrel (2.4 m for a pistol) and four side petals (0.9 m), one or two frames.
            float tongue = 0.48f * power;
            SpectacleRig.Emit(rig.Flame, at + dir * tongue * 2.5f, dir * 0.5f, tongue, R(0.035f, 0.05f), Color.white);
            SpectacleRig.Emit(rig.Flame, at + dir * tongue * 1.6f, dir * 0.5f, tongue * 0.7f, 0.04f, new Color(1f, 0.95f, 0.85f, 1f));
            Vector3 across = Vector3.Cross(dir, Vector3.up);
            if (across.sqrMagnitude < 0.01f) across = Vector3.right;
            across.Normalize();
            Vector3 over = Vector3.Cross(across, dir);
            foreach (Vector3 petal in new[] { across, -across, over, -over })
            {
                Vector3 way = (petal + dir * 0.35f).normalized;
                SpectacleRig.Emit(rig.Flame, at + dir * 0.1f + way * tongue * 0.9f, way * 0.5f, tongue * 0.38f, R(0.03f, 0.045f), FlashColour);
            }
            // The jets along the barrel, and the side petals (the four-way flash of a rifle).
            int jets = Mathf.RoundToInt(9 * power);
            for (int i = 0; i < jets; i++)
                SpectacleRig.Emit(rig.Jet, at, Cone(dir, 7f) * R(22f, 44f) * power, R(0.06f, 0.12f) * power, R(0.025f, 0.045f), FlashColour);
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            side.Normalize();
            Vector3 up = Vector3.Cross(side, dir);
            foreach (Vector3 petal in new[] { side, -side, up, -up })
                SpectacleRig.Emit(rig.Jet, at + dir * 0.05f, (petal + dir * 0.6f).normalized * R(10f, 16f) * power, 0.08f * power, 0.03f, FlashColour);
            // Sparks of burnt powder.
            for (int i = 0; i < 5 + Mathf.RoundToInt(3 * power); i++)
                SpectacleRig.Emit(rig.Spark, at, Cone(dir, 22f) * R(6f, 14f), R(0.015f, 0.03f), R(0.12f, 0.35f), SparkColour);
            SparksEmitted += 5;
            // The light: strong, warm, one or two frames.
            rig.Flash(at + dir * 0.25f, FlashColour, FlashLight * power, FlashRange * Mathf.Sqrt(power), FlashSeconds);
            // The smoke: a heavy puff along the barrel that slows and hangs, and a column that rises from the muzzle.
            int puffs = Mathf.RoundToInt(8 * power);
            for (int i = 0; i < puffs; i++)
                SpectacleRig.Emit(rig.Smoke, at + dir * R(0.05f, 0.4f), dir * R(1.5f, 4f) + UnityEngine.Random.insideUnitSphere * 0.4f + Vector3.up * 0.15f,
                    R(0.28f, 0.48f) * power, R(SmokeLife * 0.55f, SmokeLife), SmokeColour, R(0f, 360f));
            SmokePuffs += puffs;
            Haze(at + dir * 0.6f + Vector3.up * 0.2f, 1.1f * power, 8);
            OnMuzzle?.Invoke(at);
        }

        /// <summary>The gun smoke that leaves the barrel after a shot (GunSmoke calls it each tenth of a second).</summary>
        public static void Wisp(Vector3 at, float strength)
        {
            if (!Enabled) return;
            SpectacleRig rig = SpectacleRig.Get();
            SpectacleRig.Emit(rig.Smoke, at, Vector3.up * R(0.15f, 0.35f) + UnityEngine.Random.insideUnitSphere * 0.05f, R(0.14f, 0.24f) * strength, R(3f, 5f),
                new Color(0.84f, 0.84f, 0.86f, 0.55f * Mathf.Clamp01(strength)), R(0f, 360f));
            SmokePuffs++;
        }

        /// <summary>One puff of the room haze: a big, faint cloud that drifts and fades over HazeLife (the research: 20 to 40 s).</summary>
        // The haze cap (Bruno, round 2: "a medium-haze that covers up parts of the screen yet it is thin enough to maintain
        // readability of the level, and eventually dissipates"): at most HazePerCell live puffs in each HazeCell cube of the
        // room, so a stack of puffs never sums past 1 - (1 - alpha) ^ HazePerCell = 0.48 in one cell (the floor, the doors and
        // the enemies read through it). A puff that finds its cell full goes to a free cell beside it: the haze spreads.
        public const float HazeCell = 2f;
        public const int HazePerCell = 2;
        private static readonly Dictionary<Vector3Int, List<float>> hazeCells = new Dictionary<Vector3Int, List<float>>();
        public static int HazeCapped { get; private set; }

        /// <summary>The summed opacity one cell can reach (the tests read it).</summary>
        public static float HazeCellOpacityCap => 1f - Mathf.Pow(1f - HazeColour.a, HazePerCell);

        private static bool HazeRoom(Vector3 p, float until)
        {
            var key = new Vector3Int(Mathf.FloorToInt(p.x / HazeCell), Mathf.FloorToInt(p.y / HazeCell), Mathf.FloorToInt(p.z / HazeCell));
            if (!hazeCells.TryGetValue(key, out List<float> live)) { live = new List<float>(HazePerCell); hazeCells[key] = live; }
            float now = Time.time;
            live.RemoveAll(t => t <= now);
            if (live.Count >= HazePerCell) return false;
            live.Add(until);
            return true;
        }

        /// <summary>The most live haze puffs in one cell now (the tests read it).</summary>
        public static int HazeCellMax()
        {
            int most = 0;
            float now = Time.time;
            foreach (List<float> live in hazeCells.Values) most = Mathf.Max(most, live.FindAll(t => t > now).Count);
            return most;
        }

        /// <summary>A new scene: the cells of the old haze are gone (SpectacleRig calls it when it builds).</summary>
        public static void ResetHaze() => hazeCells.Clear();

        public static void Haze(Vector3 at, float scale, int puffs = 2)
        {
            if (!Enabled) return;
            SpectacleRig rig = SpectacleRig.Get();
            // Wide, faint puffs at 1.5 to 2.2 m over the floor below the point, kept 1.2 m inside the walls, each drifting off at
            // 0.02 to 0.08 m/s.
            float floorY = Physics.Raycast(at + Vector3.up * 0.2f, Vector3.down, out RaycastHit floorHit, 6f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore) ? floorHit.point.y : at.y - 1.3f;
            for (int i = 0; i < puffs; i++)
            {
                float life = R(HazeLife * 0.74f, HazeLife * 1.15f);
                Vector3 p = Vector3.zero;
                bool placed = false;
                for (int tries = 0; tries < 4 && !placed; tries++)
                {
                    float spread = 2f + tries * 1.5f;
                    p = at + Vector3.Scale(UnityEngine.Random.insideUnitSphere, new Vector3(spread, 0f, spread));
                    p.y = floorY + R(1.0f, 2.2f); // the fight's volume, 1 to 2.5 m over the floor
                    // Inside the room: a puff behind a wall was hidden by it (round 2: the haze "went" at 15 s, still alive).
                    Vector3 from = new Vector3(at.x, p.y, at.z), way = p - from;
                    if (way.sqrMagnitude > 0.01f && Physics.Raycast(from, way.normalized, out RaycastHit wallHit, way.magnitude + 1.2f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
                        p = from + way.normalized * Mathf.Max(0f, wallHit.distance - 1.2f);
                    placed = HazeRoom(p, Time.time + life);
                }
                if (!placed) { HazeCapped++; continue; }
                // A slow drift (round 2: at 0.15 to 0.4 m/s the puffs went through the walls in 15 s and the haze left the frame).
                Vector2 drift = UnityEngine.Random.insideUnitCircle.normalized * R(0.02f, 0.08f);
                SpectacleRig.Emit(rig.Haze, p, new Vector3(drift.x, R(-0.005f, 0.01f), drift.y), R(3f, 4f) * Mathf.Min(1.15f, Mathf.Sqrt(scale)),
                    life, HazeColour, R(0f, 360f));
                HazePuffs++;
            }
        }

        // ── Room hits (item 1) ──────────────────────────────────────

        /// <summary>
        /// A bullet on the room (EnemyProjectile.HitRoom). onBreakable: an intact breakable took it (it chips itself and gets no
        /// pock). Returns the tear stage of the cell (-1: no wall damage).
        /// </summary>
        public static int RoomHit(Vector3 point, Vector3 normal, Collider struck, SurfaceKind surface, bool onBreakable)
        {
            if (!Enabled) return -1;
            RoomHits++;
            normal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
            switch (surface)
            {
                case SurfaceKind.Metal:
                    Sparks(point, normal, 22);
                    Debris(point, normal, MetalDust, 3, 0.6f);
                    break;
                case SurfaceKind.Wood:
                    Splinters(point, normal, 8, 0.12f);
                    Debris(point, normal, WoodDust, 5, 0.8f);
                    break;
                case SurfaceKind.Glass:
                    Glints(point, normal, 16);
                    break;
                case SurfaceKind.Soft:
                    Debris(point, normal, new Color(0.7f, 0.68f, 0.64f, 0.45f), 4, 0.6f);
                    break;
                default:
                    Debris(point, normal, ConcreteDust, 9, 1f);
                    Chips(point, normal, UnityEngine.Random.Range(3, 9), Plaster, Core);
                    break;
            }
            Haze(point + normal * 0.6f, 0.8f);
            if (onBreakable) return -1;
            return WallDamage.Hit(struck, point, normal, 1, surface != SurfaceKind.Glass && surface != SurfaceKind.Soft);
        }

        /// <summary>The fast puff along the normal and the slow cloud that hangs (the research: both at each hit).</summary>
        public static void Debris(Vector3 point, Vector3 normal, Color colour, int count, float scale)
        {
            SpectacleRig rig = SpectacleRig.Get();
            for (int i = 0; i < count; i++)
                SpectacleRig.Emit(rig.Dust, point + normal * 0.04f, Cone(normal, 35f) * R(2f, 5.5f) * scale, R(0.18f, 0.4f) * scale, R(0.5f, 1f), new Color(colour.r, colour.g, colour.b, colour.a * 0.75f), R(0f, 360f));
            int slow = Mathf.Max(2, count / 3);
            for (int i = 0; i < slow; i++)
                SpectacleRig.Emit(rig.Dust, point + normal * R(0.1f, 0.4f) + UnityEngine.Random.insideUnitSphere * 0.2f, Cone(normal, 70f) * R(0.3f, 0.9f), R(0.7f, 1.4f) * scale, R(3f, 6f),
                    new Color(colour.r, colour.g, colour.b, colour.a * 0.5f), R(0f, 360f));
        }

        public static void Chips(Vector3 point, Vector3 normal, int count, Color outside, Color inside)
        {
            SpectacleRig rig = SpectacleRig.Get();
            for (int i = 0; i < count; i++)
            {
                float s = R(0.025f, 0.075f);
                SpectacleRig.Emit3D(rig.Chip, point + normal * 0.03f, Cone(normal, 50f) * R(2.5f, 7f), new Vector3(s, s * R(0.4f, 0.9f), s * R(0.6f, 1.1f)), R(5f, 8f),
                    i % 3 == 0 ? inside : outside);
            }
            ChipsEmitted += count;
        }

        public static void Splinters(Vector3 point, Vector3 normal, int count, float length)
        {
            SpectacleRig rig = SpectacleRig.Get();
            for (int i = 0; i < count; i++)
            {
                float l = length * R(0.5f, 1.6f);
                SpectacleRig.Emit3D(rig.Splinter, point + normal * 0.03f, Cone(normal, 55f) * R(2.5f, 7.5f) + Vector3.up, new Vector3(l * 0.09f, l * 0.05f, l), R(5f, 8f),
                    i % 2 == 0 ? Wood : WoodPale);
            }
            SplintersEmitted += count;
        }

        public static void Sparks(Vector3 point, Vector3 normal, int count)
        {
            SpectacleRig rig = SpectacleRig.Get();
            for (int i = 0; i < count; i++)
                SpectacleRig.Emit(rig.Spark, point + normal * 0.02f, Cone(normal, 60f) * R(3f, 11f), R(0.012f, 0.03f), R(0.25f, 0.8f), SparkColour);
            SparksEmitted += count;
            rig.Flash(point + normal * 0.2f, SparkColour, 4f, 3f, 0.05f);
        }

        public static void Glints(Vector3 point, Vector3 normal, int count)
        {
            SpectacleRig rig = SpectacleRig.Get();
            for (int i = 0; i < count; i++)
                SpectacleRig.Emit(rig.Spark, point + normal * 0.02f, Cone(normal, 70f) * R(1.5f, 5f), R(0.02f, 0.04f), R(0.4f, 0.9f), GlintColour);
            SparksEmitted += count;
        }

        // ── Breaks (items 1 and 1.1) ────────────────────────────────

        /// <summary>A breakable goes (DestructionFx.Break): the debris of its kind on top of its cut pieces.</summary>
        public static void BreakBurst(Breakable.Kind kind, Vector3 centre, float size)
        {
            if (!Enabled) return;
            BreakBursts++;
            float s = Mathf.Clamp(size, 0.4f, 2.5f);
            switch (kind)
            {
                case Breakable.Kind.Wood:
                    Splinters(centre, Vector3.up, Mathf.RoundToInt(14 * s), 0.22f * s);
                    Debris(centre, Vector3.up, WoodDust, Mathf.RoundToInt(10 * s), 1.2f * s);
                    break;
                case Breakable.Kind.Metal:
                    Sparks(centre, Vector3.up, Mathf.RoundToInt(30 * s));
                    Chips(centre, Vector3.up, Mathf.RoundToInt(6 * s), Steel, PlasticDark);
                    Debris(centre, Vector3.up, MetalDust, 5, s);
                    break;
                case Breakable.Kind.Glass:
                    Glints(centre, Vector3.up, Mathf.RoundToInt(40 * s));
                    break;
                case Breakable.Kind.Plastic:
                    Chips(centre, Vector3.up, Mathf.RoundToInt(12 * s), PlasticDark, new Color(0.75f, 0.75f, 0.72f, 1f));
                    Debris(centre, Vector3.up, new Color(0.6f, 0.6f, 0.6f, 0.4f), 5, s);
                    break;
                case Breakable.Kind.Plaster:
                    Chips(centre, Vector3.up, Mathf.RoundToInt(14 * s), Plaster, Core);
                    Debris(centre, Vector3.up, ConcreteDust, Mathf.RoundToInt(16 * s), 1.5f * s);
                    break;
            }
            Haze(centre, 1.2f * s);
        }

        /// <summary>A grenade or a rocket (ShotEffects.Explosion): the walls near it tear, a big dust cloud, haze.</summary>
        public static void Explosion(Vector3 point)
        {
            if (!Enabled) return;
            Explosions++;
            Debris(point + Vector3.up * 0.3f, Vector3.up, ConcreteDust, 24, 2.2f);
            Chips(point + Vector3.up * 0.2f, Vector3.up, 20, Plaster, Core);
            for (int i = 0; i < 4; i++) Haze(point + Vector3.up * 0.8f, 1.6f);
            WallDamage.Blast(point + Vector3.up * 0.8f, 3.5f, 5);
        }

        // ── The heavy report (item 2.1) ─────────────────────────────

        private static readonly Dictionary<string, AudioClip> heavy = new Dictionary<string, AudioClip>();

        /// <summary>The heavy copy of a fire clip (Resources/Spectacle/Heavy, the hall set in Heavy/Hall), or the clip itself.</summary>
        public static AudioClip Heavy(AudioClip clip, bool hall)
        {
            if (!Enabled || clip == null) return clip;
            string key = (hall ? "Hall/" : "") + clip.name;
            if (!heavy.TryGetValue(key, out AudioClip h))
            {
                h = Resources.Load<AudioClip>("Spectacle/Heavy/" + key);
                heavy[key] = h;
            }
            if (h == null) return clip;
            HeavyPlayed++;
            LastHeavy = "heavy/" + key;
            return h;
        }

        // ── The sum of several shots (Bruno: "make all shots a tad lower, they are clipping") ──
        public const float ShotGain = 0.75f;       // the heavy report's level on its source, PROPOSED
        /// <summary>The Invector RPG takes (ShotEffects.rocketFireClips, Bruno's pick 2026-11-25) peak at -0.2 dBFS: about -3 dBFS.</summary>
        public const float RocketGain = 0.72f;
        public const float OverlapWindow = 0.2f;   // s: a shot in this window after others is scaled 1 / (1 + n)
        private static readonly float[] recentShots = new float[8];
        private static int recentNext;
        public static float LastShotVolume { get; private set; } = 1f;

        /// <summary>
        /// The volume scale of the next gun report: ShotGain, divided by 1 + the shots of the last OverlapWindow. Three rifle
        /// shots in 0.16 s summed to +6.5 dBFS at full gain (tools: the offline sum); with this, under 0 dBFS at the full-volume
        /// distance. 1 when the pass is off.
        /// </summary>
        public static float ShotVolume()
        {
            if (!Enabled) return LastShotVolume = 1f;
            float now = Time.time;
            int n = 0;
            foreach (float t in recentShots) if (t > 0f && t <= now && now - t < OverlapWindow) n++;
            recentShots[recentNext] = now;
            recentNext = (recentNext + 1) % recentShots.Length;
            return LastShotVolume = ShotGain / (1f + n);
        }

        /// <summary>
        /// Mirrors EnemyProjectile.HitRoom for a bot or a test: a bullet from the point along the direction, on what it meets
        /// first (the damage, the impact, the spectacle). Returns the hit collider or null.
        /// </summary>
        public static Collider TestBullet(Vector3 from, Vector3 direction, float damage = 12f, float range = 30f)
        {
            if (!Physics.Raycast(from, direction.normalized, out RaycastHit hit, range, ~LayerMask.GetMask("Player", "Ignore Raycast", "Debris"), QueryTriggerInteraction.Ignore)) return null;
            SurfaceKind surface = Surfaces.Of(hit.collider);
            Breakable piece = hit.collider.GetComponentInParent<Breakable>();
            bool own = piece != null && !piece.IsBroken;
            Breakables.HitCollider(hit.collider, damage, DamageType.EnemyProjectile, hit.point, direction.normalized);
            GlorifiedBody.Enemy.ShotEffects.Impact(hit.point, hit.normal, surface, withSound: !own);
            RoomHit(hit.point, hit.normal, hit.collider, surface, own);
            return hit.collider;
        }
    }
}
