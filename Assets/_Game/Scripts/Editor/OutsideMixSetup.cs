using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Audio;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// The table of the rain and the sirens by room (rounds 791 and 792): Resources/Audio/outside_mix.asset, read by OutsideMix.
    /// Build adds the rows that are missing and keeps every row that stands (Bruno tunes the numbers in the asset by ear);
    /// "-gbReset 1" writes every row again from the list here.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.OutsideMixSetup.Build
    /// </summary>
    public static class OutsideMixSetup
    {
        public const string AssetPath = "Assets/_Game/Resources/Audio/outside_mix.asset";

        /// <summary>The floors that open the sirens (Room.floor): floor 1 and what she reaches only from it.</summary>
        public static readonly string[] SirenFloors = { "demo_1", "act1_towers", "act1_records" };

        /// <summary>
        /// room, rain on glass, rain on the wall, sirens, why. The first seven rows are the levels of round 791. The others are
        /// PROPOSED: each room of the build with glass to the outside, and the rooms that open on the entrance hall.
        /// </summary>
        public static readonly (string room, float glass, float wall, float sirens, string note)[] Rows =
        {
            ("G13b", 0.40f, 0f, 1.00f, "the entrance hall: its glass roof (round 782), the street at the shutters. Round 791."),
            ("E2", 1.00f, 0f, 0.35f, "the sky bridge: glass walls and a glass roof. Round 791."),
            ("E1", 0f, 0.50f, 0.20f, "the top of tower 1. Round 791."),
            ("E5", 0f, 0.50f, 0.20f, "the top of tower 1. Round 791."),
            ("G12", 0f, 0.50f, 0.20f, "the top of tower 1. Round 791."),
            ("E3", 0f, 0.50f, 0.20f, "the top of tower 2. Round 791."),
            ("E4", 0f, 0.50f, 0.20f, "the top of tower 2. Round 791."),
            ("T2b", 0f, 0.30f, 0.10f, "PROPOSED: the records floor, half the height of the tower, no window."),
            ("G5", 0.50f, 0f, 0.30f, "PROPOSED: the foyer, its skylight (Foyer_Skylight), a spoke door on the entrance hall."),
            ("G18", 0.45f, 0f, 0.15f, "PROPOSED: the Dining Hall, its skylights and the honeycomb window on the garden (T72)."),
            ("G4", 0.35f, 0f, 0f, "PROPOSED: the chapel, its skylight disc."),
            ("P1", 0.30f, 0f, 0.15f, "PROPOSED: the wing corridor, the window at its east end (P1_End_Window)."),
            ("W9", 0.30f, 0f, 0.25f, "PROPOSED: the ward counter, the window on the yard and its vans. The sirens wait for floor 1."),
            ("G20", 0f, 0.15f, 0.45f, "PROPOSED: no window; the gallery opens on the entrance hall."),
            ("G7", 0f, 0.15f, 0.45f, "PROPOSED: no window; it opens on the entrance hall."),
            ("G1", 0f, 0.15f, 0.45f, "PROPOSED: no window; the stair landing opens on the entrance hall."),
            ("G24", 0f, 0.10f, 0.30f, "PROPOSED: no window; the clinic opens on the entrance hall."),
            ("G13", 0f, 0.10f, 0.30f, "PROPOSED: no window; admissions opens on the entrance hall."),
        };

        [MenuItem("GlorifiedBody/Content/Build the Outside Sound Mix (rain and sirens by room)", priority = 31)]
        public static void Build()
        {
            bool reset = Arg("-gbReset") == "1";
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            OutsideMixTable table = AssetDatabase.LoadAssetAtPath<OutsideMixTable>(AssetPath);
            bool made = table == null;
            if (made)
            {
                table = ScriptableObject.CreateInstance<OutsideMixTable>();
                AssetDatabase.CreateAsset(table, AssetPath);
            }
            if (made || reset || table.sirenFloors == null || table.sirenFloors.Count == 0) table.sirenFloors = SirenFloors.ToList();
            if (reset) table.rows = new List<OutsideMixTable.Row>();
            // The T91 loops come at one loudness (-20 LUFS): each layer plays at 1, and the number of a room alone is the mix.
            if (made || reset) { table.rainGlassVolume = 1f; table.rainWallVolume = 1f; table.sirensVolume = 1f; }
            int added = 0;
            foreach ((string room, float glass, float wall, float sirens, string note) in Rows)
            {
                if (table.Find(room) != null) continue; // a row that stands keeps its numbers
                table.rows.Add(new OutsideMixTable.Row { room = room, rainGlass = glass, rainWall = wall, sirens = sirens, note = note });
                added++;
            }
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            Debug.Log($"[OutsideMix] {AssetPath}: {table.rows.Count} rows ({added} added{(made ? ", a new asset" : "")}{(reset ? ", reset" : "")}), the fade {table.fadeSeconds:0.0} s, the siren floors {string.Join(", ", table.sirenFloors)}.\n"
                + string.Join("\n", table.rows.Select(r => $"  {r.room,-5} rain glass {r.rainGlass:0.00}  rain wall {r.rainWall:0.00}  sirens {r.sirens:0.00}  {r.note}")));
        }

        private static string Arg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : "";
        }
    }
}
