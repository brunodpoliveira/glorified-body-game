using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The lock of the Dining Hall G18 (rounds 569 and 570, DEMO_PLAN §10.5d): when she crosses into the hall, the steel shutters drop
    /// over its doorways (RollerShutter), and they stay down until she throws the breaker on the mezzanine (upFlag). She cannot run from
    /// the set piece, and no figure from outside paths in. The drop waits until she stands clear of every shutter and no body stands in a
    /// doorway; after maxWait seconds in the hall a figure still in a doorway is moved out to the far side, and the shutters drop.
    /// A safety valve against a softlock: with the shutters down, if she is out of the locked rooms for valveSeconds (a teleport, a debug
    /// start), upFlag goes up. The set piece does not end with the breaker: the soldiers left alive keep fighting.
    /// </summary>
    public sealed class HallLock : MonoBehaviour
    {
        public string roomId = "G18";
        [Tooltip("The rooms the lock holds her in (the hall, the dock off it, G21, and the two rooms off the hall, G22 and G23: round 729).")]
        public string[] lockedRooms = { "G18", "G21", "G22", "G23" };
        public RollerShutter[] shutters = new RollerShutter[0];
        public string downFlag = "g18_shutters_down";
        public string upFlag = "g18_breaker_on";
        [Tooltip("How far she stands from every shutter's doorway before it drops (m).")]
        public float clearance = 1.2f;
        [Tooltip("Seconds in the hall before a figure in a doorway is moved out and the shutters drop all the same.")]
        public float maxWait = 4f;
        public float valveSeconds = 3f;

        /// <summary>The figures moved out of a doorway at the drop (the tests).</summary>
        public int Moved { get; private set; }
        /// <summary>True when the safety valve raised upFlag.</summary>
        public bool Valved { get; private set; }

        private float inSince = -1f, outSince = -1f;
        private Transform her;

        private Transform Her
        {
            get
            {
                if (her == null) { GameObject p = GameObject.FindWithTag("Player"); her = p != null ? p.transform : null; }
                return her;
            }
        }

        private void Update()
        {
            if (Her == null || Time.deltaTime <= 0f) return;
            bool down = StoryFlags.Has(downFlag), up = StoryFlags.Has(upFlag);
            if (up) return;
            if (!down)
            {
                if (RoomTracker.CurrentId != roomId) { inSince = -1f; return; }
                if (inSince < 0f) inSince = Time.time;
                if (shutters.Any(s => s != null && Distance(s, Her.position) < clearance)) return;
                bool waited = Time.time - inSince >= maxWait;
                if (!waited && shutters.Any(s => s != null && Blocked(s))) return;
                if (waited) foreach (RollerShutter s in shutters) if (s != null) ClearDoorway(s);
                StoryFlags.Raise(downFlag);
                RunTelemetry.Event("hall_lock", $"{roomId}: the shutters drop ({Moved} moved out of a doorway)");
                return;
            }
            // Down: the valve. She can only be out of the locked rooms by a teleport or a debug start.
            bool inside = lockedRooms.Contains(RoomTracker.CurrentId);
            if (inside || RoomTracker.Current == null) { outSince = -1f; return; }
            if (outSince < 0f) outSince = Time.time;
            if (Time.time - outSince < valveSeconds) return;
            Valved = true;
            StoryFlags.Raise(upFlag);
            RunTelemetry.Event("hall_lock_valve", $"{roomId}: she was out in {RoomTracker.CurrentId} with the shutters down; they go up");
        }

        /// <summary>Her distance on the floor from the shutter's doorway (a segment along the shutter's x).</summary>
        public static float Distance(RollerShutter s, Vector3 p)
        {
            Vector3 local = s.transform.InverseTransformPoint(p);
            float along = Mathf.Max(0f, Mathf.Abs(local.x) - s.HalfWidth);
            return new Vector2(along, local.z).magnitude;
        }

        private static readonly Collider[] hits = new Collider[16];

        private static int Overlap(RollerShutter s)
        {
            int mask = LayerMask.GetMask("Player", "Enemy", "BodyPart");
            Transform t = s.transform;
            Vector3 half = new Vector3(s.HalfWidth, 1.1f, 0.45f);
            return Physics.OverlapBoxNonAlloc(t.position + Vector3.up * 1.15f, half, hits, t.rotation, mask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>A body in the doorway under the shutter.</summary>
        public static bool Blocked(RollerShutter s) => Overlap(s) > 0;

        /// <summary>Moves every figure in the doorway out to the side away from the hall (the shutter's -z).</summary>
        private void ClearDoorway(RollerShutter s)
        {
            int n = Overlap(s);
            for (int i = 0; i < n; i++)
            {
                if (hits[i] == null || hits[i].CompareTag("Player")) continue;
                NavMeshAgent agent = hits[i].GetComponentInParent<NavMeshAgent>();
                if (agent == null) continue;
                Transform t = s.transform;
                Vector3 local = t.InverseTransformPoint(agent.transform.position);
                Vector3 to = t.TransformPoint(new Vector3(local.x, 0f, -1.3f));
                if (NavMesh.SamplePosition(to, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) to = hit.position;
                agent.Warp(to);
                Moved++;
            }
        }
    }
}
