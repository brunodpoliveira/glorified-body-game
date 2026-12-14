#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GlorifiedBody.Interaction;

namespace GlorifiedBody.Editor.Demo
{
    /// <summary>
    /// The order of the documents in the inventory (Bruno, 2026-12-07: "critical docs (ones with info necessary to progress)
    /// go on top of the inventory section of them and the ones with just lore can be organized by oldest to newest").
    /// One row for each document: needed to progress or not, and its in-world date. The date is in days from 00:00 of
    /// 30 December, the night of the demo (DEMO_PLAN §8, round 61). The night runs into 31 December: the cameras go off at
    /// 01:52 (L5), so 31 Dec 01:52 is 1.078. A row marked PROPOSED has no date in its words: the date is a proposal for Bruno.
    /// ItemAssets.Item stamps each item when a builder makes it. To stamp the assets that exist:
    /// tools/unity.sh exec GlorifiedBody.Editor.Demo.DemoDocuments.StampAll
    /// </summary>
    public static class DemoDocuments
    {
        /// <summary>Her voice during the night of play, after the breakout (the art logs, N2): one date, so the found order decides.</summary>
        public const float Tonight = 1.1f;

        private static readonly Dictionary<string, (bool needed, float days)> Rows = new Dictionary<string, (bool, float)>
        {
            // Needed to progress: a route, a code, a clue (DEMO_PLAN §8 and §10).
            ["stevens_note"] = (true, 1.073f),           // 31 Dec 01:45, PROPOSED: just before he turns the cameras off. It points to the printout
            ["note_g8_it"] = (true, -365f),              // a year ago, PROPOSED: an old note on a monitor. The order of the units (§10.1)
            ["l30_release_card"] = (true, -365f),        // a year ago, PROPOSED: a standing card. Where the duty key is (§8 L30)
            ["l17_health_note"] = (true, -23f),          // 7 Dec, PROPOSED: after L15 (2 Dec) and L16. The EMERGENCY STOP (§10.4)
            ["note_g16_riser"] = (true, -2f),            // 28 Dec, PROPOSED: "it was here Tuesday" (22 Dec). The crates cross the gap (§10.3)
            ["l10_parking_ticket"] = (true, 1.07f),      // 31 Dec, PROPOSED: Stevens tapes it tonight. The car (§8 L10)
            ["art_a6"] = (true, Tonight),                // Puritas: the year, the clue of the art puzzle (§10.5b)
            ["art_a7"] = (true, Tonight),                // the Vestal Tuccia
            ["art_a8"] = (true, Tonight),                // Modesty
            ["art_a9"] = (true, Tonight),                // the Veiled Christ

            // Lore, the oldest first.
            ["note_w15_handbook"] = (false, -1095f),     // three years ago, PROPOSED: a page of the staff handbook
            ["l13_standing_order"] = (false, -1095f),    // three years ago, PROPOSED: after the tower fire
            ["l22_evaluation"] = (false, -730f),         // two years ago, PROPOSED: unit one against culture six
            ["l49_unit_one_review"] = (false, -700f),    // S.A.'s memo, after the evaluation L22, before L23 (round 730)
            ["l23_growth_study"] = (false, -550f),       // 18 months ago, PROPOSED: after the evaluation, before Azoth runs the floors
            ["l14_union_letter"] = (false, -400f),       // 13 months ago, PROPOSED: "since then", after the standing order
            ["l3_code_silver_card"] = (false, -365f),    // a year ago, PROPOSED: a standing card
            ["l43_ons_schedule"] = (false, -365f),       // a year ago, PROPOSED: the contract behind the retainer of L42
            ["l7_session_note"] = (false, -290f),        // 15 March, PROPOSED: session 4,211, before the incident of June
            ["l36_incident_tape"] = (false, -201f),      // 12 June, PROPOSED: INCIDENT 0612, "months ago"
            ["l35_frame_protocol"] = (false, -199f),     // 14 June, PROPOSED: the Hold's protocol, after the transfer
            ["l38_v1_end_of_support"] = (false, -119f),  // 2 Sep: DATE 09/02
            ["l19_incident_review"] = (false, -60f),     // 31 Oct, PROPOSED: the six-day hold of V4 unit two, before her chart's six days
            ["l47_delivery_note"] = (false, -59f),       // 1 Nov: DATE 11/01, the delivery note of the four copies (L47, round 639)
            ["l48_cold_register"] = (false, -30f),       // the register of transfers of W16, dated by its last entry (round 730)
            ["l25_winter_schedule"] = (false, -29f),     // 1 Dec, PROPOSED: before the 25th
            ["l15_facilities_memo"] = (false, -28f),     // 2 Dec: DATE 12/02
            ["l21_facilities_notice"] = (false, -27f),   // 3 Dec, PROPOSED: "starting Monday" (7 Dec), "its December"
            ["l16_counsel_note"] = (false, -26f),        // 4 Dec, PROPOSED: the answer to L15
            ["l39_occupancy_sensing"] = (false, -16f),   // 14 Dec, PROPOSED: after Azoth takes floor 2 (L21)
            ["l29_holiday_roster"] = (false, -15f),      // 15 Dec, PROPOSED: the roster of 23 Dec to 2 Jan
            ["l28_law_flyer"] = (false, -12f),           // 18 Dec, PROPOSED
            ["l33_chef_note"] = (false, -10f),           // 20 Dec, PROPOSED: before the 25th
            ["l20_calibration"] = (false, -10f),         // 20 Dec, PROPOSED: day eleven of the mapping, cleared for the transfer
            ["l26_gene_birthday"] = (false, -7.24f),     // 22 Dec 18:14: the newest email of the chain
            ["l24_colton_thread"] = (false, -6f),        // 24 Dec: Denise's email and the auto-reply, the newest of the chain
            ["l27_the_25th"] = (false, -5f),             // 25 Dec, PROPOSED: the thread about the 25th
            ["l11_memo"] = (false, -4f),                 // 26 Dec, PROPOSED: after the dose change of day 0 (22 Dec)
            ["l32_comment_card"] = (false, -3f),         // 27 Dec, PROPOSED: after Christmas
            ["l18_stock_ledger"] = (false, -2f),         // 28 Dec, PROPOSED: RECOUNT DUE
            ["l46_chapel_notice"] = (false, -2f),        // 28 Dec, PROPOSED: the week of Monday, December 28 (round 616)
            ["l37_union_sheet"] = (false, -1f),          // 29 Dec, PROPOSED: "Christmas was the last straw", the notice pinned over it
            ["note_w15_pizza"] = (false, -1f),           // 29 Dec, PROPOSED: "since the 25th"
            ["l4_whiteboard"] = (false, -1f),            // 29 Dec, PROPOSED: SCHEDULED
            ["l42_ons_invoice"] = (false, -0.298f),      // 29 Dec 16:51: the newest email of the chain
            ["l9_care_chart"] = (false, 0.25f),          // 30 Dec 06:00, PROPOSED: the daily chart, last dose 6 days ago
            ["l2_patient_chart"] = (false, 0.33f),       // 30 Dec 08:00, PROPOSED: the chart at the foot of the bed
            ["l31_reservation_book"] = (false, 0.5f),    // 30 Dec: DEC 30, the book of tonight
            ["l45_book_of_intentions"] = (false, 0.6f),  // 30 Dec, PROPOSED: the last entry, "For whoever is in surgery tonight" (round 616)
            ["l34_key_log"] = (false, 0.75f),            // 30 Dec 18:00: the last line, OUT 18:00
            ["l8_prayer_card"] = (false, 0.75f),         // 30 Dec, PROPOSED: "Tonight we pray"
            ["l40_temperature_log"] = (false, 1f),       // 31 Dec 00:00: the last line with a reading
            ["l5_security_logbook"] = (false, 1.078f),   // 31 Dec 01:52: the last entry
            ["art_a1"] = (false, Tonight),               // her voice tonight: the palms
            ["art_a2"] = (false, Tonight),               // the tree
            ["art_a3"] = (false, Tonight),               // the verse under the gear
            ["art_a4"] = (false, Tonight),               // the architecture
            ["art_a5"] = (false, Tonight),               // the gear
            ["log_n2_things_to_come"] = (false, Tonight),// her voice about the cartoon
            ["l12_till_sheet"] = (false, 1.244f),        // 31 Dec 05:52: the bulletin, read in the coda
        };

        /// <summary>The ids of the documents of the table (the tests).</summary>
        public static IEnumerable<string> Ids => Rows.Keys;

        /// <summary>Sets the two fields of a document of the table. Any other item stays as it is.</summary>
        public static bool Stamp(ItemDefinition item)
        {
            if (item == null || !Rows.TryGetValue(item.itemId, out (bool needed, float days) row)) return false;
            if (item.neededToProgress == row.needed && Mathf.Approximately(item.datedDays, row.days)) return false;
            item.neededToProgress = row.needed;
            item.datedDays = row.days;
            EditorUtility.SetDirty(item);
            return true;
        }

        /// <summary>Stamps every item asset of Resources/Items, and warns about a document with no row.</summary>
        public static void StampAll()
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:ItemDefinition", new[] { ItemAssets.ItemsFolder }))
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (item == null) continue;
                if (Stamp(item)) changed++;
                else if (item.IsDocument && !Rows.ContainsKey(item.itemId) && !item.itemId.StartsWith("test_"))
                    Debug.LogWarning($"[DemoDocuments] no row for the document {item.itemId}: it sorts as lore of the night (day 0)");
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[DemoDocuments] stamped {changed} documents");
        }
    }
}
#endif
