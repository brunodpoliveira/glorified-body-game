using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Interaction;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The moment the site codes rotate (DEMO_PLAN §10.2, Bruno, 2026-11-08: "the code rotation puzzle is another
    /// backtracker; so the player needs to make progress by grabbing the card, using it to unlock some previously unlocked
    /// doors, then the code is rotated"). It counts the card doors that the card opened. At opensBeforeRotation it waits
    /// delaySeconds, plays the PA call and raises rotatedFlag: every card door not yet open refuses the card until a
    /// terminal enrols it (LockedDoor, CodeTerminal). An open door stays open. The count reads the doors, not a counter,
    /// so a load of a save gives the same answer. One for each card. A try at the door of the way on rotates them at once
    /// (LockedDoor.rotatesOnTry), so the player cannot pass the puzzle by going there first. With rotateOnFlag the codes
    /// rotate at that story flag instead (the demo since 2026-11-16: code silver, with no PA call).
    /// </summary>
    public sealed class CodeRotation : MonoBehaviour
    {
        public string cardItemId = "";
        public string rotatedFlag = "";
        [Tooltip("The codes rotate when this flag goes up (the demo: code silver, Bruno, 2026-11-16). Empty: the door count below.")]
        public string rotateOnFlag = "";
        [Tooltip("Dropped at the rotation: a card enrolled before it works no more.")]
        public string enrolledFlag = "";
        [Min(1)] public int opensBeforeRotation = 2;
        [Tooltip("The time from the last door that counts to the PA call: she is through the door when it speaks.")]
        [Min(0f)] public float delaySeconds = 2f;
        public string paId = "pa_1b_rotate";
        [TextArea] public string paLine = "Site codes rotate at this time. Re-enrol your card at a security station.";
        [Tooltip("The writer's call 1C (T5_pa.md, round 138), one PA line after another. Empty: paLine.")]
        public string[] paLines = new string[0];

        private List<LockedDoor> doors;
        private float dueAt = -1f;

        /// <summary>The card doors open now.</summary>
        public int Opened => Doors.Count(d => d != null && d.IsOpen);

        public bool Rotated => !string.IsNullOrEmpty(rotatedFlag) && StoryFlags.Has(rotatedFlag);

        /// <summary>The card doors of the world (all the rooms are loaded: one world).</summary>
        public IReadOnlyList<LockedDoor> Doors => doors ??= FindObjectsByType<LockedDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(d => d.keyItemId == cardItemId).ToList();

        private void Update()
        {
            if (Rotated || string.IsNullOrEmpty(cardItemId)) { dueAt = -1f; return; }
            if (!string.IsNullOrEmpty(rotateOnFlag))
            {
                if (StoryFlags.Has(rotateOnFlag)) Rotate();
                return;
            }
            if (dueAt < 0f)
            {
                if (Opened >= opensBeforeRotation) dueAt = Time.time + delaySeconds;
                return;
            }
            if (Time.time < dueAt) return;
            dueAt = -1f;
            Rotate();
        }

        /// <summary>
        /// The codes rotate now (the door of the way on, LockedDoor.rotatesOnTry): the rotation of that card plays its PA
        /// call, or with none the flag goes up alone.
        /// </summary>
        public static void RotateNow(string cardItemId, string rotatedFlag)
        {
            foreach (CodeRotation r in FindObjectsByType<CodeRotation>(FindObjectsSortMode.None))
                if (r.cardItemId == cardItemId) { r.Rotate(); return; }
            StoryFlags.Raise(rotatedFlag);
        }

        /// <summary>The lines of the call, one after another (the calls of FireAlarm do the same).</summary>
        private System.Collections.IEnumerator Call()
        {
            for (int i = 0; i < paLines.Length; i++)
            {
                string id = $"{paId}_{i:00}";
                Voice.PA(id, paLines[i]);
                PaSaid++;
                yield return new WaitForSeconds(Voice.PaDelay + ScriptedSequence.LineSeconds(id, paLines[i]) + ScriptedSequence.LineGap);
            }
        }

        /// <summary>The PA lines said (the tests).</summary>
        public int PaSaid { get; private set; }

        /// <summary>The PA call and the flag (the tests, and the count).</summary>
        public void Rotate()
        {
            if (Rotated) return;
            StoryFlags.Raise(rotatedFlag);
            if (!string.IsNullOrEmpty(enrolledFlag)) StoryFlags.Drop(enrolledFlag);
            if (paLines != null && paLines.Length > 0) StartCoroutine(Call());
            else if (!string.IsNullOrEmpty(paLine)) Voice.PA(paId, paLine);
            RunTelemetry.Event("codes_rotate", $"{cardItemId} after {Opened}");
            StartCoroutine(RadioLine());
        }

        /// <summary>The bark situation of the guard's radio line with the new code (game/barks.csv).</summary>
        public const string RadioSituation = "radio, at his post, after code silver (the codes rotate)";
        /// <summary>The guard who said it (the tests), or null.</summary>
        public GameObject RadioGuard { get; private set; }

        /// <summary>
        /// A guard at his post asks Dispatch for the new site code and reads it back (sweep item 16, DEMO_PLAN §15 item 2; the words are
        /// the writer's, barks.csv). The live guard nearest to her, within 20 m, says it once, a few seconds after the rotation.
        /// </summary>
        private System.Collections.IEnumerator RadioLine()
        {
            yield return new WaitForSeconds(4f);
            GameObject her = GameObject.FindWithTag("Player");
            if (her == null) yield break;
            GameObject best = null;
            float bestD = 20f;
            foreach (GlorifiedBody.Core.Health hp in FindObjectsByType<GlorifiedBody.Core.Health>(FindObjectsSortMode.None))
            {
                if (hp.IsDead || !hp.CompareTag("Enemy")) continue;
                GlorifiedBody.Combat.LockOnTargetable t = hp.GetComponentInParent<GlorifiedBody.Combat.LockOnTargetable>();
                if (t != null && (t.IsCivilian || t.IsProp)) continue;
                if (hp.name.IndexOf("guard", System.StringComparison.OrdinalIgnoreCase) < 0) continue; // a guard (the figure takes its spawn's name)
                float d = Vector3.Distance(hp.transform.position, her.transform.position);
                if (d < bestD) { bestD = d; best = hp.gameObject; }
            }
            if (best == null) { RunTelemetry.Event("radio_line", "no guard near"); yield break; }
            if (GlorifiedBody.Enemy.BarkBook.SayAs(best, "guard", RadioSituation, 6f)) { RadioGuard = best; RunTelemetry.Event("radio_line", best.name); }
        }
    }
}
