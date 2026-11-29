using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Combat;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// When the firemen come (Bruno, RULINGS round 526, CANON): "to avoid fireman farming:
    ///   1 - they only spawn in rooms where 4 or more enemies (not people, enemies so civvies don't count) died, and at least one burned
    ///   2 - they only spawn 3x times max thorought the act 1 campaign
    ///   3 - they appear after the player left and some time has passed without them returning to that room (say 3-4 minutes). the
    ///       timer does not reset, only freezes
    ///   4 - they appear if the player saves, quits, then loads in again. timer disregarded".
    /// Made at the load of the Act1 scene (no scene object). The deaths, the burn and the visits are story flags, so the saves keep
    /// them: fire_kills:&lt;room&gt;:&lt;n&gt;, fire_burned:&lt;room&gt;, firemen_came:&lt;room&gt;. The timer lives in memory only: after a load
    /// it does not count (rule 4). A room with firemen from before a load gets them again at the load, so their bodies come back
    /// (RoomGore finds the dead by their scene path). Three firemen a visit, one of each type (round 531, PROPOSED count): A the axe
    /// (he tends a body and runs), B the gas launcher (he fights), C the extinguisher (he sprays and runs). They come while she does
    /// not see the room. The delay is PROPOSED (3.5 min).
    /// </summary>
    public sealed class FiremanDirector : MonoBehaviour
    {
        public const string SceneName = "Act1";
        public const int KillsNeeded = 4, MaxVisits = 3;
        /// <summary>The time she must be away from the room (round 526: "say 3-4 minutes"). The tests shorten it.</summary>
        public static float DelaySeconds = 210f;

        public const string KillsPrefix = "fire_kills:", BurnedPrefix = "fire_burned:", CamePrefix = "firemen_came:";

        public static FiremanDirector Instance { get; private set; }

        private readonly Dictionary<string, float> away = new Dictionary<string, float>();
        private int appliesAtStart;
        private bool loadSeen;

        // The check runs four times a second, not each frame (a G18 fight profile: 0.9 ms a frame, 3.1 ms at worst, from the flag
        // scans of Due for every room). The rooms that are due come from the flags again only when a flag changes.
        private const float TickSeconds = 0.25f;
        private readonly List<Room> due = new List<Room>();
        private bool dueDirty = true;
        private float lastTick = -1f;

        /// <summary>The firemen made in this scene (the tests).</summary>
        public readonly List<FiremanBrain> Made = new List<FiremanBrain>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != SceneName || Instance != null) return;
            var go = new GameObject("[FiremanDirector]");
            SceneManager.MoveGameObjectToScene(go, scene);
            Instance = go.AddComponent<FiremanDirector>();
            Instance.appliesAtStart = SaveSystem.Applies;
            // The firemen of the visits before the load stand in their rooms again (their bodies, if dead, come back at the apply).
            foreach (string room in Visited()) Instance.Spawn(room, raise: false);
        }

        private void OnEnable()
        {
            EnemyMorale.OnColleagueDied += OnDied;
            StoryFlags.OnChanged += OnFlag;
            dueDirty = true;
        }

        private void OnDisable()
        {
            EnemyMorale.OnColleagueDied -= OnDied;
            StoryFlags.OnChanged -= OnFlag;
            if (Instance == this) Instance = null;
        }

        // ── The record: kills and burns by room ───────────────────────

        public static int Kills(string room)
        {
            foreach (string f in StoryFlags.All)
                if (f.StartsWith(KillsPrefix + room + ":") && int.TryParse(f.Substring(KillsPrefix.Length + room.Length + 1), out int n)) return n;
            return 0;
        }

        public static bool Burned(string room) => StoryFlags.Has(BurnedPrefix + room);
        public static bool Came(string room) => StoryFlags.Has(CamePrefix + room);
        public static List<string> Visited() => StoryFlags.All.Where(f => f.StartsWith(CamePrefix)).Select(f => f.Substring(CamePrefix.Length)).ToList();

        public static int Visits
        {
            get
            {
                int n = 0;
                foreach (string f in StoryFlags.All) if (f.StartsWith(CamePrefix, System.StringComparison.Ordinal)) n++;
                return n;
            }
        }

        public static bool Due(string room) => Kills(room) >= KillsNeeded && Burned(room) && !Came(room) && Visits < MaxVisits;
        public float Away(string room) => away.TryGetValue(room, out float s) ? s : 0f;

        /// <summary>An enemy died (not a civilian, not a fireman): its room counts one more, and burns if it burned.</summary>
        private void OnDied(EnemyMorale corpse, Vector3 chest, bool gruesome)
        {
            if (corpse == null || corpse.GetComponent<FiremanBrain>() != null) return;
            if (corpse.RankOf == EnemyMorale.Rank.UnarmedCivilian || corpse.RankOf == EnemyMorale.Rank.ArmedCivilian) return;
            Room room = Room.At(corpse.transform.position + Vector3.up * 0.1f);
            if (room == null) return;
            Record(room.id, corpse.GetComponentInChildren<BurningStatus>() != null);
        }

        /// <summary>One enemy death in the room (public for the tests).</summary>
        public static void Record(string room, bool burned)
        {
            int n = Kills(room);
            if (n > 0) StoryFlags.Drop($"{KillsPrefix}{room}:{n}");
            StoryFlags.Raise($"{KillsPrefix}{room}:{n + 1}");
            if (burned) StoryFlags.Raise(BurnedPrefix + room);
            RunTelemetry.Event("fire_kill", $"{room}:{n + 1}:{(burned ? "burned" : "-")}");
        }

        // ── The timer ─────────────────────────────────────────────────

        private void OnFlag(string flag)
        {
            if (flag == null || flag.StartsWith("fire", System.StringComparison.Ordinal)) dueDirty = true;
        }

        private void Update()
        {
            if (lastTick < 0f) lastTick = Time.time;
            float step = Time.time - lastTick;
            if (step < TickSeconds) return;
            lastTick = Time.time;
            if (dueDirty)
            {
                dueDirty = false;
                due.Clear();
                if (Visits < MaxVisits) foreach (Room r in Room.All) if (r != null && Due(r.id)) due.Add(r);
            }
            // Rule 4: a load in this scene makes every room that is due come at once (the timer disregarded).
            if (!loadSeen && SaveSystem.Applies > appliesAtStart)
            {
                loadSeen = true;
                foreach (Room r in due) away[r.id] = DelaySeconds;
            }
            if (due.Count == 0) return;
            string here = RoomTracker.CurrentId;
            for (int i = 0; i < due.Count; i++)
            {
                Room r = due[i];
                if (r == null || r.id == here) continue;
                // Rule 3: it counts while she is away and freezes while she is in the room; it never resets.
                away[r.id] = Away(r.id) + step;
                if (Away(r.id) >= DelaySeconds && !RoomTracker.IsDrawn(r)) Spawn(r.id, raise: true);
                // A visit raises a flag, so the list is made again at the next check.
                if (dueDirty) return;
            }
        }

        // ── The visit ─────────────────────────────────────────────────

        public static readonly string[] Names = { "Fireman_A", "Fireman_B", "Fireman_C" };

        /// <summary>Three firemen in the room, one of each type. raise: a new visit (the flag); else the visit of before a load.</summary>
        public void Spawn(string roomId, bool raise)
        {
            Room room = Room.Of(roomId);
            if (room == null) return;
            if (raise)
            {
                if (Came(roomId) || Visits >= MaxVisits) return;
                StoryFlags.Raise(CamePrefix + roomId);
            }
            Transform parent = room.transform.Find("[Figures]") ?? room.transform;
            for (int i = 0; i < Names.Length; i++)
            {
                string name = Names[i];
                if (parent.Find(name) != null) continue;
                Vector3 at = room.Centre + new Vector3((i - 1) * 1.2f, 0f, i == 1 ? 0.8f : 0f);
                if (UnityEngine.AI.NavMesh.SamplePosition(at, out UnityEngine.AI.NavMeshHit hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) at = hit.position;
                var marker = new GameObject(name);
                marker.SetActive(false);
                marker.transform.SetParent(parent, true);
                marker.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                EnemySpawn spawn = marker.AddComponent<EnemySpawn>();
                spawn.kind = "fireman";
                spawn.variant = i;
                GameObject figure = spawn.Spawn();
                if (figure == null) { Debug.LogWarning("[FiremanDirector] no fireman prefab (Resources/Enemies/fireman)"); Destroy(marker); return; }
                FiremanBrain brain = figure.GetComponent<FiremanBrain>() ?? figure.AddComponent<FiremanBrain>();
                brain.Setup(i, roomId);
                Made.Add(brain);
            }
            RunTelemetry.Event("firemen_came", $"{roomId}:{(raise ? "new" : "restored")}:{Visits}");
        }
    }
}
