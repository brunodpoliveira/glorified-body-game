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
    /// A door that always has its men (round 785, Bruno: "yes, always four at the door"). When the flag goes up (sector C released),
    /// each spot of the post takes one soldier. The man of the first team who has the spot goes to it when he lives. When he is dead,
    /// a new man with no name appears at the spot: a FlagGate of the spot shows him. So the count at the door is the count of the
    /// spots. The first new man carries the grenade launcher (the gate of the spot with "_new_g"), the others are the plain men of
    /// the spots ("_new").
    ///
    /// Nobody appears and nobody moves in her view: she is not in the post, and the game camera has no line to the place (Unseen).
    /// The room rule of FlagGate and PostReturn (RoomTracker.IsDrawn) is not enough here: both cameras of the security office draw
    /// the foyer, so on the way from the release to the door that rule never let a man move.
    ///
    /// A man at the post forgets her and holds it (SoldierBrain.Calm, LeashUntil): he fights when she comes into the post, or when
    /// he is hurt. A man who held the post and died there gets no successor: after this fight no more soldiers come. The flags of
    /// the spots are in the save, so a load gives the same men at the same spots.
    /// </summary>
    public sealed class DoorPost : MonoBehaviour
    {
        [Tooltip("The flag that fills the post (sector C released).")]
        public string flag = "";
        [Tooltip("The parent of the first team (the [Figures] of their room).")]
        public Transform figures;
        [Tooltip("The man of the first team for each spot, by name under the parent.")]
        public string[] names = new string[0];
        [Tooltip("The post room.")]
        public Room post;
        [Tooltip("The spots (world) and the way each man faces (yaw).")]
        public Vector3[] spots = new Vector3[0];
        public float[] yaws = new float[0];
        [Tooltip("The start of the flags of a spot: + the number of the spot + _held, _new or _new_g.")]
        public string spotFlag = "";
        [Tooltip("Up when the first new man came: he carries the grenade launcher.")]
        public string grenadierFlag = "";

        public const string Held = "_held", New = "_new", NewGrenadier = "_new_g";
        public const float CheckGap = 0.25f;

        /// <summary>The men of the first team moved to their spots in this session (the tests).</summary>
        public int Moved { get; private set; }
        /// <summary>The new men this component called in this session (the tests).</summary>
        public int Called { get; private set; }
        /// <summary>The checks that waited because she could see the place (the tests).</summary>
        public int Waits { get; private set; }
        /// <summary>Every spot has its man, or had him.</summary>
        public bool Done { get; private set; }

        private bool[] placed;
        private float nextCheck;

        private void Update()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + CheckGap;
            if (string.IsNullOrEmpty(flag) || !StoryFlags.Has(flag) || post == null) return;
            if (placed == null || placed.Length != spots.Length) placed = new bool[spots.Length];
            bool all = true;
            for (int i = 0; i < spots.Length; i++)
                if (!Handle(i)) all = false;
            Done = all;
        }

        /// <summary>True when the spot needs nothing more.</summary>
        private bool Handle(int i)
        {
            string key = spotFlag + i;
            if (StoryFlags.Has(key + New) || StoryFlags.Has(key + NewGrenadier)) return true; // a new man has the spot
            Transform t = figures != null && i < names.Length ? figures.Find(names[i]) : null;
            if (t == null) return false; // his marker has not become the figure yet
            SoldierBrain brain = t.GetComponent<SoldierBrain>();
            Health health = t.GetComponent<Health>();
            bool dead = (health != null && health.IsDead) || (brain != null && brain.Current == SoldierBrain.Phase.Dead);
            if (dead)
            {
                if (StoryFlags.Has(key + Held)) return true; // he held the door and died there: nobody comes after this fight
                if (!Unseen(spots[i])) { Waits++; return false; }
                bool first = !StoryFlags.Has(grenadierFlag);
                if (first) StoryFlags.Raise(grenadierFlag);
                StoryFlags.Raise(key + (first ? NewGrenadier : New));
                Called++;
                RunTelemetry.Event("door_post", $"new man at spot {i}{(first ? " (grenade launcher)" : "")}");
                return true;
            }
            if (brain == null || placed[i]) return true;
            if (brain.IsDominated) return false; // she holds his mind: later
            if (post.Contains(t.position))
            {
                // He is at the door already (the hunt took him there): he holds it from where he stands.
                brain.LeashUntil(post, "");
                StoryFlags.Raise(key + Held);
                placed[i] = true;
                return true;
            }
            if (!Unseen(t.position) || !Unseen(spots[i])) { Waits++; return false; }
            Vector3 spot = spots[i];
            brain.Calm(flag); // the flag is up, so the calm ends at once: he is unaware, not passive
            NavMeshAgent agent = t.GetComponent<NavMeshAgent>();
            if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) spot = hit.position;
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Warp(spot);
            else t.position = spot;
            t.rotation = Quaternion.Euler(0f, i < yaws.Length ? yaws[i] : t.eulerAngles.y, 0f);
            brain.LeashUntil(post, "");
            StoryFlags.Raise(key + Held);
            placed[i] = true;
            Moved++;
            RunTelemetry.Event("door_post", $"{t.name}>{post.id} spot {i}");
            return true;
        }

        /// <summary>
        /// She cannot see a standing figure at this place: she is not in the post and not in the room of the place, and that room is
        /// not drawn, or the game camera has no line to the figure (its feet, hips, head and shoulders: out of the frame, or a solid
        /// between).
        /// </summary>
        public bool Unseen(Vector3 feet)
        {
            Room hers = RoomTracker.Current;
            if (hers == null || hers == post) return false;
            Room at = Room.At(feet + Vector3.up * 0.1f);
            if (at == hers) return false;
            if (at != null && !RoomTracker.IsDrawn(at)) return true;
            return !InView(Camera.main, feet);
        }

        /// <summary>The camera has a line to a standing figure at this place (also for the level check in the editor).</summary>
        public static bool InView(Camera cam, Vector3 feet)
        {
            if (cam == null) return true;
            return InView(cam.transform.position, cam.transform.rotation, cam.fieldOfView, cam.aspect, feet);
        }

        public static bool InView(Vector3 eye, Quaternion look, float fieldOfView, float aspect, Vector3 feet)
        {
            Vector3 right = look * Vector3.right;
            float tanY = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.06f, tanX = tanY * aspect; // 6 % past the edge of the frame
            int mask = LayerMask.GetMask("Default");
            foreach (Vector3 p in new[]
                     {
                         feet + Vector3.up * 0.12f, feet + Vector3.up * 0.95f, feet + Vector3.up * 1.72f,
                         feet + Vector3.up * 1.4f + right * 0.28f, feet + Vector3.up * 1.4f - right * 0.28f,
                     })
            {
                Vector3 local = Quaternion.Inverse(look) * (p - eye);
                if (local.z <= 0.05f || Mathf.Abs(local.x) > local.z * tanX || Mathf.Abs(local.y) > local.z * tanY) continue;
                if (!Physics.Linecast(eye, p, mask, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }
    }
}
