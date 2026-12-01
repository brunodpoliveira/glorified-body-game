using UnityEngine;
using GlorifiedBody.Destruction;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// Lucy pushes the movable props she walks or runs into (round 563, Bruno: "it's very irritating that the physics enabled chairs
    /// and tables don't move when i walk/run into them"). She moves with a CharacterController, and a CharacterController never
    /// pushes a rigid body: a chair stopped her as a wall did. Each contact gives the prop a velocity along her step, through
    /// Breakables.Push (the same rules as a shot or a blast: not a person, not a ragdoll, not a heavy prop, not a thing in her hold,
    /// not a thing she rides; a light prop with no body takes one). The prop never goes faster than her own step along it, and a
    /// heavy body takes less, so a chair slides or tips away and does not fly. A contact under her feet (she stands on it) does not
    /// push. Numbers PROPOSED.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PropPush : MonoBehaviour
    {
        /// <summary>The prop's speed along her step, as a share of her own speed.</summary>
        public const float SpeedShare = 1.1f;
        /// <summary>A body of this mass or less takes the full push; a heavier one takes it times this mass over its own.</summary>
        public const float FullPushMass = 15f;
        /// <summary>Her speed for the push is capped here (a dodge is fast).</summary>
        public const float MaxStepSpeed = 6f;

        /// <summary>Tests: the pushes so far.</summary>
        public static int Pushes { get; private set; }

        /// <summary>Tests and checks: when set, each contact writes one line here (the collider, its body, the answer).</summary>
        public static System.Collections.Generic.List<string> Trace;

        private TankController tank;

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            string why = Push(hit, out float need);
            if (Trace != null && Trace.Count < 400 && hit.collider != null && !hit.collider.CompareTag("Player"))
            {
                Collider c = hit.collider;
                Rigidbody b = c.attachedRigidbody;
                var lockOn = c.GetComponentInParent<GlorifiedBody.Combat.LockOnTargetable>();
                Trace.Add($"{c.name} (parent {(c.transform.parent != null ? c.transform.parent.name : "-")}, layer {LayerMask.LayerToName(c.gameObject.layer)}): " +
                          $"body {(b != null ? $"{b.mass:0} kg kinematic {b.isKinematic}" : "none")}, lock {(lockOn != null ? $"prop {lockOn.IsProp} heavy {lockOn.IsHeavy}" : "none")}, " +
                          $"dir y {hit.moveDirection.y:0.00}, need {need:0.00}: {why}");
            }
        }

        /// <summary>One contact: the push, or why not (for the trace).</summary>
        private string Push(ControllerColliderHit hit, out float need)
        {
            need = 0f;
            if (hit.collider == null) return "no collider";
            if (hit.moveDirection.y < -0.3f) return "under her feet"; // she stands on it
            Vector3 dir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            if (dir.sqrMagnitude < 1e-4f) return "no horizontal step";
            dir.Normalize();
            // Her intended speed, not the step she made: pressed against a prop she makes no step (moveLength is about 0), and the
            // first test of round 563 pushed nothing in the real level for that reason.
            if (tank == null) TryGetComponent(out tank);
            Vector3 intended = tank != null ? tank.PlanarVelocity : Vector3.zero;
            intended.y = 0f;
            float speed = Mathf.Min(Vector3.Dot(intended, dir) > 0f ? intended.magnitude : 0f, MaxStepSpeed);
            if (speed < 0.05f) return "she does not walk at it";

            Rigidbody body = hit.collider.attachedRigidbody;
            float along = body != null ? Vector3.Dot(body.linearVelocity, dir) : 0f;
            float share = body != null && body.mass > FullPushMass ? FullPushMass / body.mass : 1f;
            need = (speed * SpeedShare - along) * share;
            if (need <= 0.01f) return "it moves fast enough";
            if (!Breakables.Push(hit.collider, dir * need)) return "Breakables.Push said no";
            Pushes++;
            // The pushed prop passes the push on to the light props in its way (PropPushChain).
            Rigidbody moved = hit.collider.attachedRigidbody;
            if (moved != null)
            {
                if (!moved.TryGetComponent(out PropPushChain chain)) chain = moved.gameObject.AddComponent<PropPushChain>();
                chain.Took(dir * Mathf.Max(need, speed * SpeedShare * share));
            }
            return "pushed";
        }
    }
}
