using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// A sleeper of the cold room W16 (DEMO_PLAN §10.5c, CANON rounds 187 to 194): asleep in its pod (or the hybrid in the hatch bay of
    /// the centre machine) until the trap wakes it (ColdTrap). Awake, it walks at her and strikes at arm's length. The patients are
    /// zombies: civilians for the HP rule, one power kills each (low HP). The hybrid is larger, harder and talks: her ten phrases
    /// from barks.csv under the enemy cryo_hybrid. A simple brain of its own (no Invector AI): the hybrid's rig has no FSM yet.
    /// The numbers are PROPOSED.
    /// It leaps out of its place onto the floor when it wakes (round 553: the hybrid stands in the hatch bay, 0.9 m over the floor
    /// and inside the machine's solid; the snap to the NavMesh was a jump cut). A jammed fire door holds it (IDoorWaiter, DEMO_PLAN
    /// §10.5c, round 188: "The hybrid cannot break the locked door: it bangs on it, and the door holds"). The NavMesh agent moved it
    /// through the shut leaf before: the leaf does not carve the NavMesh.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class Sleeper : MonoBehaviour, IDoorWaiter
    {
        /// <summary>Seconds of the leap out of its place, and its top over the straight line (PROPOSED).</summary>
        public const float LeapSeconds = 0.55f, LeapArc = 0.45f;
        [Tooltip("The bark group of barks.csv (cryo_hybrid). Empty: no words (the zombies).")]
        public string barkGroup = "";
        public float damage = 6f, reach = 1.3f, strikeSeconds = 1.5f, speed = 1.4f;
        [Tooltip("The asleep look (the posed patient in the pod): hidden when it wakes.")]
        public GameObject asleepLook;
        [Tooltip("A story flag raised when it wakes (round 673: w16_hybrid_awake turns the close-up of W16 off for good). Empty: none.")]
        public string wakeFlag = "";

        public bool IsAwake { get; private set; }
        public int Strikes { get; private set; }
        /// <summary>Where it stood asleep, and the floor point it leapt to (the tests).</summary>
        public Vector3 WokeAt { get; private set; }
        public Vector3 LandedAt { get; private set; }
        /// <summary>In the leap out of its place: no hunt, no strike.</summary>
        public bool Leaping { get; private set; }
        /// <summary>A jammed door holds it now (FireDoor), and its bangs on doors so far.</summary>
        public bool AtDoor => Time.time < doorUntil;
        public int Bangs { get; private set; }

        private NavMeshAgent agent;
        private Health health;
        private Animator animator;
        private Transform her;
        private Health herHealth;
        private float nextStrike, nextHunt, doorUntil;
        private Vector3 doorPoint;
        private bool down;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            animator = GetComponentInChildren<Animator>();
            agent.enabled = false;
        }

        /// <summary>It breaks out: on the NavMesh, at her.</summary>
        public void Wake()
        {
            if (IsAwake || (health != null && health.IsDead)) return;
            IsAwake = true;
            if (!string.IsNullOrEmpty(wakeFlag)) GlorifiedBody.Saving.StoryFlags.Raise(wakeFlag);
            if (asleepLook != null) asleepLook.SetActive(false);
            gameObject.SetActive(true);
            WokeAt = LandedAt = transform.position;
            if (health != null) GlorifiedBody.Audio.AudioHost.Equip(health);
            Say("spots her");
            RunTelemetry.Event("sleeper_wakes", name);
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas)) LandedAt = hit.position;
            if (Vector3.Distance(LandedAt, WokeAt) > 0.3f && isActiveAndEnabled) StartCoroutine(Leap(WokeAt, LandedAt));
            else { transform.position = LandedAt; Hunt(); }
        }

        /// <summary>Out of its place to the floor in one arc, facing the way it goes; then the hunt.</summary>
        private IEnumerator Leap(Vector3 from, Vector3 to)
        {
            Leaping = true;
            Vector3 flat = to - from; flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat.normalized);
            RunTelemetry.Event("sleeper_leaps", $"{name}:{Vector3.Distance(from, to):0.00} m");
            for (float t = 0f; t < 1f; )
            {
                t = Mathf.Min(1f, t + Time.deltaTime / LeapSeconds);
                if (down) { Leaping = false; yield break; }
                transform.position = Vector3.Lerp(from, to, t) + Vector3.up * (LeapArc * 4f * t * (1f - t));
                yield return null;
            }
            transform.position = to;
            Leaping = false;
            if (!down) Hunt();
        }

        private void Hunt()
        {
            agent.enabled = true;
            agent.speed = speed;
            agent.stoppingDistance = reach * 0.8f;
            nextStrike = Time.time + 1f;
            nextHunt = 0f;
        }

        // ── A jammed fire door (FireDoor) ─────────────────────────────

        public bool Hunting => IsAwake && !down && !Leaping && (health == null || !health.IsDead);
        public Vector3 Quarry => her != null ? her.position : transform.position;
        /// <summary>The sleepers and the hybrid break no door (round 188).</summary>
        public bool CanBreach => false;
        public bool IsHeavy => !string.IsNullOrEmpty(barkGroup);

        public void WaitAtDoor(Vector3 door, float seconds)
        {
            if (down) return;
            doorPoint = door;
            if (seconds <= 0f)
            {
                doorUntil = 0f;
                if (agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
                return;
            }
            if (!AtDoor)
            {
                Say("goes for the door");
                RunTelemetry.Event("sleeper_at_door", name);
            }
            doorUntil = Mathf.Max(doorUntil, Time.time + seconds);
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
        }

        public void SwingAtDoor()
        {
            if (down) return;
            Bangs++;
        }

        public void Say(string situation)
        {
            if (!string.IsNullOrEmpty(barkGroup) && IsAwake && !down) BarkBook.SayAs(gameObject, barkGroup, situation, 2.4f);
        }

        private bool FindHer()
        {
            if (her != null) return true;
            GameObject p = GameObject.FindWithTag("Player");
            if (p == null) return false;
            her = p.transform;
            herHealth = p.GetComponentInChildren<Health>();
            return true;
        }

        private void Update()
        {
            if (!IsAwake || down) return;
            if (health != null && health.IsDead) { Fall(); return; }
            if (Leaping || !FindHer() || !agent.isOnNavMesh) return;
            if (AtDoor)
            {
                // The door holds it: it stands at the leaf, faces it and bangs (FireDoor counts the bangs and plays them).
                if (animator != null) animator.SetFloat("Speed", 0f);
                Vector3 toDoor = doorPoint - transform.position; toDoor.y = 0f;
                if (toDoor.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toDoor), Time.deltaTime * 6f);
                return;
            }
            if (agent.isStopped) agent.isStopped = false;
            if (Time.time >= nextHunt)
            {
                nextHunt = Time.time + 0.3f;
                agent.SetDestination(her.position);
            }
            if (animator != null) animator.SetFloat("Speed", agent.velocity.magnitude);
            Vector3 to = her.position - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f && to.magnitude < reach * 2f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 6f);
            if (to.magnitude <= reach && Time.time >= nextStrike && herHealth != null && !herHealth.IsDead)
            {
                nextStrike = Time.time + strikeSeconds;
                Strikes++;
                herHealth.TakeDamage(damage);
                GlorifiedBody.Audio.Sfx.Play(GlorifiedBody.Audio.Sfx.FleshHit, her.position + Vector3.up, 0.7f);
                Say("lunges");
                RunTelemetry.Event("sleeper_strikes", name);
            }
        }

        /// <summary>Dead: it drops where it stands (no ragdoll on these rigs yet).</summary>
        private void Fall()
        {
            down = true;
            if (agent.enabled) agent.enabled = false;
            if (animator != null) animator.enabled = false;
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
            transform.rotation = Quaternion.Euler(-90f, transform.eulerAngles.y, 0f);
            transform.position += Vector3.up * 0.25f;
            RunTelemetry.Event("sleeper_dies", name);
        }
    }
}
