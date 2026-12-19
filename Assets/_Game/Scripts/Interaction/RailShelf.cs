using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Combat;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// A rolling shelf on a floor rail (the ward storage W17, round 778: "rolling shelves on floor rails moved with
    /// mk_orzabal", PROPOSED). She lifts it with mk_orzabal and it only slides along its rail: it does not rise, turn or
    /// leave the rail, and it stops against the next shelf of the same rail and at the rail's ends. So the stacks open one
    /// aisle at a time, as rolling stacks do. A shelf she lets go of stays where it is. No shelf breaks.
    /// </summary>
    [DefaultExecutionOrder(60)] // after the hold moved it
    public sealed class RailShelf : MonoBehaviour
    {
        [Tooltip("The place of its middle at the two ends of the rail, in the world.")]
        public Vector3 railStart, railEnd;
        [Tooltip("Its size along the rail, metres.")]
        public float width = 0.8f;
        [Tooltip("Shelves with the same rail name stop against each other.")]
        public string rail = "";

        private static readonly List<RailShelf> all = new List<RailShelf>();

        /// <summary>Its place on the rail: metres from railStart.</summary>
        public float Place { get; private set; }
        public float Length => Vector3.Distance(railStart, railEnd);
        public bool Held => lift != null && lift.IsLifted;

        private Quaternion rest;
        private TelekinesisLift lift;
        private Rigidbody body;
        private bool placed;

        private Vector3 Along => (railEnd - railStart).normalized;

        private void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        private void OnDisable() => all.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => all.Clear();

        private void Awake()
        {
            rest = transform.rotation;
            Place = Mathf.Clamp(Vector3.Dot(transform.position - railStart, Along), 0f, Length);
            placed = true;
        }

        /// <summary>Puts it at a place on the rail, inside its limits (the tests).</summary>
        public float MoveTo(float place)
        {
            (float lo, float hi) = Limits();
            Place = Mathf.Clamp(place, lo, hi);
            Apply(false);
            return Place;
        }

        /// <summary>How far it can go now: the ends of the rail and the shelves next to it.</summary>
        public (float lo, float hi) Limits()
        {
            float lo = 0f, hi = Length;
            foreach (RailShelf other in all)
            {
                if (other == this || other.rail != rail) continue;
                float gap = (other.width + width) * 0.5f;
                if (other.Place < Place) lo = Mathf.Max(lo, other.Place + gap);
                else hi = Mathf.Min(hi, other.Place - gap);
            }
            return (lo, Mathf.Max(lo, hi));
        }

        private void LateUpdate()
        {
            if (!placed) return;
            if (lift == null) TryGetComponent(out lift);
            bool held = Held;
            if (held)
            {
                (float lo, float hi) = Limits();
                Place = Mathf.Clamp(Vector3.Dot(transform.position - railStart, Along), lo, hi);
            }
            Apply(held);
        }

        private void Apply(bool held)
        {
            Vector3 at = railStart + Along * Place;
            transform.SetPositionAndRotation(at, rest);
            if (body == null) TryGetComponent(out body);
            if (body == null) return;
            if (!held && !body.isKinematic) body.isKinematic = true; // let go: it stands on its rail, it does not fall or fly
            body.position = at;
            body.rotation = rest;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }
    }
}
