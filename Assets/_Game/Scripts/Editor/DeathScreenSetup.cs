#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using GlorifiedBody.UI;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// Fills the death screen content (Bruno, 2026-10-25: "put in code for the game over screen (i.e killed by
    /// assault_rifle_guard) so that we can code test the feature before building assets for it").
    ///   1. The writer's rows (game/death_screens.csv of the RFab repo, next to this one: enemy, picture,
    ///      voice_line, hint). The file is the source: a build writes its words over the asset's.
    ///   2. One PLACEHOLDER entry for each killer id of the test rooms whose weapon changes the hint
    ///      ("soldier_rifle", "soldier_gas", ...). It takes the voice line and the picture note of its class
    ///      row until the writer gives it its own row. A present entry keeps its words.
    /// The pictures and the voice clips come later (RFab). Batch:
    /// tools/unity.sh exec GlorifiedBody.Editor.DeathScreenSetup.Build
    /// </summary>
    public static class DeathScreenSetup
    {
        /// <summary>The writer's file, from the project root (~/MEGA/code/glorified-body-game to ~/MEGA/glorified/game).</summary>
        public const string WriterCsv = "../../glorified/game/death_screens.csv";

        /// <summary>The hint of the human shield (round 163, CANON, the words as written).</summary>
        public const string HumanShieldHint = "They will not shoot through a living person. Lift one, and keep it low.";

        private static readonly (string id, string classId, string note, string hint)[] Placeholders =
        {
            ("dummy_shooter", "", "PLACEHOLDER: the padded dummy, the gun on its arm", "PLACEHOLDER HINT: step back when the circle closes, then charge."),
            ("soldier_rifle", "soldier", "PLACEHOLDER: the soldier with the rifle, the laser on her", "PLACEHOLDER HINT: three rounds follow the laser, 0.1 s apart. One dodge to the side clears the burst."),
            ("soldier_gas", "soldier", "PLACEHOLDER: the green cloud, the gas mask in it", "PLACEHOLDER HINT: a green ring is gas. Leave it before the grenade lands, and stay out of the cloud."),
            ("soldier_grenades", "soldier", "PLACEHOLDER: the red ring on the floor, her feet in it", "PLACEHOLDER HINT: a red ring is a grenade. Leave the ring before it closes, or catch the grenade with mk_orzabal."),
            ("power_armour", "", "PLACEHOLDER: the power armour from the floor", "PLACEHOLDER HINT: it is too heavy to lift. Break its aim with mk_warspite, then burn it with mk_erebus."),
            ("labworker_pistol", "labworker", "PLACEHOLDER: the lab worker's pistol, both hands shaking", "PLACEHOLDER HINT: the lab worker's aim shakes and can miss. Do not stand still in the circle."),
            ("labworker_knife", "labworker", "PLACEHOLDER: the knife over her, the lab coat behind it", "PLACEHOLDER HINT: the knife runs at you. Dodge when it raises the knife, then strike."),
            ("short", "", "PLACEHOLDER: Lucy on the floor, the arcs still on her", "PLACEHOLDER HINT: a short takes half your HP. Under that it kills you. The SHORT capsule ends it, and every power fills the bar."),
            ("power_armour_launchers", "power_armour", "PLACEHOLDER: the rocket's trail, the armour behind it", "PLACEHOLDER HINT: a rocket follows the laser. Dodge to the side, or catch it with mk_orzabal and send it back."),
            // Round 310: the slap (DummyShooter.SlapKillerId). The writer's row wins when it is in the file.
            ("power_armour_slap", "power_armour", "PLACEHOLDER: the back of the armour's free hand, swung through", "PLACEHOLDER HINT: when its free arm draws back across its chest, the slap comes. Dodge back, out of its reach."),
        };

        [MenuItem("GlorifiedBody/Content/Build Death Screen Content (after the writer's CSV changes)", priority = 24)]
        public static void Build()
        {
            DeathScreenContent content = AssetDatabase.LoadAssetAtPath<DeathScreenContent>(MenuLoopSetup.DeathContentPath);
            if (content == null)
            {
                content = ScriptableObject.CreateInstance<DeathScreenContent>();
                AssetDatabase.CreateAsset(content, MenuLoopSetup.DeathContentPath);
            }
            int rows = Fill(content);
            EditorUtility.SetDirty(content);
            AssetDatabase.SaveAssets();
            Debug.Log($"[DeathScreenSetup] {MenuLoopSetup.DeathContentPath}: {rows} writer rows, {content.entries.Count} entries.");
        }

        /// <summary>The default hint, for a killer with no screen of its own (round 639, CANON).</summary>
        public const string FallbackHint = "Every attack shows itself before it lands: a line, a ring, or a raised arm. Step out of it before it closes, then hit back before they can set up again.";

        /// <summary>Entries that go (round 639, CANON: the softlock of the gurney has no death screen; its card of round 319 is the only text).</summary>
        public static readonly string[] Retired = { "softlock_gurney" };

        /// <summary>Removes the retired entries. Returns how many went.</summary>
        public static int Retire(DeathScreenContent content) => content.entries.RemoveAll(e => e != null && System.Array.IndexOf(Retired, e.killerId) >= 0);

        /// <summary>The writer's rows, then the placeholders. Returns the number of writer rows read.</summary>
        public static int Fill(DeathScreenContent content)
        {
            int rows = 0;
            string path = Path.GetFullPath(WriterCsv);
            if (File.Exists(path))
            {
                List<string[]> table = ReadCsv(File.ReadAllText(path));
                foreach (DeathScreenContent.Entry old in content.entries) old.moreHints.Clear();
                var seen = new HashSet<string>();
                for (int i = 1; i < table.Count; i++)
                {
                    string[] r = table[i];
                    if (r.Length < 4 || string.IsNullOrWhiteSpace(r[0])) continue;
                    DeathScreenContent.Entry e = Upsert(content, r[0].Trim());
                    if (!seen.Add(e.killerId))
                    {
                        // A second row of the same killer adds a hint (round 163: more than one hint for one archetype).
                        if (!string.IsNullOrWhiteSpace(r[3]) && !e.moreHints.Contains(r[3].Trim())) e.moreHints.Add(r[3].Trim());
                        continue;
                    }
                    e.pictureNote = r[1].Trim();
                    e.voiceText = r[2].Trim();
                    e.hint = r[3].Trim();
                    rows++;
                }
            }
            else
            {
                Debug.LogWarning($"[DeathScreenSetup] no writer file at {path}: placeholders only.");
            }

            foreach ((string id, string classId, string note, string hint) in Placeholders)
            {
                if (content.Exact(id) != null) continue;
                DeathScreenContent.Entry parent = string.IsNullOrEmpty(classId) ? null : content.Exact(classId);
                content.entries.Add(new DeathScreenContent.Entry
                {
                    killerId = id,
                    pictureNote = note,
                    hint = hint,
                    voiceText = parent != null ? parent.voiceText : ""
                });
            }
            // The CANON hints that wait for a row of their own (round 163): the human shield is one of the soldier's hints, never
            // the guard's. Every soldier that shoots gets it; a grenade or the gas does not stop for a held person.
            foreach (DeathScreenContent.Entry e in content.entries)
            {
                bool shoots = e.killerId == "soldier" || (e.killerId.StartsWith("soldier_") && e.killerId != "soldier_gas" && e.killerId != "soldier_grenades");
                if (shoots && e.hint != HumanShieldHint && !e.moreHints.Contains(HumanShieldHint)) e.moreHints.Add(HumanShieldHint);
            }
            // The writer's death lines (game/death_lines.csv: enemy, when, line, direction): every line of an id with a row. The
            // speaker is the row's (the part of voice_line before the colon). The "when" rule is not read yet (§3.6).
            string lines = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(WriterCsv), "death_lines.csv"));
            foreach (DeathScreenContent.Entry e in content.entries) { e.moreLines.Clear(); e.linePersonalities.Clear(); e.lineWhens.Clear(); }
            if (File.Exists(lines))
            {
                List<string[]> table = ReadCsv(File.ReadAllText(lines));
                // Sweep item 15: a "personality" column wins when the writer adds it; else the first word of the direction (round 138).
                int pcol = table.Count > 0 ? System.Array.FindIndex(table[0], h => h.Trim().ToLowerInvariant() == "personality") : -1;
                for (int i = 1; i < table.Count; i++)
                {
                    string[] r = table[i];
                    if (r.Length < 3 || string.IsNullOrWhiteSpace(r[0])) continue;
                    DeathScreenContent.Entry e = content.Exact(r[0].Trim());
                    if (e == null) continue;
                    int colon = e.voiceText.IndexOf(':');
                    string speaker = colon > 0 ? e.voiceText.Substring(0, colon) : "";
                    string line = string.IsNullOrEmpty(speaker) ? r[2].Trim() : speaker + ": " + r[2].Trim();
                    if (line != e.voiceText && !e.moreLines.Contains(line))
                    {
                        e.moreLines.Add(line);
                        string own = pcol >= 0 && r.Length > pcol ? r[pcol].Trim().ToLowerInvariant() : "";
                        e.linePersonalities.Add(!string.IsNullOrEmpty(own) ? own : PersonalityOf(r.Length > 3 ? r[3] : ""));
                        e.lineWhens.Add(r[1].Trim().ToLowerInvariant()); // the when (DEMO_PLAN §3.6): any, fireteam, group, after a short
                    }
                }
            }
            Retire(content);
            content.fallback.hint = FallbackHint;
            content.fallback.pictureNote = "PLACEHOLDER: the room from the floor"; // no picture yet (round 639 keeps the note)
            return rows;
        }

        /// <summary>
        /// The personality of a death line (round 138): the first word of its direction ("overconfident; too loud; ..."),
        /// when it is a personality of the bark book; else "" (the PA, the presenter, the ward sister).
        /// </summary>
        public static string PersonalityOf(string direction)
        {
            string first = (direction ?? "").Split(';')[0].Trim().ToLowerInvariant();
            foreach (string enemy in new[] { "guard", "soldier", "armour", "nurse", "labworker" })
                if (System.Array.IndexOf(GlorifiedBody.Enemy.BarkBook.PersonalitiesOf(enemy), first) >= 0) return first;
            return "";
        }

        private static DeathScreenContent.Entry Upsert(DeathScreenContent content, string id)
        {
            DeathScreenContent.Entry e = content.Exact(id);
            if (e != null) return e;
            e = new DeathScreenContent.Entry { killerId = id };
            content.entries.Add(e);
            return e;
        }

        /// <summary>A CSV reader for the writer's files: commas, double quotes, "" inside quotes, CRLF or LF.</summary>
        public static List<string[]> ReadCsv(string text)
        {
            var rows = new List<string[]>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else cell.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(cell.ToString());
                    cell.Clear();
                    if (row.Count > 1 || row[0].Length > 0) rows.Add(row.ToArray());
                    row.Clear();
                }
                else cell.Append(c);
            }
            if (cell.Length > 0 || row.Count > 0)
            {
                row.Add(cell.ToString());
                rows.Add(row.ToArray());
            }
            return rows;
        }
    }
}
#endif
