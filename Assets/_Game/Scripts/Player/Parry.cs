using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Characters;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// The parry (Bruno, 2026-12-02): the defend key with any power selected. A press that comes at most Window seconds before a
    /// hit is a parry, and a parry costs no MK. A bullet, a rocket or a grenade goes back to its shooter (their Return, as the
    /// catch of mk_orzabal). A laser stream bends on her dome for the whole stream (LaserDeflect.RaiseParried): the strands go
    /// where the paid deflect sends them, never back to the shooter (round 407).
    ///
    /// A miss (nothing comes inside the window) is the defend action of the selected power, at its own MK cost: with mk_orzabal
    /// that is the catch and the paid dome, as before. So the defence is always there, and the parry rewards the timing. After a
    /// miss the parry stays shut for MissLockout seconds, and each press in that time shuts it again: a mashed key does not parry.
    ///
    /// The time of a hit: for a bullet and a rocket, the time to the point of its line nearest her body (it must pass within
    /// Reach of her axis, between her feet and her head). For a grenade, the time to its landing, on a spot inside its burst of
    /// her. For a laser, the time to the end of the gun's circle (DummyShooter.SecondsToFire). A parried projectile turns back
    /// when it comes inside PsychicPowers.CatchRadius of her chest (the place of the catch), or two frames before the hit.
    /// PsychicPowers calls Press on the defend press and Tick each frame. Numbers PROPOSED.
    /// </summary>
    public sealed class Parry : MonoBehaviour
    {
        public const float Window = 0.15f;      // s before the hit
        public const float MissLockout = 0.35f; // s with no parry after a miss
        public const float Reach = 0.8f;        // m from her axis: a line that passes farther does not threaten her
        public const float LaserSlack = 0.1f;   // s: the stream may start a few frames late (a slow frame)

        private readonly List<Component> pending = new List<Component>();
        private DummyShooter laserGun;
        private float laserUntil = -10f, lockedUntil = -10f;
        private PsychicPowers powers;

        /// <summary>Parries that worked, and presses that missed (the tests and the bots).</summary>
        public int Parries { get; private set; }
        public int Misses { get; private set; }
        /// <summary>The parry is shut after a miss.</summary>
        public bool Locked => Time.time < lockedUntil;
        /// <summary>A press waits for a laser stream to start.</summary>
        public bool LaserPending => laserGun != null && Time.time <= laserUntil;

        public static Parry Of(GameObject her) => her.GetComponent<Parry>() ?? her.AddComponent<Parry>();

        private void Awake() => powers = GetComponent<PsychicPowers>();

        private Vector3 Feet => transform.position;
        private Vector3 Chest => transform.position + Vector3.up * Body.ChestHeight;

        /// <summary>
        /// The defend press. True: a parry (the press does nothing else). False: a miss, and the caller does the defend action
        /// of the selected power.
        /// </summary>
        public bool Press()
        {
            float now = Time.time;
            if (now < lockedUntil)
            {
                Miss("locked");
                return false;
            }
            bool any = false;
            foreach (EnemyProjectile b in FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None))
                if (b != null && b.Catchable && !pending.Contains(b) && TimeToHit(b.transform.position, b.Velocity) <= Window) { pending.Add(b); any = true; }
            foreach (EnemyRocket r in FindObjectsByType<EnemyRocket>(FindObjectsSortMode.None))
                if (r != null && r.Catchable && !pending.Contains(r) && TimeToHit(r.transform.position, r.Velocity) <= Window) { pending.Add(r); any = true; }
            foreach (EnemyGrenade g in FindObjectsByType<EnemyGrenade>(FindObjectsSortMode.None))
                if (g != null && g.Catchable && !pending.Contains(g) && GrenadeTime(g) <= Window) { pending.Add(g); any = true; }
            foreach (DummyShooter gun in FindObjectsByType<DummyShooter>(FindObjectsSortMode.None))
            {
                if (gun == null || gun.CurrentAttack != DummyShooter.Attack.Stream || !gun.AimsAtHer) continue;
                float t = gun.SecondsToFire;
                if (t > Window) continue;
                laserGun = gun;
                laserUntil = now + t + LaserSlack;
                any = true;
            }
            if (!any)
            {
                Miss("none");
                return false;
            }
            RunTelemetry.Event("parry_press", $"{pending.Count} projectiles, laser {(LaserPending ? laserGun.name : "none")}");
            Tick(); // one already inside the radius turns back in this frame
            return true;
        }

        private void Miss(string why)
        {
            lockedUntil = Time.time + MissLockout;
            Misses++;
            RunTelemetry.Event("parry_miss", why);
        }

        /// <summary>Each frame: a parried projectile near her turns back.</summary>
        public void Tick()
        {
            float dt = Mathf.Max(Time.deltaTime, 1f / 120f);
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                Component c = pending[i];
                if (c == null || !c.gameObject.activeInHierarchy) { pending.RemoveAt(i); continue; }
                string result = null;
                bool gone = false;
                float distance = Vector3.Distance(Chest, c.transform.position);
                switch (c)
                {
                    case EnemyProjectile b:
                        if (!b.Catchable) { gone = true; break; }
                        if (distance <= PsychicPowers.CatchRadius || TimeToHit(b.transform.position, b.Velocity) <= 2f * dt) { b.Return(gameObject); result = "parry"; }
                        break;
                    case EnemyRocket r:
                        if (!r.Catchable) { gone = true; break; }
                        if (distance <= PsychicPowers.CatchRadius || TimeToHit(r.transform.position, r.Velocity) <= 2f * dt) { r.Return(gameObject); result = "parry_rocket"; }
                        break;
                    case EnemyGrenade g:
                        if (!g.Catchable) { gone = true; break; }
                        if (distance <= PsychicPowers.CatchRadius || g.SecondsToLand <= 2f * dt) { g.Return(gameObject); result = "parry_grenade"; }
                        break;
                    default:
                        gone = true;
                        break;
                }
                if (result == null && !gone) continue;
                pending.RemoveAt(i);
                if (result == null) continue;
                Parries++;
                RunTelemetry.Event("parry", result);
                if (powers != null) powers.ReportDeflect(result);
            }
            if (laserGun != null && Time.time > laserUntil) laserGun = null;
        }

        /// <summary>The stream starts (LaserDeflect.OnStreamStart): true when a press waits for it. The press is used up.</summary>
        public bool TakeLaser(LaserStream stream)
        {
            if (!LaserPending || stream == null || stream.gameObject != laserGun.gameObject) return false;
            laserGun = null;
            Parries++;
            RunTelemetry.Event("parry", "parry_laser");
            return true;
        }

        /// <summary>The seconds until a straight shot from this point at this velocity meets her body, or infinity for a miss.</summary>
        public float TimeToHit(Vector3 from, Vector3 velocity)
        {
            Vector3 flatV = new Vector3(velocity.x, 0f, velocity.z);
            Vector3 flatRel = new Vector3(Feet.x - from.x, 0f, Feet.z - from.z);
            float v2 = flatV.sqrMagnitude;
            if (v2 < 0.0001f) return float.PositiveInfinity;
            float t = Vector3.Dot(flatRel, flatV) / v2;
            if (t < 0f) return float.PositiveInfinity; // it moves away from her
            Vector3 at = from + velocity * t;
            Vector3 miss = new Vector3(at.x - Feet.x, 0f, at.z - Feet.z);
            if (miss.magnitude > Reach) return float.PositiveInfinity;
            float height = at.y - Feet.y;
            if (height < -0.2f || height > 2f) return float.PositiveInfinity;
            return t;
        }

        private float GrenadeTime(EnemyGrenade g)
        {
            Vector3 d = g.Target - Feet;
            d.y = 0f;
            return d.magnitude <= g.Radius + 0.5f ? g.SecondsToLand : float.PositiveInfinity;
        }

        private void OnDisable()
        {
            pending.Clear();
            laserGun = null;
        }
    }
}
