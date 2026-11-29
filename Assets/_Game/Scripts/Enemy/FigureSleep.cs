using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Core;
using GlorifiedBody.Rooms;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The figures far from her sleep (round 473; the fight test of round 472: the 44 AI figures of the level ran their AI, their
    /// animator, their gun and their body every frame, wherever she was). Four times a second each figure (HitReactions.All) is
    /// checked. A figure sleeps when it is alive and calm (a soldier idle and not alerted, a civilian idle, a patient not alerted, none
    /// dominated, no Sleeper) and its room is far: not her room, not next to her room, not drawn by the camera of the moment. Asleep,
    /// its animator, its Invector motor and FSM, and its per-frame parts (gun, hit reactions, care, choke, tremble, cable) are off, and
    /// its body is kinematic. Its brain stays on, so a noise or an alarm still reaches it, and the next check wakes it. Waking puts back
    /// only what the sleep turned off. A figure that died asleep gets back all but its animator and its body (its death owns them).
    /// GB_FIGURE_SLEEP=0 turns it off (the tests).
    /// </summary>
    [DefaultExecutionOrder(650)]
    public sealed class FigureSleep : MonoBehaviour
    {
        public static bool Enabled = true;
        public static int Asleep { get; private set; }
        public static int Wakes { get; private set; }

        private const float Every = 0.25f;

        private sealed class Sleeping
        {
            public readonly List<Behaviour> off = new List<Behaviour>();
            public Rigidbody body;
        }

        private readonly Dictionary<HitReactions, Sleeping> asleep = new Dictionary<HitReactions, Sleeping>();
        private readonly List<HitReactions> gone = new List<HitReactions>();
        private readonly List<Behaviour> parts = new List<Behaviour>();
        private float next;

        private void Awake()
        {
            if (System.Environment.GetEnvironmentVariable("GB_FIGURE_SLEEP") == "0") Enabled = false;
            Asleep = 0;
            Wakes = 0;
        }

        private void Update()
        {
            if (Time.time < next) return;
            next = Time.time + Every;
            Room her = RoomTracker.Current;
            foreach (HitReactions f in HitReactions.All)
            {
                if (f == null) continue;
                bool dead = f.TryGetComponent(out Health h) && h.IsDead;
                bool sleep = Enabled && her != null && !dead && f.gameObject.activeInHierarchy && Calm(f) && Far(f, her) && !Stirred(f);
                if (sleep && !asleep.ContainsKey(f)) Sleep(f);
                else if (!sleep && asleep.ContainsKey(f)) Wake(f, dead);
            }
            gone.Clear();
            foreach (HitReactions f in asleep.Keys) if (f == null) gone.Add(f);
            foreach (HitReactions f in gone) asleep.Remove(f);
            Asleep = asleep.Count;
        }

        private void OnDisable()
        {
            foreach (KeyValuePair<HitReactions, Sleeping> p in new List<KeyValuePair<HitReactions, Sleeping>>(asleep))
                if (p.Key != null) Wake(p.Key, p.Key.TryGetComponent(out Health h) && h.IsDead);
            asleep.Clear();
            Asleep = 0;
        }

        /// <summary>
        /// Round 477: other code turned a sleeping part on again (an alert that starts the AI motor another way): the figure wakes, body and
        /// all, or the motor runs on a kinematic body ("Setting linear velocity of a kinematic body", 4,445 times in one run).
        /// </summary>
        private bool Stirred(HitReactions f)
        {
            if (awakeUntil.TryGetValue(f, out float until) && Time.time < until) return true; // stirred a moment ago: it stays awake
            if (!asleep.TryGetValue(f, out Sleeping s)) return false;
            foreach (Behaviour b in s.off)
                if (b != null && b.enabled) { awakeUntil[f] = Time.time + 10f; return true; }
            return false;
        }

        private readonly Dictionary<HitReactions, float> awakeUntil = new Dictionary<HitReactions, float>();

        private static bool Far(HitReactions f, Room her)
        {
            Room room = Room.At(f.transform.position + Vector3.up * 0.1f);
            if (room == null || room == her) return false;
            if (her.IsNeighbour(room.id) || room.IsNeighbour(her.id)) return false;
            return !RoomTracker.IsDrawn(room);
        }

        private static bool Calm(HitReactions f)
        {
            if (f.TryGetComponent(out Sleeper sleeper) && sleeper.enabled) return false;
            if (f.TryGetComponent(out SoldierBrain s)) return s.Current == SoldierBrain.Phase.Idle && !s.Alerted && !s.Engaged && !s.IsDominated;
            if (f.TryGetComponent(out CivilianBrain c)) return c.Current == CivilianBrain.Phase.Idle && c.Mind == null && !c.Retreating;
            if (f.TryGetComponent(out PatientBrain p)) return !p.Alerted && !p.Frightened;
            return false;
        }

        private static bool Sleeps(Behaviour b) =>
            b is Animator || b is Invector.vCharacterController.AI.vAIMotor || b is Invector.vCharacterController.AI.FSMBehaviour.vFSMBehaviourController
            || b is HitReactions || b is CorpseCare || b is ChokeHold || b is Tremble || b is GunCable;
        // Not EnemyGun (the gun-hold audit, 2026-11-28): asleep, it keeps the gun in the hand and waits while the animator is off.

        private void Sleep(HitReactions f)
        {
            // Never before the gun is in the hand: a figure asleep from the load had its gun at its feet.
            if (f.TryGetComponent(out EnemyGun gun))
            {
                if (gun.Poses < 3) return;
                gun.Asleep = true;
            }
            var s = new Sleeping();
            parts.Clear();
            f.GetComponentsInChildren(false, parts);
            foreach (Behaviour b in parts)
                if (b != null && b.enabled && Sleeps(b)) { b.enabled = false; s.off.Add(b); }
            if (f.TryGetComponent(out Rigidbody body) && !body.isKinematic) { body.isKinematic = true; s.body = body; }
            asleep[f] = s;
        }

        private void Wake(HitReactions f, bool dead)
        {
            if (!asleep.TryGetValue(f, out Sleeping s)) return;
            asleep.Remove(f);
            if (f.TryGetComponent(out EnemyGun gun)) gun.Asleep = false;
            // A figure that died asleep gets back neither its animator (its death owns it) nor its AI (it needs none).
            foreach (Behaviour b in s.off)
                if (b != null && !(dead && (b is Animator || b is Invector.vCharacterController.AI.vAIMotor || b is Invector.vCharacterController.AI.FSMBehaviour.vFSMBehaviourController))) b.enabled = true;
            if (s.body != null && !dead) s.body.isKinematic = false;
            Wakes++;
        }
    }
}
