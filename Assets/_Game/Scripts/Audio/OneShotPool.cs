using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Audio
{
    /// <summary>
    /// The audio sources of the one-shots that nobody holds (round 524): a shot, an impact, a chip, a break. Each made a new
    /// object with its own audio source and destroyed it when the clip ended, many in a fight's frame. A source now comes from a
    /// free list and goes back after its clip. A caller that keeps the source (a voice line, a cutscene sound) uses PlayClip as before.
    /// </summary>
    public sealed class OneShotPool : MonoBehaviour
    {
        private const int Warmed = 48; // round 529: the footsteps and hits of Sfx too
        private static OneShotPool runner;
        private readonly Stack<AudioSource> free = new Stack<AudioSource>();
        private readonly List<(AudioSource source, float until)> playing = new List<(AudioSource, float)>();

        /// <summary>Sources made because the pool had none free (the tests).</summary>
        public static int Made { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            runner = null;
            Made = 0;
        }

        private static OneShotPool Get()
        {
            if (runner != null) return runner;
            runner = new GameObject("[OneShotPool]").AddComponent<OneShotPool>(); // in the active scene: it goes with the level
            return runner;
        }

        /// <summary>The loading screen: free sources before the fight.</summary>
        public static void Warm()
        {
            OneShotPool pool = Get();
            while (pool.free.Count < Warmed) pool.free.Push(pool.Make());
        }

        /// <summary>A free source at the point. It goes back to the pool after seconds.</summary>
        public static AudioSource Take(Vector3 at, float seconds)
        {
            OneShotPool pool = Get();
            AudioSource source = null;
            while (pool.free.Count > 0 && source == null) source = pool.free.Pop();
            if (source == null) { source = pool.Make(); Made++; }
            source.transform.position = at;
            pool.playing.Add((source, Time.unscaledTime + seconds));
            return source;
        }

        private AudioSource Make()
        {
            var obj = new GameObject("Sound_OneShot");
            obj.transform.SetParent(transform, false);
            var source = obj.AddComponent<AudioSource>();
            source.playOnAwake = false;
            return source;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                (AudioSource source, float until) = playing[i];
                if (source == null) { playing.RemoveAt(i); continue; }
                if (now < until) continue;
                playing.RemoveAt(i);
                source.Stop();
                source.clip = null;
                free.Push(source);
            }
        }

        private void OnDestroy()
        {
            if (runner == this) runner = null;
        }
    }
}
