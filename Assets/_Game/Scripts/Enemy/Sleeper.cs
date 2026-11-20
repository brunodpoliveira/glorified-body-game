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
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class Sleeper : MonoBehaviour
    {
        [Tooltip("The bark group of barks.csv (cryo_hybrid). Empty: no words (the zombies).")]
        public string barkGroup = "";
        public float damage = 6f, reach = 1.3f, strikeSeconds = 1.5f, speed = 1.4f;
        [Tooltip("The asleep look (the posed patient in the pod): hidden when it wakes.")]
        public GameObject asleepLook;

        public bool IsAwake { get; private set; }
        public int Strikes { get; private set; }

        private NavMeshAgent agent;
        private Health health;
        private Animator animator;
        private Transform her;
        private Health herHealth;
        private float nextStrike, nextHunt;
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
            if (asleepLook != null) asleepLook.SetActive(false);
            gameObject.SetActive(true);
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas)) transform.position = hit.position;
            agent.enabled = true;
            agent.speed = speed;
            agent.stoppingDistance = reach * 0.8f;
            nextStrike = Time.time + 1f;
            if (health != null) GlorifiedBody.Audio.AudioHost.Equip(health);
            Say("spots her");
            RunTelemetry.Event("sleeper_wakes", name);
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
            if (!FindHer() || !agent.isOnNavMesh) return;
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
