using GlorifiedBody.Rooms;
using UnityEngine;

namespace GlorifiedBody.Audio
{
    /// <summary>
    /// A steady sound of a thing in the world (round 290, Bruno: "add the final sound effects"): the hum of a live console. One looping
    /// Sfx event on this object (Sfx.Loop: the SFX channel). It stops when the object is off (a broken console).
    /// Round 399: it plays only while she is in its room or next door, and it fades to nothing at Reach. The shared 3D curve never
    /// reaches zero, so the shower of W4 sounded through the whole level.
    /// </summary>
    public sealed class AmbientLoop : MonoBehaviour
    {
        public const float Reach = 10f;
        public string key = Sfx.ConsoleHum;
        [Range(0f, 1f)] public float volume = 0.5f;
        private AudioSource source;

        /// <summary>It sounds now (the tests).</summary>
        public bool Playing => source != null && source.isPlaying;

        private void OnEnable()
        {
            RoomTracker.OnChanged += Changed;
            Set(Heard(RoomTracker.Current));
        }

        private void OnDisable()
        {
            RoomTracker.OnChanged -= Changed;
            Set(false);
        }

        private void Changed(Room from, Room to) => Set(Heard(to));

        private bool Heard(Room hers)
        {
            if (hers == null || !Room.Any) return true; // a test room, or before her first room
            Room mine = GetComponentInParent<Room>();
            return mine == null || mine == hers || hers.IsNeighbour(mine.id);
        }

        private void Set(bool on)
        {
            if (!on) { if (source != null) source.Stop(); return; }
            if (source == null)
            {
                source = Sfx.Loop(key, gameObject, volume);
                if (source == null) return;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.maxDistance = Reach;
            }
            else if (!source.isPlaying) source.Play();
        }
    }
}
