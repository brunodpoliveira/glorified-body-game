using GlorifiedBody.Audio;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using UnityEngine;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// New enemies come when a story trigger fires (round 732, item 5, CANON: "we can spawn in new guards once certain story triggers are
    /// done to spawn new enemies"). When its conditions are true, this raises its flag. The figures are EnemySpawn markers in a group under
    /// a FlagGate on that flag: the gate shows them where she cannot see them, and each marker becomes its figure. The conditions, all
    /// optional: story flags that must be up (needFlags), one flag of a list (anyFlags), an item she carries (needItem), the room she
    /// stands in (inRoom), or her move out of a room (leftRoom: the trigger is the move, not a stay). When it fires, it can also start a
    /// sequence (a PA call), raise more flags (alsoRaise), and, with Then.Hunt, tell the figures of the group where she is, so that they
    /// come for her (as VisitSquad), with a radio line. A figure that holds a post gets the leash on its marker (EnemySpawn.leashUntilFlag).
    /// The flags are in the save, so it fires once. A load with the flag up and the figures alive tells them again.
    /// The first cases (round 732): the PA call 1B in W9, the fireteam of W9 from the stairs W12, the two guards of the lift landing W2.
    /// Round 735: the CONTROL repeat when the reinforcements enter G2 (groupIn, Then.Radio).
    /// </summary>
    public sealed class TriggerSpawn : MonoBehaviour
    {
        /// <summary>Nothing: only the flags and the sequence. Hunt: the group learns where she is, then the radio line. Radio: only the radio line, once (round 735).</summary>
        public enum Then { Nothing, Hunt, Radio }

        [Tooltip("The flag this raises when it fires (the FlagGate of the group shows the figures). Empty: no flag, only the sequence and alsoRaise.")]
        public string flag = "";
        [Tooltip("More flags it raises when it fires.")]
        public string[] alsoRaise = new string[0];
        [Tooltip("Every one of these flags must be up.")]
        public string[] needFlags = new string[0];
        [Tooltip("One of these flags must be up. Empty: no need.")]
        public string[] anyFlags = new string[0];
        [Tooltip("She carries this item (an item id). Empty: no need.")]
        public string needItem = "";
        [Tooltip("She stands in this room. Null: anywhere.")]
        public Room inRoom;
        [Tooltip("The trigger is her move out of this room (into any other room). Null: no move needed.")]
        public Room leftRoom;
        [Tooltip("A sequence it starts when it fires (the PA call). Null: none.")]
        public ScriptedSequence sequence;
        [Tooltip("The group of the figures (under a FlagGate on the flag), for Then.Hunt, groupIn and the tests.")]
        public Transform group;
        [Tooltip("A living figure of the group stands in this room (round 735: the reinforcements enter G2). Null: no need.")]
        public Room groupIn;
        public Then then = Then.Nothing;
        [Tooltip("With Then.Hunt: the radio line when the figures are told; with Then.Radio: the line when it fires (the speaker, the voice id, the words). Empty: no line.")]
        public string radioSpeaker = "";
        public string radioId = "";
        public string radioLine = "";

        public const float CheckGap = 0.25f;

        /// <summary>It fired, now or in an earlier part of the game (its flag was up at the load).</summary>
        public bool Fired { get; private set; }
        /// <summary>The time it fired in this scene, or -1.</summary>
        public float FiredAt { get; private set; } = -1f;
        /// <summary>The figures told where she is (the tests).</summary>
        public int Told { get; private set; }
        /// <summary>The radio line played (the tests).</summary>
        public bool Radioed { get; private set; }
        /// <summary>How many times the radio line played in this scene (the tests: once).</summary>
        public int RadioCount { get; private set; }

        private bool told;
        private float nextCheck;

        private void OnEnable() => RoomTracker.OnChanged += OnRoom;
        private void OnDisable() => RoomTracker.OnChanged -= OnRoom;

        private void Start()
        {
            if (!string.IsNullOrEmpty(flag) && StoryFlags.Has(flag)) Fired = true; // a load past the trigger
        }

        private void OnRoom(Room from, Room to)
        {
            if (leftRoom == null || from != leftRoom || to == leftRoom) return;
            TryFire();
        }

        private void Update()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + CheckGap;
            if (!Fired && leftRoom == null) TryFire();
            if (Fired && then == Then.Hunt && !told) TellGroup();
        }

        /// <summary>Fires when every condition is true. True when it fired now.</summary>
        public bool TryFire()
        {
            if (Fired) return false;
            if (!string.IsNullOrEmpty(flag) && StoryFlags.Has(flag)) { Fired = true; return false; }
            if (!Ready()) return false;
            Fired = true;
            FiredAt = Time.time;
            if (!string.IsNullOrEmpty(flag)) StoryFlags.Raise(flag);
            foreach (string f in alsoRaise)
                if (!string.IsNullOrEmpty(f)) StoryFlags.Raise(f);
            if (sequence != null) sequence.Run();
            if (then == Then.Radio) Radio();
            RunTelemetry.Event("trigger_spawn", $"{name}:{flag}");
            return true;
        }

        /// <summary>Every condition but the move out of leftRoom (that is the event itself).</summary>
        public bool Ready()
        {
            foreach (string f in needFlags)
                if (!string.IsNullOrEmpty(f) && !StoryFlags.Has(f)) return false;
            if (anyFlags != null && anyFlags.Length > 0)
            {
                bool any = false;
                foreach (string f in anyFlags)
                    if (!string.IsNullOrEmpty(f) && StoryFlags.Has(f)) { any = true; break; }
                if (!any) return false;
            }
            GameObject her = GameObject.FindWithTag("Player");
            if (!string.IsNullOrEmpty(needItem))
            {
                ItemInventory items = her != null ? her.GetComponentInChildren<ItemInventory>() : null;
                if (items == null || !items.Has(needItem)) return false;
            }
            if (inRoom != null)
            {
                if (her == null) return false;
                Room at = RoomTracker.Current != null ? RoomTracker.Current : Room.At(her.transform.position + Vector3.up * 0.1f);
                if (at != inRoom) return false;
            }
            if (groupIn != null && !GroupIn()) return false;
            return true;
        }

        /// <summary>A living figure of the group stands in groupIn (the gate showed them, and each marker became its figure).</summary>
        private bool GroupIn()
        {
            if (group == null) return false;
            foreach (SoldierBrain brain in group.GetComponentsInChildren<SoldierBrain>())
                if (brain.Current != SoldierBrain.Phase.Dead && groupIn.Contains(brain.transform.position)) return true;
            return false;
        }

        /// <summary>The radio line, on the soldiers' net (CONTROL).</summary>
        private void Radio()
        {
            if (string.IsNullOrEmpty(radioLine)) return;
            Radioed = true;
            RadioCount++;
            Voice.SayAs(string.IsNullOrEmpty(radioSpeaker) ? "CONTROL" : radioSpeaker, radioId, radioLine, VoiceMode.Radio, Subtitles.SubtitleService.ReadSeconds(radioLine));
        }

        /// <summary>Then.Hunt: when the figures of the group are there (the gate waits until she cannot see them), each one learns where she is.</summary>
        private void TellGroup()
        {
            if (group == null) return;
            SoldierBrain[] brains = group.GetComponentsInChildren<SoldierBrain>();
            if (brains.Length == 0) return;
            told = true;
            GameObject her = GameObject.FindWithTag("Player");
            foreach (SoldierBrain brain in brains)
            {
                if (brain.Current == SoldierBrain.Phase.Dead) continue;
                brain.Alert("control", callOthers: false);
                if (her != null) brain.Team?.Told(her.transform.position);
                Told++;
            }
            if (Told > 0) Radio();
            RunTelemetry.Event("trigger_spawn_told", $"{name}:{Told}");
        }
    }
}
