using UnityEngine;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Rooms;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Boss
{
    /// <summary>
    /// The grabbers of the dust tunnel U0 (DEMO_PLAN §6, beat 23h, round 778: "two grabbers of the brain reach out of the
    /// walls"). While she is in the room, each mouth sends a grabber at her place, one after the other, as in the brain
    /// fight: the tell at the mouth, the lunge at the place she stood on. A grabber that takes her holds her a moment and
    /// hurts her. A hit of hers sends it back. No brain fight is needed. The numbers are PROPOSED.
    /// </summary>
    public sealed class TunnelGrabbers : MonoBehaviour
    {
        public Transform[] mouths = new Transform[0];
        public string roomId = "U0";
        public Material flesh;
        [Min(0f)] public float first = 1.2f;
        [Min(0.5f)] public float every = 4.5f;
        [Min(0.1f)] public float windup = 0.7f;
        [Min(0.1f)] public float reach = 0.45f;
        [Min(0.1f)] public float pin = 1.4f;
        [Min(0f)] public float damage = 8f;
        [Min(1f)] public float range = 7f;

        /// <summary>The grabbers it sent, and the holds that hurt her (the tests).</summary>
        public int Sent { get; private set; }
        public int Holds { get; private set; }

        private Grabber[] active = new Grabber[0];
        private bool[] wasActive = new bool[0], hurt = new bool[0];
        private float[] next = new float[0];
        private Transform her;
        private Health herHealth;
        private bool inRoom;

        private void Awake()
        {
            int n = mouths.Length;
            active = new Grabber[n];
            wasActive = new bool[n];
            hurt = new bool[n];
            next = new float[n];
        }

        private void Update()
        {
            if (mouths.Length == 0 || Time.deltaTime <= 0f) return;
            if (her == null)
            {
                GameObject p = GameObject.FindWithTag("Player");
                if (p == null) return;
                her = p.transform;
                herHealth = p.GetComponent<Health>();
            }
            Room at = RoomTracker.Current;
            bool here = at != null && at.id == roomId && (herHealth == null || !herHealth.IsDead);
            if (here && !inRoom)
                for (int i = 0; i < next.Length; i++) next[i] = Time.time + first + i * every * 0.5f;
            inRoom = here;

            for (int i = 0; i < mouths.Length; i++)
            {
                if (active[i] != null)
                {
                    if (active[i].Holding && !hurt[i])
                    {
                        hurt[i] = true;
                        Holds++;
                        if (herHealth != null && damage > 0f) herHealth.TakeDamage(DifficultyManager.EnemyDamage(damage));
                        RunTelemetry.Event("tunnel_grabber_holds", name + ":" + i);
                    }
                    continue;
                }
                if (wasActive[i]) { wasActive[i] = false; next[i] = Time.time + every; }
                if (!here || mouths[i] == null || Time.time < next[i]) continue;
                if (Vector3.Distance(mouths[i].position, her.position) > range) continue;
                active[i] = Grabber.Create(null, mouths[i].position, her, windup, reach, pin, flesh);
                wasActive[i] = true;
                hurt[i] = false;
                Sent++;
            }
        }
    }
}
