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
    /// </summary>
    public sealed class HeavyArrival : MonoBehaviour
    {
        public Transform squad;
        public GameObject armourGroup;
        public string flag = "demo_g18_armour";
        [Min(0)] public int standingAtMost = 3;
        public string callLine = "";
        public string enterLine = "";

        public bool Arrived { get; private set; }
        public int StandingAtCall { get; private set; } = -1;

        // Round 483: the squad is read four times a second into lists it keeps (each frame it made two arrays and five LINQ queries).
        private readonly System.Collections.Generic.List<SoldierBrain> found = new System.Collections.Generic.List<SoldierBrain>();
        private readonly System.Collections.Generic.List<EnemySpawn> markers = new System.Collections.Generic.List<EnemySpawn>();
        private float nextCheck;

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
            if (caller != null && !string.IsNullOrEmpty(callLine)) Bark.SayForced(caller.gameObject, callLine, 2.6f);
            RunTelemetry.Event("armour_call", $"{name}:{StandingAtCall}");
            yield return new WaitForSeconds(1.5f);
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
