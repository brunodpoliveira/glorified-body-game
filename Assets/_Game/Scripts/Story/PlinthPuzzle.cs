using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The art puzzle of the foyer (rounds 147 and 148, DEMO_PLAN §10.5b item 2): four copies of veiled statues on wheeled
    /// plinths, and four brass bases I to IV around Modesty. She moves the copies with mk_orzabal (the carry of the defend key,
    /// as the planters). Her art log on each copy gives its year. When each copy rests on its base, the oldest first (Puritas,
    /// Tuccia, Modesty, the Veiled Christ), the flag goes up and the lift comes down. A copy she still carries does not count:
    /// it must stand on the floor. The flag is a story flag, so the saves keep the solved puzzle, and MovableProp keeps where
    /// each copy stands.
    /// The obligatory puzzle (rounds 583 to 586): when all four bases hold a copy in a wrong order, WrongOrder fires once for that
    /// order (the chime here, the static and the flicker in PlinthReward). When the order is right, Sorted fires once, after the flag.
    /// The copies stand on wrong bases at the start of some scenes: the order that the puzzle first sees never fires.
    /// </summary>
    public sealed class PlinthPuzzle : MonoBehaviour
    {
        public string flag = "";
        [Tooltip("The bases, I to IV.")]
        public Transform[] bases = new Transform[0];
        [Tooltip("The copies, in the right order: the copy of base I first.")]
        public Transform[] copies = new Transform[0];
        [Tooltip("How far the centre of a copy may stand from the centre of its base, in metres (flat).")]
        [Min(0.1f)] public float radius = 0.55f;
        [Tooltip("A copy that rests stands this high over its base (its centre).")]
        public float restHeight = 0.9f;

        public bool Solved => !string.IsNullOrEmpty(flag) && StoryFlags.Has(flag);
        /// <summary>The bases with their right copy on them now (the tests).</summary>
        public int Placed { get; private set; }

        private float nextCheck;
        private string lastOrder;

        /// <summary>All four bases held copies in a wrong order (the copy of each base, a new order each time).</summary>
        public event System.Action WrongOrder;
        /// <summary>The player put the copies in the right order (not a load, not a flag raised by other code).</summary>
        public event System.Action Sorted;
        /// <summary>How many wrong orders fired (the tests).</summary>
        public int WrongOrders { get; private set; }

        /// <summary>The index of the copy that rests on base i, or -1.</summary>
        public int CopyOn(int i)
        {
            if (i < 0 || i >= bases.Length || bases[i] == null) return -1;
            for (int k = 0; k < copies.Length; k++)
                if (Rests(copies[k], bases[i])) return k;
            return -1;
        }

        private bool Rests(Transform copy, Transform baseT)
        {
            if (copy == null || baseT == null) return false;
            Vector3 c = copy.position, b = baseT.position;
            float flat = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(b.x, b.z));
            return flat <= radius && Mathf.Abs(c.y - (b.y + restHeight)) <= 0.3f;
        }

        /// <summary>The copy of base i rests on it.</summary>
        public bool OnBase(int i)
        {
            if (i < 0 || i >= bases.Length || i >= copies.Length) return false;
            return Rests(copies[i], bases[i]);
        }

        private void Update()
        {
            if (Solved || bases.Length == 0 || Time.time < nextCheck) return;
            nextCheck = Time.time + 0.25f;
            int placed = 0, full = 0;
            var order = new System.Text.StringBuilder();
            for (int i = 0; i < bases.Length; i++)
            {
                if (OnBase(i)) placed++;
                int k = CopyOn(i);
                if (k >= 0) full++;
                order.Append(k).Append(',');
            }
            if (placed > Placed) Sfx.Play(Sfx.PlinthSet, transform.position + Vector3.up, 0.9f); // a copy set on a plinth (T50 §3f, sweep item 4)
            Placed = placed;
            string now = order.ToString();
            bool first = lastOrder == null, changed = now != lastOrder;
            lastOrder = now;
            if (placed < bases.Length)
            {
                // All four bases full, in a wrong order, and the player made this order: the chime, then the punishment (PlinthReward).
                if (full == bases.Length && changed && !first)
                {
                    WrongOrders++;
                    Sfx.Play(Sfx.PaChime, transform.position + Vector3.up * 2f, 0.9f);
                    RunTelemetry.Event("plinths_wrong", now);
                    WrongOrder?.Invoke();
                }
                return;
            }
            StoryFlags.Raise(flag);
            Sfx.Play(Sfx.PaChime, transform.position + Vector3.up * 2f, 0.9f);
            RunTelemetry.Event("plinths_solved", flag);
            Sorted?.Invoke();
        }
    }
}
