using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The vendor impacts and explosions of the shots (round 529). Each bullet hit made a silent copy of an impact prefab (its
    /// particle systems and its sources, turned off), and each grenade or rocket a copy of the explosion, and destroyed it after its
    /// life. A copy now comes from a free list for its prefab, plays again from the start, and goes back after its life. The copies
    /// wait under an inactive holder in the level, so they do not play.
    /// </summary>
    public sealed class ImpactPool : MonoBehaviour
    {
        private static ImpactPool runner;
        private Transform holder;
        private readonly Dictionary<GameObject, Stack<GameObject>> free = new Dictionary<GameObject, Stack<GameObject>>();
        private readonly Dictionary<GameObject, Vector3> scaleOf = new Dictionary<GameObject, Vector3>();
        private readonly Dictionary<GameObject, ParticleSystem[]> systemsOf = new Dictionary<GameObject, ParticleSystem[]>();
        private readonly List<(GameObject copy, GameObject prefab, float until)> playing = new List<(GameObject, GameObject, float)>();

        /// <summary>Copies made in play because the pool had none (the tests).</summary>
        public static int Made { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            runner = null;
            Made = 0;
        }

        private static ImpactPool Get()
        {
            if (runner != null) return runner;
            runner = new GameObject("[ImpactPool]").AddComponent<ImpactPool>(); // in the active scene: it goes with the level
            var hold = new GameObject("Holder");
            hold.SetActive(false);
            hold.transform.SetParent(runner.transform, false);
            runner.holder = hold.transform;
            return runner;
        }

        /// <summary>The loading screen: count copies of the prefab before the fight.</summary>
        public static void Warm(GameObject prefab, int count)
        {
            if (prefab == null) return;
            ImpactPool pool = Get();
            Stack<GameObject> list = pool.List(prefab);
            while (list.Count < count) list.Push(pool.Make(prefab));
        }

        /// <summary>A copy at the place, its scale the prefab's times scale. It goes back after seconds.</summary>
        public static GameObject Take(GameObject prefab, Vector3 at, Quaternion rotation, float scale, float seconds)
        {
            if (prefab == null) return null;
            ImpactPool pool = Get();
            Stack<GameObject> list = pool.List(prefab);
            GameObject copy = null;
            while (copy == null && list.Count > 0) copy = list.Pop(); // a copy that a vendor script destroyed is null
            if (copy == null) { copy = pool.Make(prefab); Made++; }
            copy.transform.SetPositionAndRotation(at, rotation);
            copy.transform.localScale = pool.scaleOf[copy] * scale;
            copy.transform.SetParent(null, true); // out of the inactive holder: it wakes
            foreach (ParticleSystem ps in pool.systemsOf[copy])
                if (ps != null) { ps.Clear(true); ps.Play(true); }
            pool.playing.Add((copy, prefab, Time.time + seconds));
            return copy;
        }

        private Stack<GameObject> List(GameObject prefab)
        {
            if (!free.TryGetValue(prefab, out Stack<GameObject> list)) free[prefab] = list = new Stack<GameObject>();
            return list;
        }

        private GameObject Make(GameObject prefab)
        {
            GameObject copy = ShotEffects.SpawnSilent(prefab, Vector3.zero, Quaternion.identity, holder);
            scaleOf[copy] = copy.transform.localScale;
            systemsOf[copy] = copy.GetComponentsInChildren<ParticleSystem>(true);
            return copy;
        }

        private void Update()
        {
            float now = Time.time;
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                (GameObject copy, GameObject prefab, float until) = playing[i];
                if (copy == null) { playing.RemoveAt(i); continue; }
                if (now < until) continue;
                playing.RemoveAt(i);
                copy.transform.SetParent(holder, false);
                List(prefab).Push(copy);
            }
        }

        private void OnDestroy()
        {
            if (runner == this) runner = null;
        }
    }
}
