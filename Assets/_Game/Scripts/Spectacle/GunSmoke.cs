using UnityEngine;
using GlorifiedBody.Enemy;

namespace GlorifiedBody.Spectacle
{
    /// <summary>
    /// The spectacle of one gun (T64, items 2 and 4): EnemyGun calls Fired at each shot. The flash and the smoke at the
    /// muzzle (SpectacleFx.Muzzle), and the smoke that leaves the barrel after the shot (Bruno: "guns leaving over the top
    /// smoke"): a wisp each tenth of a second, WispSeconds long, more after a burst. Added to the gun on its first shot.
    /// (The report's full-volume distance stays as it is: the guns play at GameAudio.LoudMinDistance, 8 m, already.)
    /// </summary>
    public sealed class GunSmoke : MonoBehaviour
    {
        public const float WispSeconds = 4.5f;   // s after the last shot, PROPOSED
        public const float WispEvery = 0.05f;

        private Transform muzzle;
        private Vector3 lastAt;
        private float lastShot = -99f, nextWisp, heat;

        public int Shots { get; private set; }
        public static int Wisps { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Wisps = 0;

        /// <summary>The power of the weapon kind: the size of its flash and smoke (PROPOSED).</summary>
        public static float Power(DummyShooter shooter)
        {
            if (shooter == null) return 1f;
            if (shooter.CurrentAttack == DummyShooter.Attack.Rocket) return 1.9f;
            if (DummyShooter.IsLobbed(shooter.CurrentAttack)) return 1.6f;
            switch (shooter.WeaponKind)
            {
                case DummyShooter.Weapon.Rifle: return 1.3f;
                case DummyShooter.Weapon.Shotgun: return 1.6f;
                case DummyShooter.Weapon.ArmourGuns: return 1.15f;
                case DummyShooter.Weapon.GrenadeLauncher:
                case DummyShooter.Weapon.GasLauncher:
                case DummyShooter.Weapon.ArmourLaunchers: return 1.6f;
                default: return 1f;
            }
        }

        /// <summary>One shot of the gun (EnemyGun.OnFired).</summary>
        public static void Fired(Component gun, Transform muzzlePoint, Vector3 origin, Vector3 direction, AudioSource audio, DummyShooter shooter)
        {
            if (gun == null) return;
            GunSmoke smoke = gun.GetComponent<GunSmoke>();
            if (smoke == null) smoke = gun.gameObject.AddComponent<GunSmoke>();
            smoke.muzzle = muzzlePoint;
            smoke.Shot(origin, direction, Power(shooter));
        }

        private void Shot(Vector3 origin, Vector3 direction, float power)
        {
            if (!SpectacleFx.Enabled) return;
            Shots++;
            lastAt = origin;
            lastShot = Time.time;
            heat = Mathf.Min(3f, heat + 0.6f * power);
            SpectacleFx.Muzzle(origin, direction, power);
        }

        private void Update()
        {
            if (!SpectacleFx.Enabled || Time.time - lastShot > WispSeconds || Time.time < nextWisp) return;
            nextWisp = Time.time + WispEvery;
            float left = 1f - (Time.time - lastShot) / WispSeconds;
            heat = Mathf.Max(0f, heat - WispEvery * 0.4f);
            Vector3 at = muzzle != null ? muzzle.position : lastAt;
            SpectacleFx.Wisp(at, Mathf.Clamp(0.6f + heat * 0.5f, 0.6f, 2f) * left);
            Wisps++;
        }
    }
}
