using UnityEngine;
using GlorifiedBody.Player;

namespace GlorifiedBody.Interaction
{
    public enum ItemKind
    {
        /// <summary>A thing she carries that takes a slot: a prop to throw, a tool.</summary>
        Object = 0,
        /// <summary>A record she can read. Mission critical: no slot.</summary>
        Log = 1,
        /// <summary>A key, a card. Mission critical: no slot.</summary>
        Key = 2,
        /// <summary>A pill or a capsule: it goes to the drug count and takes a slot.</summary>
        Drug = 3,
        /// <summary>Another mission-critical item (the injector): no slot.</summary>
        Critical = 4,
        /// <summary>A floor plan: the whole floor shows on the map (Bruno, 2026-10-31). No slot.</summary>
        Map = 5,
        /// <summary>An audio log: it plays while she walks (Bruno, 2026-10-31). No slot.</summary>
        AudioLog = 6
    }

    /// <summary>One line of an audio log: when it starts in the clip, who speaks, the words (the subtitle).</summary>
    [System.Serializable]
    public struct TapeLine
    {
        public float at;
        public string speaker;
        [TextArea(1, 3)] public string text;
        [Tooltip("The line does not show while this story flag is up (the gear log's own beat, round 145). Empty: always.")]
        public string skipIfFlag;
    }

    /// <summary>
    /// One item (Bruno, 2026-10-22): she picks it up after a confirmation. Mission-critical items (keys, logs,
    /// the injector) take no space; the grabbables (pills, objects) take one slot each, and the slots come from
    /// the outfit. A log carries its text, a drug its type. The words are placeholders until the writer gives them.
    /// </summary>
    [CreateAssetMenu(fileName = "item", menuName = "GlorifiedBody/Item")]
    public sealed class ItemDefinition : ScriptableObject
    {
        public string itemId = "item";
        public string displayName = "ITEM";

        // The writer, 2026-11-06: before the story beat the mk_edgar capsule is only an unknown capsule (Bruno: "marked as
        // \"unknow capsule\" and cannot be used until this story beat").
        private bool IsUnknown => kind == ItemKind.Drug && drugType == DrugType.NalconMind && !PsychicPowers.EdgarUnlocked;
        public string ShownName => IsUnknown ? "UNKNOWN CAPSULE" : displayName;
        public string ShownDescription => IsUnknown ? "A drug. A violet capsule in an unmarked tin. No stock label and no dose. Nothing tells her what it does. One slot." : description;

        /// <summary>A name inside a question ("Take the MK capsule?"): lower case, but MK stays MK.</summary>
        public static string Spoken(string name)
        {
            string[] words = (name ?? "").ToLowerInvariant().Split(' ');
            for (int i = 0; i < words.Length; i++)
            {
                if (words[i] == "mk") words[i] = "MK";
            }
            return string.Join(" ", words);
        }
        public ItemKind kind = ItemKind.Object;
        public DrugType drugType = DrugType.Nalcon;
        [Tooltip("The colour of the item's cell in the inventory and of its unlit material in the room.")]
        public Color colour = Color.white;
        [TextArea(2, 4)] public string description = "";
        [TextArea(6, 20)] public string logText = "";
        [Tooltip("A log: the story flag its reading raises (round 18: L9, her care chart, unlocks the feed). Empty: none.")]
        public string readFlag = "";

        /// <summary>She reads the log (the pickup's reader or the inventory's): its flag goes up.</summary>
        public static void MarkRead(ItemDefinition item)
        {
            if (item != null && !string.IsNullOrEmpty(item.readFlag)) GlorifiedBody.Saving.StoryFlags.Raise(item.readFlag);
        }
        [Tooltip("A floor plan (kind Map): the id of the floor it shows (MapAtlas).")]
        public string mapFloor = "";
        [Tooltip("An audio log (kind AudioLog): the recording.")]
        public AudioClip audioClip;
        [Tooltip("An audio log: its lines, in order of time.")]
        public System.Collections.Generic.List<TapeLine> tapeLines = new System.Collections.Generic.List<TapeLine>();

        [Tooltip("A document (a log or an audio log): its words are needed to progress (a code, a clue, a route). The inventory lists it first (Bruno, 2026-12-07). Set by DemoDocuments.")]
        public bool neededToProgress;
        [Tooltip("A document: its in-world date, in days from 00:00 of 30 December, the night of the demo (31 Dec 01:52 is 1.078). The inventory lists the older first (Bruno, 2026-12-07). Set by DemoDocuments.")]
        public float datedDays;

        /// <summary>A log or an audio log: the logs list of the inventory.</summary>
        public bool IsDocument => kind == ItemKind.Log || kind == ItemKind.AudioLog;

        /// <summary>
        /// The order of the documents in the inventory (Bruno, 2026-12-07: "critical docs (ones with info necessary to progress)
        /// go on top ... the ones with just lore can be organized by oldest to newest"). The documents needed to progress come
        /// first, then the rest. In each group one rule: the oldest date first, then the order she found them. The found order
        /// is the order of the list (the critical list of the inventory, which a save keeps).
        /// </summary>
        public static System.Collections.Generic.List<ItemDefinition> InDocumentOrder(System.Collections.Generic.IReadOnlyList<ItemDefinition> found)
        {
            var order = new System.Collections.Generic.List<int>(found.Count);
            for (int i = 0; i < found.Count; i++) order.Add(i);
            order.Sort((a, b) =>
            {
                ItemDefinition x = found[a], y = found[b];
                bool xNeeded = x != null && x.neededToProgress, yNeeded = y != null && y.neededToProgress;
                if (xNeeded != yNeeded) return xNeeded ? -1 : 1;
                int byDate = (x != null ? x.datedDays : 0f).CompareTo(y != null ? y.datedDays : 0f);
                return byDate != 0 ? byDate : a.CompareTo(b);
            });
            var sorted = new System.Collections.Generic.List<ItemDefinition>(found.Count);
            foreach (int i in order) sorted.Add(found[i]);
            return sorted;
        }

        /// <summary>Keys, logs, floor plans, audio logs and the critical items take no slot (Bruno, 2026-10-22).</summary>
        public bool IsCritical => kind == ItemKind.Log || kind == ItemKind.Key || kind == ItemKind.Critical || kind == ItemKind.Map || kind == ItemKind.AudioLog;

        public const string ResourceFolder = "Items";
        private static System.Collections.Generic.Dictionary<string, ItemDefinition> byId;

        /// <summary>The item with the id, from Resources/Items (a loaded save names its items by id), or null.</summary>
        public static ItemDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (byId == null)
            {
                byId = new System.Collections.Generic.Dictionary<string, ItemDefinition>();
                foreach (ItemDefinition item in Resources.LoadAll<ItemDefinition>(ResourceFolder))
                    if (item != null && !byId.ContainsKey(item.itemId)) byId[item.itemId] = item;
            }
            return byId.TryGetValue(id, out ItemDefinition found) ? found : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => byId = null;
    }
}
