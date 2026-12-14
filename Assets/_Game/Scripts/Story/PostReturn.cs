using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using UnityEngine;
using UnityEngine.AI;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// Guards go back to their post when a story flag goes up (round 732, item 4, CANON: after the PA call 1B, "the guards of W5 who are
    /// still alive go to the post W13 and wait there. They hold their posts and do not hunt"). When the flag is up, each named figure that
    /// still lives (and that mk_edgar does not hold) moves to its spot in the post room. It moves only where she cannot see it: its room and
    /// the post are not drawn (as FlagGate). There it forgets her (SoldierBrain.Calm, which ends at once because the flag is up) and holds the
    /// post (SoldierBrain.LeashUntil): it fights only when she comes into the post, or when it is hurt. A dead one stays dead where it fell.
    /// A load with the flag up moves the living ones again.
    /// </summary>
    public sealed class PostReturn : MonoBehaviour
    {
        [Tooltip("The flag that sends them to the post (the PA call 1B).")]
        public string flag = "";
        [Tooltip("The parent of the figures (the [Figures] of their room).")]
        public Transform figures;
        [Tooltip("The figures, by name under the parent.")]
        public string[] names = new string[0];
        [Tooltip("The post room.")]
        public Room post;
        [Tooltip("The spot of each figure in the post (world), and the way it faces (yaw).")]
        public Vector3[] spots = new Vector3[0];
        public float[] yaws = new float[0];
        [Tooltip("The post ends when this flag goes up. Empty: it never ends.")]
        public string untilFlag = "";

        public const float CheckGap = 0.25f;

        /// <summary>The figures moved to the post (the tests).</summary>
        public int Moved { get; private set; }
        /// <summary>The figures found dead when the flag went up, or later before the move (the tests).</summary>
        public int FoundDead { get; private set; }
        /// <summary>Every named figure is moved or dead.</summary>
        public bool Done { get; private set; }

        private bool[] handled;
        private float nextCheck;

        private void Update()
        {
            if (Done || Time.time < nextCheck) return;
            nextCheck = Time.time + CheckGap;
            if (string.IsNullOrEmpty(flag) || !StoryFlags.Has(flag) || figures == null || post == null) return;
            if (handled == null || handled.Length != names.Length) handled = new bool[names.Length];
            bool all = true;
            for (int i = 0; i < names.Length; i++)
            {
                if (handled[i]) continue;
                if (!Handle(i)) all = false;
            }
            Done = all;
        }

        /// <summary>True when the figure needs nothing more: moved, or dead.</summary>
        private bool Handle(int i)
        {
            Transform t = figures.Find(names[i]);
            if (t == null) return false; // its marker has not become the figure yet
            Health health = t.GetComponent<Health>();
            if (health != null && health.IsDead) { handled[i] = true; FoundDead++; return true; }
            SoldierBrain brain = t.GetComponent<SoldierBrain>();
            if (brain == null) { handled[i] = true; return true; }
            if (brain.Current == SoldierBrain.Phase.Dead) { handled[i] = true; FoundDead++; return true; }
            if (brain.IsDominated) return false; // she holds his mind: later
            Room at = Room.At(t.position + Vector3.up * 0.1f);
            if ((at != null && RoomTracker.IsDrawn(at)) || RoomTracker.IsDrawn(post)) return false; // never in her view
            Vector3 spot = i < spots.Length ? spots[i] : post.Centre;
            float yaw = i < yaws.Length ? yaws[i] : t.eulerAngles.y;
            brain.Calm(flag);
            NavMeshAgent agent = t.GetComponent<NavMeshAgent>();
            if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) spot = hit.position;
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Warp(spot);
            else t.position = spot;
            t.rotation = Quaternion.Euler(0f, yaw, 0f);
            brain.LeashUntil(post, untilFlag);
            handled[i] = true;
            Moved++;
            RunTelemetry.Event("post_return", $"{t.name}>{post.id}");
            return true;
        }
    }
}
