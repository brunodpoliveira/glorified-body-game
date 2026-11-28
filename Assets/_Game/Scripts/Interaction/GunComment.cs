using System.Collections.Generic;
using System.Text;
using UnityEngine;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// Her comment on a gun she cannot use (CANON rounds 483 to 485: a gun fires only with its own pulse ring on a living hand, so
    /// she never takes one). EnemyGun puts it on a gun that falls (Drop: the cowering guard, the armed lab worker) and on the gun in a
    /// dead hand. The Interact key shows the writer's row Dropped_Gun of game/examine.csv, with no question and no item: never a
    /// pickup. Round 508 (CANON, "once in the whole playthrough"): the line shows the first time she tries any gun; then the flag
    /// GunComment.Flag (a story flag, in the save) takes every gun out of the key's reach, so a body's feed or scan has the key alone.
    /// Until then the gun has a small reach (Reach) and the feed's priority: the nearer of the two takes the key.
    /// The game reads the row from Resources/Lines/examine.csv (ExamineLinesSetup copies the writer's file; a player build has no
    /// access to the writers' folder).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GunComment : Interactable
    {
        public const string Row = "Dropped_Gun";
        public const string Flag = "gun_comment_seen";
        public const string ResourcePath = "Lines/examine";
        public const float Reach = 0.7f; // m: a gun in a dead hand lies beside the body; the feed reaches 1.6 m from the hips

        /// <summary>The times the key showed the line here (the tests).</summary>
        public int Shows { get; private set; }

        private void Awake() => range = Reach;

        /// <summary>Puts the comment on a gun (or keeps the one it has). Null: no gun.</summary>
        public static GunComment On(Transform gun)
        {
            if (gun == null) return null;
            GunComment c = gun.GetComponent<GunComment>();
            if (c == null) c = gun.gameObject.AddComponent<GunComment>();
            c.range = Reach;
            return c;
        }

        // The feed's priority (1): distance decides between a gun and the body it lies by.
        public override int Priority => 1;
        public override bool ShowsHint => false; // as a prop (Bruno, 2026-11-08: "no hint")
        public override bool Available => base.Available && !StoryFlags.Has(Flag) && !string.IsNullOrEmpty(Line());
        public override string Hint => "look at the gun";
        public override InteractKind KindFor(Interactor who) => InteractKind.Message;
        public override string TextFor(Interactor who) => Line();

        public override string Shown(Interactor who)
        {
            Shows++;
            StoryFlags.Raise(Flag);
            RunTelemetry.Event("examine", "gun:" + name);
            return "examined:gun";
        }

        public override string Confirm(Interactor who) => "examined:gun";

        // ── the writer's row ───────────────────────────────────────────

        private static string line;

        /// <summary>The row Dropped_Gun of the copy of game/examine.csv in Resources. Empty: no copy or no row (no comment shows).</summary>
        public static string Line()
        {
            if (line != null) return line;
            TextAsset csv = Resources.Load<TextAsset>(ResourcePath);
            line = "";
            if (csv == null) { Debug.LogWarning("[GunComment] no Resources/" + ResourcePath + ".csv: run ExamineLinesSetup.Build"); return line; }
            foreach (List<string> row in ReadCsv(csv.text))
                if (row.Count >= 2 && row[0].Trim() == Row) { line = row[1].Trim(); break; }
            if (line.Length == 0) Debug.LogWarning("[GunComment] no row " + Row + " in Resources/" + ResourcePath + ".csv");
            return line;
        }

        /// <summary>The rows of a CSV: commas, double quotes round a field, two double quotes for one inside it.</summary>
        public static List<List<string>> ReadCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var field = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else field.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { row.Add(field.ToString()); field.Clear(); }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(field.ToString()); field.Clear();
                    if (row.Count > 1 || row[0].Length > 0) rows.Add(row);
                    row = new List<string>();
                }
                else field.Append(c);
            }
            if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); rows.Add(row); }
            return rows;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => line = null;
    }
}
