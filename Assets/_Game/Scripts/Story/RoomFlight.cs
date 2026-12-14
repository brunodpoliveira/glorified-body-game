using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The flight of the unarmed staff from a room (the gallery H7, rounds 569 and 570: "a number of scientists run away in fear"; "the
    /// scientists who run away in fear go out through the fire door to H8, ahead of her. The door shuts behind them").
    /// When she first stands in the room, every figure under the group panics and runs to its own spot in the next room (CivilianBrain:
    /// the fixed first run set on its marker, EnemySpawn.escapeTo; the stock fear barks). When each of them that lives is through, or
    /// after shutAfter seconds, shutFlag goes up: the fire door's jamFlag shuts it behind them (it waits while a body stands in the
    /// doorway). When the door is shut and she is not in the next room, the ones in it go (they went on through the office), and goneFlag
    /// goes up. A save keeps the flags: at a load with goneFlag up, the group stays gone. The armed figures of the room are not in the
    /// group and fight as before.
    /// </summary>
    public sealed class RoomFlight : MonoBehaviour
    {
        public string roomId = "H7";
        public string toRoom = "H8";
        [Tooltip("The figures that run (EnemySpawn markers under it; the figures take their places at the load).")]
        public Transform group;
        [Tooltip("The fire door between the rooms: shutFlag is in its jamFlag.")]
        public FireDoor door;
        public string startFlag = "hold_h7_flight";
        public string shutFlag = "hold_h7_flight_shut";
        public string goneFlag = "hold_h7_fled";
        [Min(1f)] public float shutAfter = 14f;
        [Tooltip("Seconds the door may stay open after the shut flag with a figure in its doorway: then the figure is moved out (T84: a runner that cowered at the door, or a guard of the fight, held it open).")]
        [Min(0.5f)] public float clearAfter = ClearAfter;
        public const float ClearAfter = 2f;
        /// <summary>The figures moved out of the doorway (tests).</summary>
        public int Cleared { get; private set; }
        [Tooltip("The runners start one after the other, this far apart (s), so they do not reach the doorway at once (T84).")]
        [Min(0f)] public float startGap = StartGap;
        /// <summary>The time between two runners' starts (s), and the avoidance priority of the first one (NavMeshAgent: lower goes first).</summary>
        public const float StartGap = 0.4f;
        public const int FirstPriority = 30, PriorityStep = 6;

        public enum Phase { Waiting, Running, Shutting, Done }
        public Phase Current { get; private set; } = Phase.Waiting;
        /// <summary>How many went on through (hidden) at the end; the tests read it.</summary>
        public int Gone { get; private set; }
        /// <summary>How many ran at the start; the tests read it.</summary>
        public int Ran { get; private set; }

        private float startedAt, shutSince;
        private static readonly Collider[] inWay = new Collider[16];
        private readonly List<CivilianBrain> queue = new List<CivilianBrain>();
        private float nextStart;

        public IEnumerable<CivilianBrain> Runners()
        {
            if (group == null) yield break;
            foreach (CivilianBrain b in group.GetComponentsInChildren<CivilianBrain>(true)) yield return b;
        }

        private System.Collections.IEnumerator Start()
        {
            if (!StoryFlags.Has(goneFlag)) yield break; // a load during the run: the run starts again when she is in the room
            Current = Phase.Done;
            HideAll();
            // The load applies the saved dead one frame after the scene wakes (SaveSystem.Apply): then once more.
            yield return null;
            yield return null;
            HideAll();
        }

        private void Update()
        {
            switch (Current)
            {
                case Phase.Waiting:
                    if (RoomTracker.CurrentId == roomId) Run();
                    break;
                case Phase.Running:
                    StartNext();
                    if ((queue.Count == 0 && AllThrough()) || Time.time - startedAt >= shutAfter)
                    {
                        StoryFlags.Raise(shutFlag);
                        Current = Phase.Shutting;
                        shutSince = Time.time;
                        RunTelemetry.Event("flight_shut", $"{roomId}:{Time.time - startedAt:0.0}s");
                    }
                    break;
                case Phase.Shutting:
                    bool shut = door == null || door.Current != FireDoor.State.Open;
                    if (!shut && Time.time - shutSince >= clearAfter) ClearDoorway();
                    if (shut && RoomTracker.CurrentId != toRoom) Finish();
                    break;
            }
        }

        /// <summary>
        /// The door is still open after clearAfter: a figure in its doorway (the box of FireDoor.Blocked) is moved 1.3 m out of it, a
        /// runner to the far room, any other figure back to its own side (as HallLock moves a figure out of a shutter's doorway). The door
        /// then shuts by itself (FireDoor.JamWhenClear). She is never moved.
        /// </summary>
        private void ClearDoorway()
        {
            Vector3 mouth = door.transform.position, outward = door.outward.normalized;
            int n = Physics.OverlapBoxNonAlloc(mouth + Vector3.up * 1.1f, new Vector3(door.width * 0.5f, 1f, 0.3f), inWay, Quaternion.LookRotation(outward, Vector3.up),
                LayerMask.GetMask("Enemy", "BodyPart"), QueryTriggerInteraction.Ignore);
            var done = new HashSet<UnityEngine.AI.NavMeshAgent>();
            for (int i = 0; i < n; i++)
            {
                UnityEngine.AI.NavMeshAgent agent = inWay[i] != null ? inWay[i].GetComponentInParent<UnityEngine.AI.NavMeshAgent>() : null;
                if (agent == null || agent.CompareTag("Player") || !done.Add(agent)) continue;
                Vector3 at = agent.transform.position;
                float across = Vector3.Dot(at - mouth, outward);
                bool runner = group != null && agent.transform.IsChildOf(group);
                float side = runner ? 1f : across >= 0f ? 1f : -1f;
                Vector3 to = at - outward * across + outward * (side * 1.3f);
                if (UnityEngine.AI.NavMesh.SamplePosition(to, out UnityEngine.AI.NavMeshHit hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) to = hit.position;
                if (agent.isOnNavMesh) agent.Warp(to);
                else agent.transform.position = to;
                Cleared++;
                RunTelemetry.Event("flight_clear", $"{roomId}: {agent.name} out of the doorway to {to.x:0.0},{to.z:0.0}");
            }
        }

        /// <summary>
        /// She is in the room: every runner panics and runs to its spot. T84 (2026-12-13: two of four jammed at the fire door): they start startGap apart, the nearest to the door first, and each
        /// agent has its own avoidance priority (the first one the lowest number: the others give way to it).
        /// </summary>
        public void Run()
        {
            if (Current != Phase.Waiting) return;
            Current = Phase.Running;
            startedAt = Time.time;
            StoryFlags.Raise(startFlag);
            Ran = 0;
            queue.Clear();
            foreach (CivilianBrain b in Runners())
            {
                if (!b.isActiveAndEnabled || b.IsDeadFigure) continue;
                queue.Add(b);
                Ran++;
            }
            // The nearest to the door first: a later one does not catch up with an earlier one at the doorway.
            if (door != null) queue.Sort((a, b) => Vector3.Distance(a.transform.position, door.transform.position).CompareTo(Vector3.Distance(b.transform.position, door.transform.position)));
            for (int i = 0; i < queue.Count; i++)
                if (queue[i].TryGetComponent(out UnityEngine.AI.NavMeshAgent agent)) agent.avoidancePriority = FirstPriority + PriorityStep * i;
            nextStart = Time.time;
            StartNext();
            RunTelemetry.Event("flight_start", $"{roomId}:{Ran} run to {toRoom}");
        }

        /// <summary>The next runner panics when its time comes (startGap apart, T84: four at once jammed at the fire door).</summary>
        private void StartNext()
        {
            while (queue.Count > 0 && Time.time >= nextStart)
            {
                CivilianBrain b = queue[0];
                queue.RemoveAt(0);
                if (b == null || !b.isActiveAndEnabled || b.IsDeadFigure) continue;
                b.Panic("flight");
                nextStart = Time.time + startGap;
            }
        }

        private bool AllThrough()
        {
            foreach (CivilianBrain b in Runners())
            {
                if (!b.isActiveAndEnabled || b.IsDeadFigure) continue;
                Room r = Room.At(b.transform.position + Vector3.up * 0.1f);
                if (r == null || r.id != toRoom) return false;
            }
            return true;
        }

        /// <summary>The door is shut: the ones in the next room go on (hidden); one left behind in the room cowers there.</summary>
        private void Finish()
        {
            Gone = 0;
            foreach (CivilianBrain b in Runners())
            {
                if (!b.gameObject.activeSelf || b.IsDeadFigure) continue;
                Room r = Room.At(b.transform.position + Vector3.up * 0.1f);
                if (r == null || r.id != toRoom) continue;
                b.gameObject.SetActive(false);
                Gone++;
            }
            StoryFlags.Raise(goneFlag);
            Current = Phase.Done;
            RunTelemetry.Event("flight_gone", $"{roomId}:{Gone} went on from {toRoom}");
        }

        /// <summary>A load after the flight: the living runners are not there. A body stays (the save keeps the dead).</summary>
        private void HideAll()
        {
            foreach (CivilianBrain b in Runners())
                if (!b.IsDeadFigure) b.gameObject.SetActive(false);
        }
    }
}
