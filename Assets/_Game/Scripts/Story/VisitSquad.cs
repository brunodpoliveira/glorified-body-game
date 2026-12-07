using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using UnityEngine;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// Soldiers come into a room at her first visit (round 598, Bruno: "4 soldiers in G8"). When she first comes into the room, this raises
    /// the flag; the group's FlagGate shows the figures where she cannot see them (the next room), and this tells each soldier where she
    /// is, so they come in. The flag is in the save: it happens once. A load with the flag up and the soldiers alive tells them again.
    /// </summary>
    public sealed class VisitSquad : MonoBehaviour
    {
        [Tooltip("The room of the visit.")]
        public Room room;
        [Tooltip("The story flag of the visit: the group's FlagGate shows the soldiers when it goes up.")]
        public string flag = "";
        [Tooltip("The group of the soldiers (under a FlagGate on the flag).")]
        public Transform group;

        /// <summary>The soldiers told where she is (the tests).</summary>
        public int Told { get; private set; }

        private bool told;
        private float nextCheck;

        private void OnEnable() => RoomTracker.OnChanged += OnRoom;
        private void OnDisable() => RoomTracker.OnChanged -= OnRoom;

        private void OnRoom(Room from, Room to)
        {
            if (room == null || to != room || string.IsNullOrEmpty(flag) || StoryFlags.Has(flag)) return;
            StoryFlags.Raise(flag);
            RunTelemetry.Event("visit_squad", flag);
        }

        private void Update()
        {
            if (told || string.IsNullOrEmpty(flag) || !StoryFlags.Has(flag) || group == null || Time.time < nextCheck) return;
            nextCheck = Time.time + 0.25f;
            SoldierBrain[] brains = group.GetComponentsInChildren<SoldierBrain>();
            if (brains.Length == 0) return; // the FlagGate waits until she cannot see them
            told = true;
            GameObject her = GameObject.FindWithTag("Player");
            foreach (SoldierBrain brain in brains)
            {
                if (brain.Current == SoldierBrain.Phase.Dead) continue;
                brain.Alert("control", callOthers: false);
                if (her != null) brain.Team?.Told(her.transform.position);
                Told++;
            }
        }
    }
}
