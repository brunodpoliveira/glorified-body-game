using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Audio
{
    /// <summary>
    /// The music of the hybrid fight in the cold room W16 (CANON, round 713: T80 take J1 b, pure synths with jungle breakbeats; the play
    /// rules of round 675, DEMO_PLAN §10.5c item 10). The files: Resources/Audio/Music/_setpiece/W16/ (tools/hybrid_music_import.sh), 170 BPM,
    /// played as a set piece (MusicDirector.SetPiece):
    /// 1. Her wake (the glass break): the entry once, at once (it opens on a hit), then the fight loop on its bar line.
    /// 2. It plays while she lives, and it holds the music: the act 1 track and the violin track wait (the set piece is a Score hold).
    /// 3. Lucy in W11 with the fire door W11-W16 jammed: the music plays muffled (the low-passed twin of the entry or the loop, in step).
    /// 4. Her death: the end on the next bar line, then the normal music on its last bar line; it never starts again. Lucy leaves W11 (a
    ///    room that is not W16 or W11): the music fades out and the normal music comes back.
    /// 5. Lucy comes back into W16 or W11 while the hybrid lives (CANON, round 714, Bruno: "Yes, restart it"): it starts again from the
    ///    entry, then the fight loop, as at the wake; into W11 behind the jammed door it starts muffled.
    /// Every ColdTrap with a hybrid gets one at a scene load (no scene edit).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HybridFightMusic : MonoBehaviour
    {
        public const string Key = "W16", RoomId = "W16", CorridorId = "P1";
        /// <summary>T80 J1 b: 170.00 BPM, one bar = 1.4118 s = 67,764.71 samples at 48 kHz.</summary>
        public const double Bpm = 170.0;
        /// <summary>The fire door between the cold room and the corridor (DemoRoom: FireDoor_&lt;room&gt;_&lt;to&gt;).</summary>
        public static readonly string[] DoorNames = { "FireDoor_P1_W16", "FireDoor_W16_P1", "FireDoor_W11_W16", "FireDoor_W16_W11" }; // round 778: the cold room is at the west end of the wing corridor P1
        /// <summary>With no door of those names: the fire door nearest the trap's blast, this near (m).</summary>
        public const float DoorReach = 4f;

        /// <summary>Waiting: before the wake. Playing. Away: Lucy left (or another hold took the music); her return starts it again.
        /// Over: the hybrid is dead.</summary>
        public enum Phase { Waiting, Playing, Away, Over }

        public ColdTrap trap;
        public Sleeper hybrid;
        public FireDoor door;

        /// <summary>Tests only: her room in place of RoomTracker (null: the tracker).</summary>
        public static Func<string> RoomOverride;

        public Phase Current { get; private set; } = Phase.Waiting;
        /// <summary>How it ended last: "death", "left" or "taken" (tests).</summary>
        public string EndedBy { get; private set; } = "";
        /// <summary>Its starts: the wake and each return (tests).</summary>
        public int Starts { get; private set; }
        public bool Muffled { get; private set; }

        private Health hybridHealth;
        private SetPieceMusic kit;
        private bool kitLoaded;
        /// <summary>Lucy was out of W16 and W11 since the music stopped (a return needs it).</summary>
        private bool away;

        /// <summary>The W16 files, or null.</summary>
        public SetPieceMusic Kit
        {
            get
            {
                if (!kitLoaded)
                {
                    kit = SetPieceMusic.Load(Key, Bpm);
                    if (kit != null) kit.StartNow = true;
                    kitLoaded = true;
                }
                return kit;
            }
        }

        public static string HerRoom => RoomOverride != null ? RoomOverride() : RoomTracker.CurrentId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AttachAll();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachAll();

        /// <summary>Every trap with a hybrid gets its music (once).</summary>
        public static int AttachAll()
        {
            int n = 0;
            foreach (ColdTrap t in FindObjectsByType<ColdTrap>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t == null || t.hybrid == null || t.GetComponent<HybridFightMusic>() != null) continue;
                t.gameObject.AddComponent<HybridFightMusic>().trap = t;
                n++;
            }
            return n;
        }

        // Round 474: the files load at the level start, not in the frame of the wake.
        private void Start()
        {
            _ = Kit;
            Resolve();
        }

        private void Resolve()
        {
            if (hybrid == null && trap != null) hybrid = trap.hybrid;
            if (hybrid != null && hybridHealth == null) hybridHealth = hybrid.GetComponent<Health>();
            if (door == null) door = FindDoor();
        }

        private FireDoor FindDoor()
        {
            FireDoor best = null;
            float bestD = DoorReach;
            Vector3 from = trap != null && trap.blast != null ? trap.blast.transform.position : transform.position;
            foreach (FireDoor d in FindObjectsByType<FireDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (Array.IndexOf(DoorNames, d.name) >= 0) return d;
                float dist = Vector3.Distance(d.transform.position, from);
                if (trap != null && trap.blast != null && dist < bestD) { best = d; bestD = dist; }
            }
            return best;
        }

        private bool HybridDead => hybridHealth != null ? hybridHealth.IsDead : hybrid == null;

        private void Update()
        {
            if (Current == Phase.Over) return;
            Resolve();
            if (Kit == null) return;
            string room = HerRoom;
            bool inside = room == RoomId || room == CorridorId;
            bool behindDoor = room == CorridorId && door != null && door.Current == FireDoor.State.Jammed;
            if (Current == Phase.Waiting || Current == Phase.Away)
            {
                if (Current == Phase.Away && !inside) { away = true; return; }
                // The wake: W16, W11 or no room yet. A return: she was out of both, and now she is in one of them.
                bool may = Current == Phase.Waiting ? inside || string.IsNullOrEmpty(room) : away && inside;
                if (hybrid == null || !hybrid.IsAwake || HybridDead || !may || GameOver()) return;
                MusicDirector.SetPiece(Kit, muffled: behindDoor);
                RunTelemetry.Event("hybrid_music", (Current == Phase.Waiting ? "the wake" : "she came back") + (behindDoor ? ": the entry, muffled" : ": the entry"));
                Current = Phase.Playing;
                Muffled = behindDoor;
                away = false;
                Starts++;
                return;
            }
            // Something else took the music (her death, a cutscene): it waits for her return.
            MusicDirector music = MusicDirector.Instance;
            if (music == null || music.SetPieceKey != Key) { Stop("taken"); return; }
            if (HybridDead) // dead, or gone (a Health that destroys its body on death)
            {
                MusicDirector.SetPieceMuffle(false);
                MusicDirector.SetPieceCue(SetPieceEvent.End);
                Stop("death");
                return;
            }
            if (!inside && !string.IsNullOrEmpty(room))
            {
                MusicDirector.Hold(null);
                Stop("left");
                away = true;
                return;
            }
            if (behindDoor != Muffled) RunTelemetry.Event("hybrid_music", behindDoor ? "muffled" : "clear");
            Muffled = behindDoor;
            MusicDirector.SetPieceMuffle(behindDoor);
        }

        private static bool GameOver()
        {
            GameManager gm = GameManager.Instance;
            return gm != null && (gm.CurrentState == GameManager.GameState.GameOver || gm.CurrentState == GameManager.GameState.MainMenu);
        }

        private void Stop(string by)
        {
            Current = by == "death" ? Phase.Over : Phase.Away;
            EndedBy = by;
            Muffled = false;
            RunTelemetry.Event("hybrid_music", "over: " + by);
        }

        private void OnDestroy()
        {
            if (Current == Phase.Playing && MusicDirector.Instance != null && MusicDirector.Instance.SetPieceKey == Key) MusicDirector.Hold(null);
        }
    }
}
