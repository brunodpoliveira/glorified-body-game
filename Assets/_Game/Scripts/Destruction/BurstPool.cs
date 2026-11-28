using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Destruction
{
    /// <summary>
    /// The particle bursts of a chip or a break (round 524). Each chip and each break made a new object with a new particle system,
    /// and destroyed it after its life: many in the frame of a Blast or an explosion. A burst object now comes from a free list
    /// (one list for the dust, one for the glints) and goes back after its life. DestructionFx sets its look for each burst as before.
    /// </summary>
    public sealed class BurstPool : MonoBehaviour
    {
        private const int Warmed = 16; // of each kind (round 527: the chips of burning things too)
        private static BurstPool runner;
        private readonly Stack<ParticleSystem> dust = new Stack<ParticleSystem>(), glints = new Stack<ParticleSystem>();
        private readonly List<(ParticleSystem ps, bool glow, float until)> playing = new List<(ParticleSystem, bool, float)>();

        /// <summary>Bursts made because the pool had none free (the tests).</summary>
        public static int Made { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            runner = null;
            Made = 0;
        }

        private static BurstPool Get()
        {
            if (runner != null) return runner;
            runner = new GameObject("[BurstPool]").AddComponent<BurstPool>(); // in the active scene: it goes with the level
            return runner;
        }

        /// <summary>The loading screen: free bursts before the fight.</summary>
        public static void Warm()
        {
            BurstPool pool = Get();
            while (pool.dust.Count < Warmed) pool.dust.Push(pool.Make(false));
            while (pool.glints.Count < Warmed) pool.glints.Push(pool.Make(true));
        }

        /// <summary>A stopped, cleared burst at the point. It goes back to the pool after seconds.</summary>
        public static ParticleSystem Take(bool glow, Vector3 at, float seconds)
        {
            BurstPool pool = Get();
            Stack<ParticleSystem> list = glow ? pool.glints : pool.dust;
            ParticleSystem ps = null;
            while (list.Count > 0 && ps == null) ps = list.Pop();
            if (ps == null) { ps = pool.Make(glow); Made++; }
            ps.transform.position = at;
            ps.gameObject.SetActive(true);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // DestructionFx sets its duration next: only on a stopped system
            pool.playing.Add((ps, glow, Time.time + seconds));
            return ps;
        }

        private ParticleSystem Make(bool glow)
        {
            var obj = new GameObject(glow ? "BreakGlints" : "BreakDust");
            obj.transform.SetParent(transform, false);
            var ps = obj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false; // it plays when DestructionFx says, not when the pool wakes it
            obj.SetActive(false);
            return ps;
        }

        private void Update()
        {
            float now = Time.time;
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                (ParticleSystem ps, bool glow, float until) = playing[i];
                if (ps == null) { playing.RemoveAt(i); continue; }
                if (now < until) continue;
                playing.RemoveAt(i);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.gameObject.SetActive(false);
                (glow ? glints : dust).Push(ps);
            }
        }

        private void OnDestroy()
        {
            if (runner == this) runner = null;
        }
    }
}
