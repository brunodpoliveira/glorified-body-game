using UnityEngine;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Audio
{
    /// <summary>
    /// Her car answers in the car park X1 (round 309, Bruno: "chirp 1"; cutscene 11, first pass: "no fob key, the car
    /// chirps every 4 s and she walks to it"). While she is in its room and the stop flag is down (she has not got in),
    /// the car chirps every few seconds: a 3D one-shot from this point, on the SFX channel, with the full-volume radius of
    /// a loud sound (8 m), so it carries across the car park and she finds the car by ear. With no rooms in the scene it
    /// chirps all the time.
    /// </summary>
    public sealed class CarChirp : MonoBehaviour
    {
        public string key = Sfx.CarChirp;
        [Min(0.5f)] public float everySeconds = 4f;
        [Tooltip("The first chirp after she enters the room.")]
        [Min(0f)] public float firstAfterSeconds = 1f;
        [Tooltip("The car stops when this flag is up (she gets in).")]
        public string stopFlag = "";
        [Range(0f, 1f)] public float volume = 1f;

        private Room room;
        private bool wasActive;
        private float next;

        /// <summary>How many times it chirped (the tests).</summary>
        public int Chirps { get; private set; }
        /// <summary>The last chirp's source, or null (the tests).</summary>
        public AudioSource LastSource { get; private set; }

        /// <summary>She is in its room and has not got in.</summary>
        public bool Active => (room == null || RoomTracker.Current == room) && (string.IsNullOrEmpty(stopFlag) || !StoryFlags.Has(stopFlag));

        private void Awake()
        {
            room = GetComponentInParent<Room>();
        }

        private void Update()
        {
            bool active = Active;
            if (active && !wasActive) next = Time.time + firstAfterSeconds;
            wasActive = active;
            if (!active || Time.time < next) return;
            next = Time.time + everySeconds;
            AudioClip clip = Sfx.Pick(key);
            if (clip == null) return;
            LastSource = GameAudio.PlayClip(clip, transform.position, SoundChannel.Sfx, volume, true, 1f, key, GameAudio.LoudMinDistance);
            Chirps++;
        }
    }
}
