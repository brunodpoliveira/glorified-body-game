using GlorifiedBody.Combat;
using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The sounds and the impact of an enemy shot (Bruno, 2026-10-23: "add the guns, bullets, effects (muzzle,
    /// smoke, impact), sounds of it"). An asset in Resources/Effects, made by the editor from the vendor's shooter
    /// sounds and impact prefabs. The muzzle flash and the smoke are the gun's own particles (EnemyGun).
    /// </summary>
    [CreateAssetMenu(menuName = "GlorifiedBody/Shot Effects")]
    public sealed class ShotEffects : ScriptableObject
    {
        public const string ResourcePath = "Effects/shot_effects";

        public AudioClip[] fireClips;
        public AudioClip aimClip;
        [Tooltip("Spawned where a bullet hits the room: the particles. Its own sources are removed (a gunshot).")]
        public GameObject impactPrefab;
        [Tooltip("The hit on the wall, one per impact. The fallback for a surface with no set.")]
        public AudioClip[] impactClips;
        [Tooltip("The particles and the sound per surface (Bruno, 2026-10-25: concrete must not ring like metal).")]
        public SurfaceImpact[] surfaces;
        [Min(0f)] public float impactScale = 1f;
        [Min(0.1f)] public float impactLifetime = 3f;
        public Color tracerColour = new Color(1f, 0.85f, 0.45f);

        [Header("The other weapons (Bruno, 2026-10-24)")]
        public AudioClip[] rifleFireClips;
        public AudioClip rifleAimClip;
        public AudioClip[] launcherFireClips;
        public AudioClip launcherAimClip;
        public AudioClip[] meleeSwingClips;
        public AudioClip[] meleeHitClips;
        [Tooltip("A power or a returned bullet on the front of a shield.")]
        public AudioClip[] blockClips;
        [Tooltip("The grenade burst: particles and its own sound.")]
        public GameObject explosionPrefab;
        public AudioClip explosionClip;
        [Min(0.1f)] public float explosionLifetime = 4f;

        [Header("Gas and rockets (Bruno, 2026-10-24)")]
        [Tooltip("The poison cloud: the vendor smoke particles, scripts removed. GasCloud tints it white.")]
        public GameObject gasPrefab;
        public AudioClip gasClip;
        public AudioClip[] rocketFireClips;
        [Tooltip("The vendor RPG's missile mesh, pointing along +z after rocketMeshRotation.")]
        public Mesh rocketMesh;
        public Material rocketMaterial;
        public Quaternion rocketMeshRotation = Quaternion.identity;
        [Min(0.01f)] public float rocketMeshScale = 1f;

        [Header("The hall set (T50, Weapons/Hall): in a big hard room (Room.IsHall: G18, G2)")]
        public AudioClip[] hallFireClips;
        public AudioClip[] hallRifleFireClips;
        public AudioClip[] hallLauncherFireClips;
        public AudioClip[] hallRocketFireClips;
        public AudioClip[] hallMeleeHitClips;
        public AudioClip hallExplosionClip;

        /// <summary>The hall clips when the point is in a hall room and the hall set has clips, else the normal clips.</summary>
        public static AudioClip[] ForRoom(AudioClip[] normal, AudioClip[] hall, Vector3 at) =>
            hall != null && hall.Length > 0 && GlorifiedBody.Rooms.Room.InHall(at) ? hall : normal;

        /// <summary>The last set the guns picked was the hall set (the tests).</summary>
        public static bool LastWasHall { get; set; }

        private static ShotEffects cached;
        private static bool loaded;

        public static ShotEffects Load()
        {
            if (!loaded)
            {
                cached = Resources.Load<ShotEffects>(ResourcePath);
                loaded = true;
            }
            return cached;
        }

        [System.Serializable]
        public struct SurfaceImpact
        {
            public SurfaceKind kind;
            [Tooltip("Invector's impact prefab for this surface; its own ricochet source is turned off.")]
            public GameObject prefab;
            public AudioClip[] clips;
        }

        /// <summary>The set for a surface, or false when the asset has none (the old single set then plays).</summary>
        public bool TryGetSurface(SurfaceKind kind, out SurfaceImpact set)
        {
            if (surfaces != null)
            {
                foreach (SurfaceImpact s in surfaces)
                {
                    if (s.kind == kind) { set = s; return true; }
                }
            }
            set = default;
            return false;
        }

        /// <summary>The surface of the last impact, for the tests and the telemetry.</summary>
        public static SurfaceKind LastSurface { get; private set; }
        public static AudioClip LastClip { get; private set; }
        public static int Impacts { get; private set; }

        /// <summary>The impact on a wall or the floor, facing out of the surface. A shield block plays its own sound.</summary>
        public static void Impact(Vector3 point, Vector3 normal, bool withSound = true)
        {
            Impact(point, normal, SurfaceKind.Concrete, withSound);
        }

        /// <summary>The impact on what the ray struck: the surface picks the particles and the sound.</summary>
        public static void Impact(Vector3 point, Vector3 normal, Collider struck, bool withSound = true)
        {
            Impact(point, normal, Surfaces.Of(struck), withSound);
        }

        public static void Impact(Vector3 point, Vector3 normal, SurfaceKind surface, bool withSound = true)
        {
            ShotEffects fx = Load();
            if (fx == null) return;
            bool hasSet = fx.TryGetSurface(surface, out SurfaceImpact set);
            GameObject prefab = hasSet && set.prefab != null ? set.prefab : fx.impactPrefab;
            AudioClip[] clips = hasSet && set.clips != null && set.clips.Length > 0 ? set.clips : fx.impactClips;
            LastSurface = surface;
            LastClip = null;
            Impacts++;
            if (prefab != null)
            {
                Quaternion facing = Quaternion.LookRotation(normal.sqrMagnitude > 0.001f ? normal : Vector3.up);
                ImpactPool.Take(prefab, point + normal * 0.02f, facing, fx.impactScale, fx.impactLifetime); // round 529: a pooled copy
            }
            if (withSound) LastClip = PlayAt(clips, point, 0.6f);
        }

        /// <summary>The loading screen (round 529): copies of the impact of each surface and of the explosion.</summary>
        public static void WarmImpacts()
        {
            ShotEffects fx = Load();
            if (fx == null) return;
            ImpactPool.Warm(fx.impactPrefab, 6);
            if (fx.surfaces != null) foreach (SurfaceImpact set in fx.surfaces) ImpactPool.Warm(set.prefab, 4);
            ImpactPool.Warm(fx.explosionPrefab, 2);
        }

        /// <summary>Only the sound of a surface hit (a chip on a breakable). False when the asset has no set for it.</summary>
        public static bool SurfaceSound(SurfaceKind surface, Vector3 point, float volume = 0.6f)
        {
            ShotEffects fx = Load();
            if (fx == null || !fx.TryGetSurface(surface, out SurfaceImpact set)) return false;
            LastSurface = surface;
            LastClip = PlayAt(set.clips, point, volume);
            return LastClip != null;
        }

        /// <summary>The grenade burst: the vendor explosion and a sound at the point.</summary>
        public static void Explosion(Vector3 point)
        {
            ShotEffects fx = Load();
            if (fx == null) return;
            if (fx.explosionPrefab != null)
            {
                ImpactPool.Take(fx.explosionPrefab, point + Vector3.up * 0.1f, Quaternion.identity, 1f, fx.explosionLifetime); // round 529: pooled
            }
            AudioClip boomClip = fx.hallExplosionClip != null && GlorifiedBody.Rooms.Room.InHall(point) ? fx.hallExplosionClip : fx.explosionClip;
            LastWasHall = boomClip != null && boomClip == fx.hallExplosionClip;
            if (boomClip != null) PlayAt(boomClip, point, 1f, GlorifiedBody.Audio.GameAudio.LoudMinDistance);
            GlorifiedBody.Spectacle.SpectacleFx.Explosion(point); // T64: the walls near it tear, a big dust cloud, haze
        }

        /// <summary>
        /// A vendor effect without its own sound: one sound for one event (Bruno, 2026-10-25). The copy is made
        /// under an inactive holder, so no source plays on awake before it is off. The sources are turned off, not
        /// removed: a vendor audio filter needs its source.
        /// </summary>
        public static GameObject SpawnSilent(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (holder == null)
            {
                holder = new GameObject("ShotEffects_Holder");
                holder.SetActive(false);
                holder.hideFlags = HideFlags.HideAndDontSave;
            }
            GameObject copy = Instantiate(prefab, position, rotation, holder.transform);
            foreach (AudioSource source in copy.GetComponentsInChildren<AudioSource>(true))
            {
                source.playOnAwake = false;
                source.enabled = false;
            }
            copy.transform.SetParent(parent, true);
            return copy;
        }
        private static GameObject holder;

        /// <summary>A random clip of the set at the point (a 3D one-shot).</summary>
        public static AudioClip PlayAt(AudioClip[] clips, Vector3 point, float volume = 1f)
        {
            if (clips == null || clips.Length == 0) return null;
            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip != null) PlayAt(clip, point, volume);
            return clip;
        }

        /// <summary>
        /// A 3D one-shot on the SFX channel (GameAudio). A missing clip is silent (a clone without the vendor clips).
        /// A loud sound (an explosion) gives GameAudio.LoudMinDistance.
        /// </summary>
        public static void PlayAt(AudioClip clip, Vector3 point, float volume, float minDistance = GlorifiedBody.Audio.GameAudio.MinDistance)
        {
            GlorifiedBody.Audio.GameAudio.PlayPooled(clip, point, GlorifiedBody.Audio.SoundChannel.Sfx, volume, minDistance: minDistance); // round 524: a pooled source
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            cached = null;
            loaded = false;
            holder = null;
            LastSurface = SurfaceKind.Concrete;
            LastClip = null;
            Impacts = 0;
        }
    }
}
