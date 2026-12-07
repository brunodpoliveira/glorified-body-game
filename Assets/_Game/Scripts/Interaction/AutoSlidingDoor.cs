using UnityEngine;
using UnityEngine.AI;
using GlorifiedBody.Audio;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// An automatic sliding door (round 610: the double slides from the main entrance G13b to the stair landing G1, the short way of a
    /// casualty to the wards). The leaves slide apart when Lucy or a figure on the NavMesh stands in the sense box, and they slide shut
    /// when the box is empty. The leaves are out of the NavMesh bake, so a figure paths through the doorway and the door opens for it.
    /// Nothing locks it and nothing breaks it.
    /// </summary>
    public sealed class AutoSlidingDoor : MonoBehaviour
    {
        [Tooltip("The leaves that slide.")]
        public Transform[] leaves = new Transform[0];
        [Tooltip("The move of each leaf from shut to open (world metres).")]
        public Vector3[] openOffsets = new Vector3[0];
        [Tooltip("The sense box, local to this object: its centre and size.")]
        public Vector3 senseCentre = new Vector3(0f, 1.1f, 0f);
        public Vector3 senseSize = new Vector3(3f, 2.2f, 4f);
        [Tooltip("Metres per second of each leaf.")]
        [Min(0.1f)] public float speed = 1.6f;
        [Tooltip("Seconds the door stays open after the box is empty.")]
        [Min(0f)] public float hold = 1.2f;

        public bool IsOpen => wantOpen;
        /// <summary>0 shut, 1 open.</summary>
        public float Openness => openness;

        private Vector3[] shut;
        private float openness, lastSeen = -99f, nextCheck;
        private bool wantOpen;
        private Transform player;
        private readonly Collider[] hits = new Collider[16];

        private void Awake()
        {
            shut = new Vector3[leaves.Length];
            for (int i = 0; i < leaves.Length; i++) if (leaves[i] != null) shut[i] = leaves[i].position;
        }

        private void Update()
        {
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 0.15f;
                if (Someone()) lastSeen = Time.time;
                bool open = Time.time - lastSeen <= hold;
                if (open != wantOpen)
                {
                    wantOpen = open;
                    Sfx.Play(open ? Sfx.GlassDoorOpen : Sfx.GlassDoorClose, transform.TransformPoint(senseCentre), 0.5f);
                }
            }
            float target = wantOpen ? 1f : 0f;
            if (Mathf.Approximately(openness, target)) return;
            float longest = 0.01f;
            foreach (Vector3 o in openOffsets) longest = Mathf.Max(longest, o.magnitude);
            openness = Mathf.MoveTowards(openness, target, speed / longest * Time.deltaTime);
            Place();
        }

        /// <summary>Puts the leaves at the current openness (tests and loads call it after a set).</summary>
        public void Place()
        {
            if (shut == null || shut.Length != leaves.Length) Awake();
            for (int i = 0; i < leaves.Length; i++)
                if (leaves[i] != null && i < openOffsets.Length) leaves[i].position = shut[i] + openOffsets[i] * Mathf.SmoothStep(0f, 1f, openness);
        }

        /// <summary>Opens or shuts at once (a test).</summary>
        public void Snap(bool open)
        {
            wantOpen = open;
            lastSeen = open ? Time.time : -99f;
            openness = open ? 1f : 0f;
            Place();
        }

        private bool Someone()
        {
            Vector3 centre = transform.TransformPoint(senseCentre);
            Vector3 half = Vector3.Scale(senseSize, transform.lossyScale) * 0.5f;
            if (player == null)
            {
                GameObject p = GameObject.FindWithTag("Player");
                if (p != null) player = p.transform;
            }
            if (player != null && Inside(player.position, centre, half)) return true;
            int n = Physics.OverlapBoxNonAlloc(centre, half, hits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                NavMeshAgent agent = hits[i].GetComponentInParent<NavMeshAgent>();
                if (agent != null && agent.isActiveAndEnabled) return true;
            }
            return false;
        }

        private bool Inside(Vector3 p, Vector3 centre, Vector3 half)
        {
            Vector3 d = Quaternion.Inverse(transform.rotation) * (p + Vector3.up * 0.9f - centre);
            return Mathf.Abs(d.x) <= half.x && Mathf.Abs(d.y) <= half.y && Mathf.Abs(d.z) <= half.z;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.35f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(senseCentre, senseSize);
        }
    }
}
