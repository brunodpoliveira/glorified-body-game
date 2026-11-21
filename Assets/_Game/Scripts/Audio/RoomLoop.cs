using UnityEngine;
using GlorifiedBody.Rooms;

namespace GlorifiedBody.Audio
{
    /// <summary>
    /// The bed of one room (round 303): the rain of the car park X1, the wind of the toll yard R3. One looping Sfx event,
    /// 2D (it fills the room, it does not come from a point), on the SFX channel. It fades in when she enters its room
    /// and fades out when she leaves it. The room is the Room above this object. With no rooms in the scene (a test
    /// room), it plays all the time.
    /// </summary>
    public sealed class RoomLoop : MonoBehaviour
    {
        public string key = Sfx.X1Rain;
        [Range(0f, 1f)] public float volume = 0.6f;
        [Min(0.01f)] public float fadeSeconds = 1.5f;

        private AudioSource source;
        private ChannelSource channel;
        private Room room;

        /// <summary>0 (silent) to 1 (full): the fade.</summary>
        public float Level { get; private set; }
        /// <summary>The source of the loop, or null when the event has no clip.</summary>
        public AudioSource Source => source;
        /// <summary>She is in its room (or the scene has no rooms).</summary>
        public bool Inside => room == null ? !Room.Any : RoomTracker.Current == room;

        private void Awake()
        {
            room = GetComponentInParent<Room>();
        }

        private void OnEnable()
        {
            if (source == null)
            {
                source = Sfx.Loop(key, gameObject, 0f, SoundChannel.Sfx, false);
                if (source != null) channel = source.GetComponent<ChannelSource>();
            }
            else source.Play();
            Level = 0f;
            Apply();
        }

        private void OnDisable()
        {
            if (source != null) source.Stop();
        }

        private void Update()
        {
            if (source == null) return;
            float target = Inside ? 1f : 0f;
            Level = Mathf.MoveTowards(Level, target, Time.unscaledDeltaTime / fadeSeconds);
            Apply();
        }

        private void Apply()
        {
            if (channel != null) channel.Set(source, SoundChannel.Sfx, volume * Level);
        }
    }
}
