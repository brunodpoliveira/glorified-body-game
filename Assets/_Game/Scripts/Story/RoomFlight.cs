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

        public enum Phase { Waiting, Running, Shutting, Done }
        public Phase Current { get; private set; } = Phase.Waiting;
        /// <summary>How many went on through (hidden) at the end; the tests read it.</summary>
        public int Gone { get; private set; }
        /// <summary>How many ran at the start; the tests read it.</summary>
        public int Ran { get; private set; }

        private float startedAt;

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
                    if (AllThrough() || Time.time - startedAt >= shutAfter)
                    {
                        StoryFlags.Raise(shutFlag);
                        Current = Phase.Shutting;
                        RunTelemetry.Event("flight_shut", $"{roomId}:{Time.time - startedAt:0.0}s");
                    }
                    break;
                case Phase.Shutting:
                    bool shut = door == null || door.Current != FireDoor.State.Open;
                    if (shut && RoomTracker.CurrentId != toRoom) Finish();
                    break;
            }
        }

        /// <summary>She is in the room: every runner panics and runs to its spot.</summary>
        public void Run()
        {
            if (Current != Phase.Waiting) return;
            Current = Phase.Running;
            startedAt = Time.time;
            StoryFlags.Raise(startFlag);
            Ran = 0;
            foreach (CivilianBrain b in Runners())
            {
                if (!b.isActiveAndEnabled || b.IsDeadFigure) continue;
                b.Panic("flight");
                Ran++;
            }
            RunTelemetry.Event("flight_start", $"{roomId}:{Ran} run to {toRoom}");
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
