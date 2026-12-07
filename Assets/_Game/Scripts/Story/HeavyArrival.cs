using System.Collections;
using System.Linq;
using UnityEngine;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The power armour of the Dining Hall (rounds 121 and 122, CANON: "once it is reduced to three the power armor comes
    /// in"; PROPOSED: it steps out of the lodge door when the squad calls for it). It watches the six of the hall: when
    /// three or fewer stand (dead or cowering do not stand), a living soldier calls for it (armour_call), the flag shows
    /// its group (it spawns at the lodge door), and its operator speaks as it steps out (armour_enter); then it hunts her.
    /// The flag is in the saves: a load does not bring it twice.
    /// Round 603: the squad calls its casualties (CasualtyCalls, added here when the writer's file has calls). Then the call
    /// marked "backup" ("charlie down, send backup") is the call for the armour: it comes BackupDelay after that call starts,
    /// in place of callLine. The trigger stays at three standing: soldiers never run, so the third death is that moment.
    /// </summary>
    public sealed class HeavyArrival : MonoBehaviour
    {
        public Transform squad;
        public GameObject armourGroup;
        public string flag = "demo_g18_armour";
        [Min(0)] public int standingAtMost = 3;
        public string callLine = "";
        public string enterLine = "";

        /// <summary>s from the start of the call for the armour to its flag (the gate shows it at the lodge door).</summary>
        public const float BackupDelay = 1.5f;
        /// <summary>s at most that the arrival waits for the backup call (the calls of earlier deaths go first; nobody left to say it: it comes anyway).</summary>
        public const float BackupWaitCap = 12f;

        public bool Arrived { get; private set; }
        public GlorifiedBody.Enemy.CasualtyCalls Calls { get; private set; }
        public int StandingAtCall { get; private set; } = -1;

        // Round 483: the squad is read four times a second into lists it keeps (each frame it made two arrays and five LINQ queries).
        private readonly System.Collections.Generic.List<SoldierBrain> found = new System.Collections.Generic.List<SoldierBrain>();
        private readonly System.Collections.Generic.List<EnemySpawn> markers = new System.Collections.Generic.List<EnemySpawn>();
        private float nextCheck;

        private void Awake()
        {
            if (squad == null || GlorifiedBody.Enemy.CasualtyCalls.Load().Count == 0) return;
            Calls = gameObject.AddComponent<GlorifiedBody.Enemy.CasualtyCalls>();
            Calls.squad = squad;
            Calls.armourGroup = armourGroup != null ? armourGroup.transform : null;
        }

        private bool InArmour(Transform t) => armourGroup != null && t.IsChildOf(armourGroup.transform);

        private static bool Up(SoldierBrain m) => m.Current != SoldierBrain.Phase.Dead && !(m.TryGetComponent(out Health h) && h.IsDead);

        private void Update()
        {
            if (Arrived || squad == null) return;
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 0.25f;
            if (StoryFlags.Has(flag)) { Arrived = true; return; }
            squad.GetComponentsInChildren(found);
            int men = 0, standing = 0;
            SoldierBrain caller = null;
            foreach (SoldierBrain m in found)
            {
                if (InArmour(m.transform)) continue;
                men++;
                if (Up(m) && !m.Retreating) standing++;
                if (caller == null && Up(m)) caller = m;
            }
            if (men == 0) return; // not spawned yet
            squad.GetComponentsInChildren(true, markers);
            foreach (EnemySpawn e in markers) if (!InArmour(e.transform)) return; // the markers still wait
            if (standing > standingAtMost) return;
            Arrived = true;
            StandingAtCall = standing;
            StartCoroutine(Arrive(caller));
        }

        private IEnumerator Arrive(SoldierBrain caller)
        {
            if (Calls != null && Calls.HasBackupCall)
            {
                // Round 603: the squad's backup call (CasualtyCalls) is the call for it.
                float until = Time.time + BackupWaitCap;
                while (!Calls.BackupOver && Time.time < until) yield return null;
                RunTelemetry.Event("armour_call", $"{name}:{StandingAtCall}:{(Calls.BackupSaidAt >= 0f ? "backup call" : "no caller")}");
                float wait = Calls.BackupSaidAt >= 0f ? Calls.BackupSaidAt + BackupDelay - Time.time : 0f;
                if (wait > 0f) yield return new WaitForSeconds(wait);
            }
            else
            {
                if (caller != null && !string.IsNullOrEmpty(callLine)) Bark.SayForced(caller.gameObject, callLine, 2.6f);
                RunTelemetry.Event("armour_call", $"{name}:{StandingAtCall}");
                yield return new WaitForSeconds(BackupDelay);
            }
            StoryFlags.Raise(flag);
            // The set piece music: the armour section on its next bar line (2026-11-15, rounds 124 and 125).
            GlorifiedBody.Audio.MusicDirector.SetPieceCue(GlorifiedBody.Audio.SetPieceEvent.Armour);
            yield return null;
            yield return null;
            SoldierBrain armour = armourGroup != null ? armourGroup.GetComponentInChildren<SoldierBrain>() : null;
            if (armour != null)
            {
                // His own personality's "armour_enter" row (barks.csv, BarkBook), else the line the room gave. Forced, as the room's line
                // (round 549): the caller still speaks 1.5 s into his 2.6 s call, so the two-voice rule refused the row every time and the
                // room's line (the professional row) came out for every personality.
                if (!GlorifiedBody.Enemy.BarkBook.Say(armour.gameObject, GlorifiedBody.Enemy.BarkSituation.ArmourEnter, 2.6f, forced: true) && !string.IsNullOrEmpty(enterLine))
                    Bark.SayForced(armour.gameObject, enterLine, 2.6f);
                armour.Alert("script", callOthers: false);
            }
            RunTelemetry.Event("armour_enter", armour != null ? armour.name : "none");
        }
    }
}
