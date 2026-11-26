using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Interaction
{
    /// <summary>A thing the hand truck can carry: a statue copy (its root is FootBelow over its foot). While it rides, its solids and its body are off.</summary>
    public sealed class HandTruckLoad : MonoBehaviour
    {
        [Tooltip("How far the foot is under this object, metres.")]
        public float footBelow = 0.9f;
        public float Radius = 0.35f;

        private static readonly List<HandTruckLoad> all = new List<HandTruckLoad>();
        public static IReadOnlyList<HandTruckLoad> All => all;
        public HandTruck On { get; private set; }

        private Collider[] solids;
        private Rigidbody body;
        private bool wasKinematic;
        private UnityEngine.AI.NavMeshObstacle hole;

        private void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        private void OnDisable() => all.Remove(this);

        public void Take(HandTruck truck)
        {
            On = truck;
            body = GetComponent<Rigidbody>();
            hole = GetComponent<UnityEngine.AI.NavMeshObstacle>();
            solids = GetComponentsInChildren<Collider>();
            foreach (Collider c in solids) if (c != null) c.enabled = false;
            if (body != null)
            {
                wasKinematic = body.isKinematic;
                if (!wasKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
                body.isKinematic = true;
            }
            if (hole != null) hole.enabled = false;
        }

        public void Ride(Vector3 plate, Quaternion turn)
        {
            Quaternion face = turn * Quaternion.Euler(0f, 180f, 0f); // its face to her
            transform.SetPositionAndRotation(plate + turn * Vector3.up * footBelow, face);
        }

        public void Release(Vector3 at, float yaw)
        {
            On = null;
            float y = at.y;
            if (Physics.Raycast(at + Vector3.up, Vector3.down, out RaycastHit hit, 3f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) y = hit.point.y;
            Quaternion turn = Quaternion.Euler(0f, Mathf.Round(yaw / 90f) * 90f, 0f);
            Vector3 place = new Vector3(at.x, y + footBelow + 0.01f, at.z);
            transform.SetPositionAndRotation(place, turn);
            foreach (Collider c in solids) if (c != null) c.enabled = true;
            if (body != null)
            {
                body.position = place;
                body.rotation = turn;
                body.isKinematic = wasKinematic;
            }
            if (hole != null) hole.enabled = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => all.Clear();
    }
}
