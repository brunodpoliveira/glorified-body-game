using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The challenge mode (CANON, round 378, Bruno: "re3's mercenaries mode. all powers unlocked, no short, all doors unlocked. pure
    /// combat; the performance is timed and tracked"). The first map is the whole of act 1. When Act1 loads with Requested on, the
    /// level changes before its Start, as the walk mode does (Act1WalkMode): no story beat, no cutscene, no softlock, no save
    /// machine, every door open, every power unlocked, no SHORT. The enemies stand at their posts. The rooms that no doorway
    /// reaches from her start (the islands: the story travels there by a card or a cutscene) are not in the map: their figures go.
    /// A ChallengeRun object then puts on the outfit and the loadout of the player's pick, keeps the clock, calls the waves of the
    /// response team and ends the run. The menu: MainMenuUI, CHALLENGE (ChallengeMenuUI).
    /// PROPOSED (DEMO_PLAN §13b): the slots (bare 4, guard 8, heavy armour 14), the loadout list, the waves, the grade.
    /// </summary>
    public static class ChallengeMode
    {
        public const string Scene = "Act1";
        public const string MapId = "act1";
        public const string MapName = "ACT 1  THE HOSPITAL";
        /// <summary>The room where the run starts (her place in the scene, the bed of the Hold).</summary>
        public const string StartRoom = "H1";

        /// <summary>The outfits of round 378, in the order of the menu.</summary>
        public static readonly string[] Outfits = { "nude", "guard", "heavy_armour" };

        /// <summary>The menu name of an outfit (round 378 calls the nude outfit "bare").</summary>
        public static string OutfitName(string outfitId) =>
            outfitId == "nude" ? "BARE" : outfitId == "guard" ? "GUARD" : outfitId == "heavy_armour" ? "HEAVY ARMOUR" : (outfitId ?? "").ToUpperInvariant();

        /// <summary>
        /// What the loadout can carry: the grabbables of act 1, all capsules and pills (no carried object of act 1 takes a slot). The
        /// SHORT capsule is out: the mode has no SHORT. PROPOSED.
        /// </summary>
        public static readonly DrugType[] LoadoutTypes = { DrugType.Nalcon, DrugType.NalconFire, DrugType.NalconLift, DrugType.DFelon, DrugType.NalconMind };

        /// <summary>The flags of the mode: every power (mk_edgar, mk_sargon, mk_estate), the feed open, the tube of the Hold out.</summary>
        public static readonly string[] Flags =
        {
            PsychicPowers.EdgarFlag, PsychicPowers.SargonFlag, PsychicPowers.EstateFlag,
            Feeding.UnlockFlag, FirstFeed.DoneFlag, FirstFeed.TapeFlag, "hold_tube_out",
        };

        /// <summary>One pick of the menu: the map, the outfit, and the count of each drug (indexed by DrugType).</summary>
        public sealed class Setup
        {
            public string map = MapId;
            public string outfit = "nude";
            public int[] loadout = new int[System.Enum.GetValues(typeof(DrugType)).Length];

            public int Total
            {
                get
                {
                    int total = 0;
                    foreach (int n in loadout) total += Mathf.Max(0, n);
                    return total;
                }
            }

            public int Count(DrugType type) => loadout[(int)type];

            public Setup Clone() => new Setup { map = map, outfit = outfit, loadout = (int[])loadout.Clone() };

            /// <summary>The words of the loadout for the result file ("Nalcon:2 DFelon:1").</summary>
            public string Words()
            {
                var parts = new List<string>();
                foreach (DrugType type in LoadoutTypes) if (Count(type) > 0) parts.Add($"{type}:{Count(type)}");
                return string.Join(" ", parts);
            }

            public static Setup For(string outfitId) => new Setup { outfit = outfitId, loadout = DefaultLoadout(outfitId) };
        }

        /// <summary>The pick of the menu for the next run (the menu and the tests set it).</summary>
        public static Setup Chosen;
        /// <summary>The next load of Act1 is a challenge run (the menu, Retry and the tests set it; the load clears it).</summary>
        public static bool Requested;
        /// <summary>The mode is on in the scene now.</summary>
        public static bool Active { get; private set; }
        /// <summary>The setup of the run in the scene now.</summary>
        public static Setup Running { get; private set; }
        /// <summary>The main menu opens the challenge screens when it loads (Quit from a run, PROPOSED).</summary>
        public static bool ReturnToMenu;
        public static int Doors, Scripts, IslandFigures, SaveMachines, HeldReleased;
        /// <summary>The rooms of the map: the ones a doorway reaches from her start.</summary>
        public static readonly HashSet<string> MapRooms = new HashSet<string>();

        /// <summary>The slots of the outfit (OutfitProfile.itemSlots: bare 4, guard 8, heavy armour 14).</summary>
        public static int Slots(string outfitId)
        {
            OutfitProfile o = GlorifiedBody.Interaction.OutfitChange.Load(outfitId);
            return o != null ? o.itemSlots : 4;
        }

        /// <summary>
        /// The loadout the menu offers first: the slots full, one of each in the order of LoadoutTypes, then again (bare: a WARSPITE, an
        /// EREBUS, an ORZABAL and a second wind pill). PROPOSED.
        /// </summary>
        public static int[] DefaultLoadout(string outfitId)
        {
            var counts = new int[System.Enum.GetValues(typeof(DrugType)).Length];
            int slots = Slots(outfitId);
            for (int i = 0; i < slots; i++) counts[(int)LoadoutTypes[i % LoadoutTypes.Length]]++;
            return counts;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Requested = false;
            Active = false;
            ReturnToMenu = false;
            Running = null;
            Chosen = null; // the outfit assets load on the first use (not during the subsystem registration)
            PsychicStats.NoShort = false;
            MapRooms.Clear();
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        /// <summary>The pick of the menu, the default pick when none was made yet.</summary>
        public static Setup Pick => Chosen ??= Setup.For("nude");

        private static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            Active = Requested && scene.name == Scene;
            PsychicStats.NoShort = Active;
            if (!Active) return;
            Requested = false;
            Running = Pick.Clone();
            Apply(scene);
        }

        /// <summary>After the Awake of the scene, before its Start (as Act1WalkMode): the beats never start, the doors open.</summary>
        private static void Apply(Scene scene)
        {
            Doors = Scripts = IslandFigures = SaveMachines = HeldReleased = 0;
            foreach (string flag in Flags) StoryFlags.Raise(flag);
            Scripts = Act1WalkMode.StopScripts(scene);
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (MonoBehaviour b in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    // The softlock of the Hold (no story, no lesson), and the reinforcement of the story (the run calls its own waves).
                    if (b is GlorifiedBody.Interaction.HoldSoftlock || b is TeamReinforcement)
                    {
                        if (b.enabled) Scripts++;
                        b.enabled = false;
                    }
                }
            Doors = Act1WalkMode.OpenDoors();

            // No save machine, no checkpoint (SaveSystem refuses to write in the mode too).
            foreach (SavePoint p in Object.FindObjectsByType<SavePoint>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { p.gameObject.SetActive(false); SaveMachines++; }
            foreach (CheckpointPoint p in Object.FindObjectsByType<CheckpointPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { p.gameObject.SetActive(false); SaveMachines++; }

            // A figure the story holds until a beat (the guards of H3, the scientist of H2) stands at its post awake: its flag goes up.
            foreach (GlorifiedBody.Enemy.SoldierBrain brain in Object.FindObjectsByType<GlorifiedBody.Enemy.SoldierBrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (brain.ScriptHeld && !string.IsNullOrEmpty(brain.HoldFlag) && !StoryFlags.Has(brain.HoldFlag)) { StoryFlags.Raise(brain.HoldFlag); HeldReleased++; }

            // The map: the rooms a doorway reaches from her start. The figures of the other rooms go.
            MapRooms.Clear();
            var open = new Queue<string>();
            var links = new Dictionary<string, List<string>>();
            foreach (Room r in Room.All)
                foreach (Room.Exit e in r.exits)
                {
                    if (string.IsNullOrEmpty(e.to) || Room.Of(e.to) == null) continue;
                    if (!links.TryGetValue(r.id, out List<string> a)) links[r.id] = a = new List<string>();
                    if (!links.TryGetValue(e.to, out List<string> b)) links[e.to] = b = new List<string>();
                    a.Add(e.to);
                    b.Add(r.id);
                }
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Room start = lucy != null ? Room.At(lucy.transform.position + Vector3.up * 0.1f) : null;
            string first = start != null ? start.id : StartRoom;
            if (Room.Of(first) != null) { MapRooms.Add(first); open.Enqueue(first); }
            while (open.Count > 0)
            {
                string id = open.Dequeue();
                if (!links.TryGetValue(id, out List<string> next)) continue;
                foreach (string n in next) if (MapRooms.Add(n)) open.Enqueue(n);
            }
            var islands = new List<string>();
            foreach (Room r in Room.All)
            {
                if (MapRooms.Contains(r.id)) continue;
                islands.Add(r.id);
                Transform figures = r.transform.Find("[Figures]");
                if (figures != null && figures.gameObject.activeSelf) { IslandFigures += figures.childCount; figures.gameObject.SetActive(false); }
            }

            var run = new GameObject("[ChallengeRun]");
            SceneManager.MoveGameObjectToScene(run, scene);
            run.AddComponent<ChallengeRun>();
            Debug.Log($"[Challenge] the mode on {Running.map}, outfit {Running.outfit}, loadout '{Running.Words()}': {Scripts} scripts off, {Doors} doors open, "
                + $"{SaveMachines} save machines off, {HeldReleased} held figures awake, {MapRooms.Count} rooms in the map, islands off: {string.Join(" ", islands)} ({IslandFigures} figures)");
        }
    }
}
