using UnityEngine;

namespace GlorifiedBody.Audio
{
    /// <summary>
    /// The wheels of a thing that rolls (the gurney, T50 gurney_roll, sweep item 4 of 2026-11-20): one loop whose volume follows its
    /// speed along the floor. Silent at rest, in the air (a lift), and when it has no sound file.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RollSound : MonoBehaviour
    {
        public const float FullSpeed = 2f, StartSpeed = 0.15f, Volume = 0.6f;
        private Rigidbody rb;
        private AudioSource source;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            AudioClip clip = Sfx.First(Sfx.GurneyRoll);
            if (clip == null) { enabled = false; return; }
            source = gameObject.AddComponent<AudioSource>();
            GameAudio.Configure(source, SoundChannel.Sfx, 0f, true); // not Bind: this script sets the volume each frame (the speed and the slider)
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
        }

        private void Update()
        {
            if (source == null) return;
            Vector3 v = rb.linearVelocity;
            float flat = new Vector2(v.x, v.z).magnitude;
            bool rolling = flat > StartSpeed && Mathf.Abs(v.y) < 0.5f && !rb.isKinematic;
            float want = rolling ? Mathf.Clamp01(flat / FullSpeed) * Volume * GameAudio.Volume(SoundChannel.Sfx) : 0f;
            source.volume = Mathf.MoveTowards(source.volume, want, Time.deltaTime * 2f);
            if (source.volume > 0.001f && !source.isPlaying) source.Play();
            else if (source.volume <= 0.001f && source.isPlaying) source.Stop();
        }
    }
}
