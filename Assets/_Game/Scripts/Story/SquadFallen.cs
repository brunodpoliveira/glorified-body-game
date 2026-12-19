using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// A squad fell: every figure of a group is dead, and no marker of the group still waits. It raises a flag one time
    /// (round 778: the Dining Hall falls, then the wing door in the clinic opens from inside, DEMO_PLAN §6, beat 23c).
    /// needFlags: flags that must be up first (the power armour of the hall comes late, on its own flag).
    /// </summary>
    public sealed class SquadFallen : MonoBehaviour
    {
        public Transform squad;
        public string flag = "";
        public string[] needFlags = new string[0];

        public const float CheckGap = 0.25f;

        public bool Fallen { get; private set; }
        /// <summary>The living figures at the last check. -1: no check yet, or the figures are not there yet.</summary>
        public int Standing { get; private set; } = -1;

        private readonly List<EnemySpawn> markers = new List<EnemySpawn>();
        private readonly List<Health> men = new List<Health>();
        private float nextCheck;

        private void Update()
        {
            if (Fallen || squad == null || string.IsNullOrEmpty(flag)) return;
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + CheckGap;
            if (StoryFlags.Has(flag)) { Fallen = true; return; }
            foreach (string f in needFlags)
                if (!string.IsNullOrEmpty(f) && !StoryFlags.Has(f)) return;
            squad.GetComponentsInChildren(true, markers);
            if (markers.Count > 0) return; // a figure still waits for its flag or its load
            squad.GetComponentsInChildren(true, men);
            if (men.Count == 0) return;
            int standing = 0;
            foreach (Health h in men) if (!h.IsDead) standing++;
            Standing = standing;
            if (standing > 0) return;
            Fallen = true;
            StoryFlags.Raise(flag);
            RunTelemetry.Event("squad_fallen", $"{name}:{flag}:{men.Count}");
        }
    }
}
