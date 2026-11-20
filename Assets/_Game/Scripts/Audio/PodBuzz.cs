using UnityEngine;
using GlorifiedBody.Enemy;

namespace GlorifiedBody.Audio
{
    /// <summary>
    /// The sound of the armour pod gun (T57, round 274 item 7: "a high electric buzz"). Bruno picked the one-shot take
    /// burst_1 (round 299): the loop take was "too strident and too electric", not a gun. One shot of about 1 s plays at
    /// the first round of the long burst (12 rounds in about 0.96 s), not one a round. If the burst outlasts the clip, the
    /// clip plays again. A shield, a stagger or a death that cuts the burst fades it out after a short tail. The clip is the Sfx event pod_buzz (T50 README, the pod buzz section). It plays on the Sfx channel
    /// with the full-volume radius of a gun (8 m). AudioHost.Equip adds it to a figure with the ArmourGuns weapon.
    /// </summary>
    public sealed class PodBuzz : MonoBehaviour
    {
        public const string Key = "pod_buzz";
        /// <summary>A cut burst: the shot holds this long after the last round (a round is 0.08 s apart), s.</summary>
        public const float Tail = 0.12f;
        /// <summary>The fade at the stop, s (no click).</summary>
        public const float Fade = 0.06f;
        public const float BaseVolume = 0.9f;

        private DummyShooter shooter;
        private AudioSource source;
        private float lastRound = -10f;
        private float fadeLeft;

        /// <summary>The bursts that started the buzz (tests).</summary>
        public int Bursts { get; private set; }
        /// <summary>The rounds heard while the buzz played (tests).</summary>
        public int Rounds { get; private set; }
        public bool Playing => source != null && source.isPlaying;
        public AudioSource Source => source;

        /// <summary>Adds the buzz to a figure whose gun is the armour pod. Once only.</summary>
        public static PodBuzz Equip(GameObject figure)
        {
            if (figure == null) return null;
            DummyShooter s = figure.GetComponent<DummyShooter>();
            if (s == null || s.WeaponKind != DummyShooter.Weapon.ArmourGuns) return null;
            return figure.GetComponent<PodBuzz>() ?? figure.AddComponent<PodBuzz>();
        }

        private void Awake() => shooter = GetComponent<DummyShooter>();

        private void OnEnable()
        {
            if (shooter == null) shooter = GetComponent<DummyShooter>();
            if (shooter != null) shooter.OnFired += OnFired;
        }

        private void OnDisable()
        {
            if (shooter != null) shooter.OnFired -= OnFired;
            if (source != null) source.Stop();
        }

        private void OnFired(Vector3 origin, Vector3 direction)
        {
            if (shooter.WeaponKind != DummyShooter.Weapon.ArmourGuns) return;
            lastRound = Time.time;
            if (EnsureSource() == null) return;
            if (!source.isPlaying || fadeLeft > 0f)
            {
                fadeLeft = 0f;
                source.volume = BaseVolume * GameAudio.Volume(SoundChannel.Sfx);
                source.time = 0f;
                source.Play();
                Bursts++;
                GameAudio.Count(Key);
            }
            Rounds++;
        }

        private void Update()
        {
            if (source == null || !source.isPlaying) return;
            bool burstOn = shooter != null && shooter.Current == DummyShooter.State.Firing && !shooter.IsDead;
            if (fadeLeft <= 0f)
            {
                if (burstOn || Time.time - lastRound < Tail) return;
                fadeLeft = Fade;
            }
            fadeLeft -= Time.deltaTime;
            float full = BaseVolume * GameAudio.Volume(SoundChannel.Sfx);
            if (fadeLeft <= 0f)
            {
                source.Stop();
                source.volume = full;
                fadeLeft = 0f;
            }
            else source.volume = full * (fadeLeft / Fade);
        }

        /// <summary>The source at the muzzle (the gun's own source keeps its shots), made at the first round.</summary>
        private AudioSource EnsureSource()
        {
            if (source != null) return source;
            AudioClip clip = Sfx.First(Key);
            if (clip == null) { Sfx.Pick(Key); return null; } // Pick logs the missing event once
            EnemyGun gun = GetComponent<EnemyGun>();
            var obj = new GameObject("PodBuzz");
            Transform at = gun != null && gun.Muzzle != null ? gun.Muzzle : transform;
            obj.transform.SetParent(at, false);
            if (at == transform) obj.transform.localPosition = Vector3.up * 1.6f;
            source = obj.AddComponent<AudioSource>();
            GameAudio.Configure(source, SoundChannel.Sfx, BaseVolume, true, GameAudio.LoudMinDistance);
            source.clip = clip;
            source.loop = false; // one shot a burst (round 299)
            return source;
        }
    }
}
