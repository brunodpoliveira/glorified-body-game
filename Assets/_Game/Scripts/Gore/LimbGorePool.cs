using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Gore.ThatIndividual;

namespace GlorifiedBody.Gore
{
    /// <summary>
    /// The copies of a kill's gore, made before the kill (round 521, Bruno: "yes, pool them"). The first kill of a fight cost 30
    /// to 50 ms of gore, about 15 ms of it in four copies of the cut-limb prefabs (Instantiate). Two kinds:
    /// - A gush or a spray plays and goes (GruesomeDeathFx.Spawn, the gush on a cut piece): it comes from a free list and goes back
    ///   after its time. A copy that went with its parent (a piece that the cleanup removed) is dropped from the list.
    /// - A stump stays on the body or on the piece for good: it comes from a stock and never goes back. The loading screen fills the
    ///   stock, and the pool makes one new copy a frame when the stock is low, so a kill does not pay for it.
    /// The copies wait under an inactive root, so they do not play: a copy plays when it is taken, as a new copy did.
    /// </summary>
    public sealed class LimbGorePool : MonoBehaviour
    {
        private const int StumpStock = 4;   // for each stump prefab
        private const int GushStock = 3;    // for each gush or spray prefab, made at the load (more come when a fight needs them)

        private static LimbGorePool runner;
        private Transform stock;
        private readonly Dictionary<GameObject, Stack<GameObject>> free = new Dictionary<GameObject, Stack<GameObject>>();
        private readonly List<GameObject> stumpPrefabs = new List<GameObject>();
        private readonly List<(GameObject copy, GameObject prefab, float due)> playing = new List<(GameObject, GameObject, float)>();

        /// <summary>Copies made in a kill's frame because the pool had none (the tests).</summary>
        public static int Missed { get; private set; }
        /// <summary>Copies taken from the pool (the tests).</summary>
        public static int Taken { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            runner = null;
            Missed = Taken = 0;
        }

        private static LimbGorePool Get()
        {
            if (runner != null) return runner;
            var go = new GameObject("[LimbGorePool]"); // in the active scene: it goes with the level
            runner = go.AddComponent<LimbGorePool>();
            var hold = new GameObject("Stock");
            hold.SetActive(false);
            hold.transform.SetParent(go.transform, false);
            runner.stock = hold.transform;
            return runner;
        }

        /// <summary>The loading screen: the stumps, the gushes and the sprays of the gore profile, before the fight.</summary>
        public static int Prewarm()
        {
            ThatIndividualGoreProfile profile = ThatIndividualGoreDriver.Instance != null ? ThatIndividualGoreDriver.Instance.Profile : null;
            if (profile == null) return 0;
            LimbGorePool pool = Get();
            int made = 0;
            if (profile.limbStumps != null)
                foreach (GameObject prefab in profile.limbStumps)
                {
                    if (prefab == null) continue;
                    if (!pool.stumpPrefabs.Contains(prefab)) pool.stumpPrefabs.Add(prefab);
                    made += pool.Fill(prefab, StumpStock);
                }
            foreach (GameObject[] set in new[] { profile.limbSprays, profile.heavySprays, profile.fatalBursts, profile.fatalHeavyExtras })
                if (set != null)
                    foreach (GameObject prefab in set)
                        if (prefab != null) made += pool.Fill(prefab, GushStock);
            return made;
        }

        /// <summary>A stump that stays (on the body, or on a cut piece): from the stock, else a new copy.</summary>
        public static GameObject TakeStump(GameObject prefab, Vector3 at, Quaternion rotation, Transform parent)
        {
            if (prefab == null) return null;
            LimbGorePool pool = Get();
            if (!pool.stumpPrefabs.Contains(prefab)) pool.stumpPrefabs.Add(prefab);
            return pool.Take(prefab, at, rotation, parent);
        }

        /// <summary>A gush or a spray: it plays for seconds, then goes back to the pool.</summary>
        public static GameObject PlayGush(GameObject prefab, Vector3 at, Quaternion rotation, Transform parent, float seconds)
        {
            if (prefab == null) return null;
            LimbGorePool pool = Get();
            GameObject copy = pool.Take(prefab, at, rotation, parent);
            foreach (ParticleSystem ps in copy.GetComponentsInChildren<ParticleSystem>()) ps.Play(true);
            pool.playing.Add((copy, prefab, Time.time + seconds));
            return copy;
        }

        private GameObject Take(GameObject prefab, Vector3 at, Quaternion rotation, Transform parent)
        {
            GameObject copy = null;
            if (free.TryGetValue(prefab, out Stack<GameObject> list))
                while (list.Count > 0 && copy == null) copy = list.Pop(); // a destroyed copy is null: skip it
            if (copy == null)
            {
                Missed++;
                return Instantiate(prefab, at, rotation, parent);
            }
            Taken++;
            // The copy waits inactive under the stock: placed first, then moved under its parent, where it wakes as a new copy does.
            copy.transform.SetPositionAndRotation(at, rotation);
            copy.transform.SetParent(parent, true);
            return copy;
        }

        private int Fill(GameObject prefab, int count)
        {
            if (!free.TryGetValue(prefab, out Stack<GameObject> list)) free[prefab] = list = new Stack<GameObject>();
            int made = 0;
            while (list.Count < count)
            {
                GameObject copy = Instantiate(prefab, stock, false);
                copy.name = prefab.name;
                list.Push(copy);
                made++;
            }
            return made;
        }

        private void Update()
        {
            float now = Time.time;
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                (GameObject copy, GameObject prefab, float due) = playing[i];
                if (copy == null) { playing.RemoveAt(i); continue; } // it went with its parent
                if (now < due) continue;
                playing.RemoveAt(i);
                foreach (ParticleSystem ps in copy.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                copy.transform.SetParent(stock, false);
                if (!free.TryGetValue(prefab, out Stack<GameObject> list)) free[prefab] = list = new Stack<GameObject>();
                list.Push(copy);
            }
            // The stumps never come back: one new copy a frame while the stock is low (not in a kill's frame).
            foreach (GameObject prefab in stumpPrefabs)
            {
                if (prefab == null) continue;
                if (!free.TryGetValue(prefab, out Stack<GameObject> list) || list.Count < StumpStock) { Fill(prefab, (list?.Count ?? 0) + 1); break; }
            }
        }

        private void OnDestroy()
        {
            if (runner == this) runner = null;
        }
    }
}
