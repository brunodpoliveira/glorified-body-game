using UnityEngine;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// Objects that a story flag shows or hides: a gate sealed until code silver ends, a QRF squad that comes after the
    /// alarm, a body that is there after a beat. Its children are active when the flag is up (showWhenRaised), or
    /// when it is down. It follows every change, and a load (StoryFlags.Set).
    /// </summary>
    public sealed class FlagGate : MonoBehaviour
    {
        public string flag = "";
        public bool showWhenRaised = true;
        [Tooltip("A group of figures in a room of the world scene: it changes only where she cannot see it, or as she enters its room (2026-11-02).")]
        public bool waitUnseen;
        [Tooltip("An Sfx event that plays when a flag change shows or hides the children (the R2 shutter opens: round 303). Not at a load. Empty: no sound.")]
        public string sound = "";

        public bool Showing { get; private set; }
        /// <summary>How many times the gate played its sound (the tests).</summary>
        public int Sounded { get; private set; }
        public bool Waiting { get; private set; }

        private GlorifiedBody.Rooms.Room room;

        private void Awake()
        {
            room = GetComponentInParent<GlorifiedBody.Rooms.Room>();
            Apply();
        }

        private void OnEnable()
        {
            StoryFlags.OnChanged += OnFlag;
            GlorifiedBody.Rooms.RoomTracker.OnChanged += OnRoomChanged;
        }

        private void OnDisable()
        {
            StoryFlags.OnChanged -= OnFlag;
            GlorifiedBody.Rooms.RoomTracker.OnChanged -= OnRoomChanged;
        }

        private void OnFlag(string changed)
        {
            if (changed != null && changed != flag) return;
            // A load (changed null) applies at once. In a room she sees (hers or next door) the figures do not pop up in view.
            if (changed != null && waitUnseen && room != null && GlorifiedBody.Rooms.RoomTracker.IsDrawn(room)) Waiting = true;
            else
            {
                bool was = Showing;
                Apply();
                if (changed != null && was != Showing) Sound();
            }
        }

        /// <summary>The sound of the change, at the middle of the gate's first child (the shutter itself).</summary>
        private void Sound()
        {
            if (string.IsNullOrEmpty(sound)) return;
            Vector3 at = transform.position;
            Renderer look = transform.childCount > 0 ? transform.GetChild(0).GetComponentInChildren<Renderer>(true) : null;
            if (look != null) at = look.bounds.center;
            else if (transform.childCount > 0) at = transform.GetChild(0).position;
            Sounded++;
            GlorifiedBody.Audio.Sfx.Play(sound, at);
        }

        private void OnRoomChanged(GlorifiedBody.Rooms.Room from, GlorifiedBody.Rooms.Room to)
        {
            if (Waiting && (to == room || !GlorifiedBody.Rooms.RoomTracker.IsDrawn(room))) Apply();
        }

        public void Apply()
        {
            Waiting = false;
            Showing = StoryFlags.Has(flag) == showWhenRaised;
            for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(Showing);
        }
    }
}
