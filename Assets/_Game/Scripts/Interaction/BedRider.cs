using UnityEngine;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// A bed on wheels with a person in it (DEMO_PLAN §5.2b, P4: "the one executive in the wing lies in a bed that rolls").
    /// The bed is a prop of mk_orzabal, as the gurney of the Hold. The person stays on it when it moves: alive, the figure
    /// sits at the seat. Dead, the body lies at the seat (it does not fall off: the palm of a dead man still opens the lift,
    /// and a body on the floor could not be moved). mk_orzabal does not lift him out of the bed (the HUD refuses, as for a
    /// heavy target): the bed is the way to move him. PROPOSED.
    /// </summary>
    [DefaultExecutionOrder(40)] // after the brains, the tremble and the gun (order 30)
    public sealed class BedRider : MonoBehaviour
    {
        [Tooltip("The name of the figure in the bed (the figure takes the name of its marker).")]
        public string personName = "";
        [Tooltip("Where he sits, in the bed's own frame.")]
        public Vector3 seat = new Vector3(0f, 0.55f, 0.35f);
        [Tooltip("His turn on the bed, degrees about up.")]
        public float seatYaw;
        [Tooltip("How high over the seat a dead body's hips lie.")]
        public float deadHeight = 0.14f;

        /// <summary>The figure, when it is there.</summary>
        public Transform Person { get; private set; }
        public bool Carries => Person != null;

        private Health health;
        private EnemyRagdoll ragdoll;
        private Rigidbody personBody, hipsBody;
        private Transform hips;

        private void LateUpdate()
        {
            if (Person == null && !Bind()) return;
            Vector3 at = transform.TransformPoint(seat);
            if (health == null || !health.IsDead)
            {
                Person.SetPositionAndRotation(at, Quaternion.Euler(0f, transform.eulerAngles.y + seatYaw, 0f));
                if (personBody != null && !personBody.isKinematic)
                {
                    personBody.linearVelocity = Vector3.zero;
                    personBody.angularVelocity = Vector3.zero;
                }
                return;
            }
            // Dead: the hips hold their place on the bed, the limbs fall round them, and the whole body follows the bed.
            if (hips == null) { Person.position = at; return; }
            if (hipsBody != null && !hipsBody.isKinematic && (ragdoll == null || ragdoll.Current != EnemyRagdoll.State.Corpse)) hipsBody.isKinematic = true;
            Vector3 delta = at + Vector3.up * deadHeight - hips.position;
            if (delta.sqrMagnitude > 1e-6f) Person.position += delta;
        }

        private bool Bind()
        {
            if (string.IsNullOrEmpty(personName)) return false;
            GameObject obj = GameObject.Find(personName);
            if (obj == null) return false;
            health = obj.GetComponentInChildren<Health>();
            if (health == null) return false; // the marker still waits for its figure
            Person = obj.transform;
            ragdoll = obj.GetComponentInChildren<EnemyRagdoll>();
            personBody = obj.GetComponent<Rigidbody>();
            Animator animator = obj.GetComponentInChildren<Animator>();
            hips = ragdoll != null && ragdoll.Hips != null ? ragdoll.Hips : animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            hipsBody = hips != null ? hips.GetComponent<Rigidbody>() : null;
            foreach (LockOnTargetable target in obj.GetComponentsInChildren<LockOnTargetable>(true)) target.SetHeavy(true);
            Collider[] mine = GetComponentsInChildren<Collider>(true), his = obj.GetComponentsInChildren<Collider>(true);
            foreach (Collider a in mine)
                foreach (Collider b in his)
                    if (a != null && b != null && a != b) Physics.IgnoreCollision(a, b, true);
            return true;
        }
    }
}
