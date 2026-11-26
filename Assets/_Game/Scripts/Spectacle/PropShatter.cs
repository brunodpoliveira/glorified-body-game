using UnityEngine;
using GlorifiedBody.Destruction;

namespace GlorifiedBody.Spectacle
{
    /// <summary>
    /// A movable imported prop that breaks (T64, item 1.1: the chairs, the hall chairs and the dining tables of the level are
    /// props her powers lift). The Breakable sits on the prop itself, so it breaks where it is, lifted or thrown: the model
    /// is the intact part, the debris rides under the prop until the break. At the break the prop's own colliders, body and
    /// lock go, and the debris leaves the prop (PropBreakables.Install adds it). Its box is measured again as it moves.
    /// </summary>
    public sealed class PropShatter : Breakable
    {
        private Rigidbody body;
        private Vector3 lastAt;
        private Transform debris;

        /// <summary>The debris root (beside the prop, unscaled): it keeps the prop's pose until the break.</summary>
        public void Follow(Transform debrisRoot) => debris = debrisRoot;

        protected override void Awake()
        {
            base.Awake();
            body = GetComponent<Rigidbody>();
            lastAt = transform.position;
        }

        private void Update()
        {
            if (IsBroken || (transform.position - lastAt).sqrMagnitude < 0.0025f) return;
            lastAt = transform.position;
            Remeasure();
            if (debris != null) debris.SetPositionAndRotation(transform.position, transform.rotation);
        }

        protected override void OnBreak(Vector3 point) => Strip();

        protected override void OnRestoredBroken() => Strip();

        private void Strip()
        {
            foreach (Collider c in GetComponents<Collider>()) c.enabled = false;
            if (body != null)
            {
                if (!body.isKinematic) body.linearVelocity = Vector3.zero;
                body.isKinematic = true;
            }
            foreach (GlorifiedBody.Combat.LockOnTargetable t in GetComponents<GlorifiedBody.Combat.LockOnTargetable>()) t.enabled = false;
            GlorifiedBody.Interaction.MovableProp movable = GetComponent<GlorifiedBody.Interaction.MovableProp>();
            if (movable != null) movable.enabled = false;

        }
    }
}
