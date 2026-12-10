using System.Collections;
using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The trap of the cold room W16 (DEMO_PLAN §10.5c item 3, CANON rounds 186 to 189, round 294): when she takes the statue copy off
    /// its cart, the pods vent their coolant into the room. One fault: the cold blast at the door stops her from leaving, the
    /// temperature alarm sounds (it reads the pods, which get warmer), and the sleepers thaw and break out of their pods; the hybrid
    /// comes out of the hatch of the centre machine. The vent valve at the far end of the room stops the blast and the alarm (its
    /// FlagSwitch raises valveFlag). The fire door to W11 locks from the W11 side (its lever): locked, nothing follows her out.
    /// Numbers PROPOSED.
    /// </summary>
    public sealed class ColdTrap : MonoBehaviour
    {
        public const string TrapFlag = "w16_trap", ValveFlag = "w16_valve";
        /// <summary>Up from the hybrid's wake (Sleeper.wakeFlag, round 673): the close-up camera of W16 is off for good.</summary>
        public const string HybridAwakeFlag = "w16_hybrid_awake";
        [Tooltip("The statue copy on its cart: the trap springs when it leaves its place.")]
        public Transform copy;
        public float springDistance = 0.4f;
        [Tooltip("The cold blast in the doorway: a wall she cannot pass while it blows.")]
        public GameObject blast;
        public ParticleSystem[] vents = new ParticleSystem[0];
        public Sleeper[] sleepers = new Sleeper[0];
        public Sleeper hybrid;
        public float wakeFrom = 1.5f, wakeTo = 8f, hybridAt = 3.5f;

        public bool Sprung { get; private set; }
        public bool Blowing { get; private set; }

        private Vector3 start;
        private float startedAt;
        public const float SettleSeconds = 3f;
        private AudioSource alarm;

        private void Start()
        {
            if (copy != null) start = copy.position;
            startedAt = Time.time;
            if (blast != null) blast.SetActive(false);
            if (StoryFlags.Has(TrapFlag)) Spring(load: true);
        }

        private void Update()
        {
            // The copy settles on its cart in the first seconds of play (its body finds the cart): its place then is the start.
            if (!Sprung && copy != null && Time.time - startedAt < SettleSeconds) { start = copy.position; return; }
            if (!Sprung && copy != null && Vector3.Distance(copy.position, start) > springDistance) Spring(load: false);
            if (Blowing && StoryFlags.Has(ValveFlag)) StopBlast();
        }

        /// <summary>The fault (the tests and the bots call it too).</summary>
        public void Spring(bool load = false)
        {
            if (Sprung) return;
            Sprung = true;
            StoryFlags.Raise(TrapFlag);
            RunTelemetry.Event("cold_trap", load ? "load" : "sprung");
            if (StoryFlags.Has(ValveFlag)) { foreach (Sleeper s in sleepers) if (s != null) s.Wake(); if (hybrid != null) hybrid.Wake(); return; }
            Blowing = true;
            if (blast != null) blast.SetActive(true);
            foreach (ParticleSystem p in vents) if (p != null) p.Play();
            Vector3 at = blast != null ? blast.transform.position : transform.position;
            Sfx.Play(Sfx.CoolantBlast, at, 1f);
            AudioClip clip = Sfx.Pick(Sfx.TempAlarm);
            if (clip != null)
            {
                alarm = gameObject.AddComponent<AudioSource>();
                GameAudio.Bind(alarm, SoundChannel.Sfx, 0.6f, spatial: true);
                alarm.clip = clip;
                alarm.loop = true;
                alarm.Play();
            }
            StartCoroutine(Thaw());
        }

        private IEnumerator Thaw()
        {
            float t0 = Time.time;
            var order = new System.Collections.Generic.List<Sleeper>(sleepers);
            for (int i = 0; i < order.Count; i++) { int j = Random.Range(i, order.Count); (order[i], order[j]) = (order[j], order[i]); }
            bool hybridDone = hybrid == null;
            for (int i = 0; i < order.Count; i++)
            {
                float at = Mathf.Lerp(wakeFrom, wakeTo, order.Count > 1 ? i / (order.Count - 1f) : 0f);
                while (Time.time - t0 < at)
                {
                    if (!hybridDone && Time.time - t0 >= hybridAt) { hybrid.Wake(); hybridDone = true; }
                    yield return null;
                }
                if (order[i] != null) order[i].Wake();
            }
            while (!hybridDone) { if (Time.time - t0 >= hybridAt) { hybrid.Wake(); hybridDone = true; } yield return null; }
        }

        private void StopBlast()
        {
            Blowing = false;
            if (blast != null) blast.SetActive(false);
            foreach (ParticleSystem p in vents) if (p != null) p.Stop();
            if (alarm != null) alarm.Stop();
            if (hybrid != null) hybrid.Say("the cold stops");
            RunTelemetry.Event("cold_trap", "the valve stops the blast");
        }
    }
}
