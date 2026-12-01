using UnityEngine;
using GlorifiedBody.Destruction;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// A prop she pushed passes the push on (round 563). A light prop takes its rigid body only when something pushes it
    /// (Breakables.Push), so the chairs round a dining table stood as fixed walls, and a table she pushed jammed on them (the Act1 test:
    /// 293 pushes, 0.08 m). On a body she pushed, a contact with a collider that has no body gives that collider the same push: a light
    /// prop takes a body and moves; a wall, a person or a heavy prop says no (the rules of Breakables.Push). A body it presses on takes
    /// the chain too, with the push, so a chair she pushes into a table hands it on to the table. PropPush adds this component; it
    /// does nothing once the body is slow.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PropPushChain : MonoBehaviour
    {
        /// <summary>The share of its own speed a pushed prop passes on.</summary>
        public const float PassShare = 0.9f;
        public const float MinSpeed = 0.15f;

        /// <summary>Tests: the props that took a body this way.</summary>
        public static int Passed { get; private set; }

        private Rigidbody body;
        private Vector3 lastPush;
        private float lastPushTime = -1f;

        /// <summary>
        /// The push this body just took (PropPush). A body jammed on a prop with no body has about no velocity after the solver, so
        /// the chain passes on the push it was given, for a short time, not the velocity it has.
        /// </summary>
        public void Took(Vector3 push)
        {
            lastPush = push;
            lastPushTime = Time.time;
        }

        private void Awake() => body = GetComponent<Rigidbody>();

        private void OnCollisionStay(Collision contact) => Pass(contact);
        private void OnCollisionEnter(Collision contact) => Pass(contact);

        private void Pass(Collision contact)
        {
            string why = PassWhy(contact);
            if (PropPush.Trace != null && PropPush.Trace.Count < 400 && contact.collider != null)
                PropPush.Trace.Add($"chain {name} -> {contact.collider.name}: {why}");
        }

        private string PassWhy(Collision contact)
        {
            if (contact.collider == null || body == null || body.isKinematic) return "no";
            if (contact.contactCount > 0 && contact.GetContact(0).normal.y > 0.7f) return "the ground"; // a floor or a table top under it
            Vector3 v = body.linearVelocity;
            if (Time.time - lastPushTime < 0.2f && lastPush.sqrMagnitude > v.sqrMagnitude) v = lastPush;
            v.y = 0f;
            if (v.magnitude < MinSpeed) return $"slow {v.magnitude:0.00}";
            if (contact.rigidbody != null)
            {
                // A body it presses on moves by the physics; it takes the chain too, so it passes the push on to the props with no body
                // in its own way (a chair she pushes into a table, the table into the chairs round it).
                Rigidbody other = contact.rigidbody;
                if (other.isKinematic || other.GetComponentInParent<Animator>() != null) return "a kinematic body or a person";
                if (!other.TryGetComponent(out PropPushChain chain)) chain = other.gameObject.AddComponent<PropPushChain>();
                chain.Took(v * PassShare);
                return "handed on";
            }
            Vector3 toward = contact.collider.bounds.center - body.worldCenterOfMass;
            toward.y = 0f;
            if (Vector3.Dot(toward, v) <= 0f) return "behind"; // it lies behind the way the prop moves
            var prop = contact.collider.GetComponentInParent<GlorifiedBody.Combat.LockOnTargetable>();
            if (!Breakables.Push(contact.collider, v * PassShare)) return $"Breakables.Push said no (lock {(prop != null ? $"prop {prop.IsProp} heavy {prop.IsHeavy}" : "none")})";
            Passed++;
            return "passed";
        }
    }
}
