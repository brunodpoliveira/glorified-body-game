using System.Collections.Generic;
using GlorifiedBody.Rooms;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Audio
{
    /// <summary>
    /// The outside, heard from inside (rounds 791 and 792): the rain and the sirens are separate loops, and the game mixes them by
    /// the room she is in. Three layers, each one 2D looping source on the SFX channel: the rain on glass, the rain on a wall, the
    /// far sirens. When her room changes (RoomTracker.OnChanged), each layer goes to the level of the new room's row in
    /// OutsideMixTable.fadeSeconds, on real time (as RoomLoop: a fade does not stop with the world; the pause of the world sounds
    /// still mutes the sources). A room with no row gets 0 for each layer. In a scene with no rooms every layer is 0.
    /// The sirens wait for floor 1: the siren layer is 0 until she is, or was, in a room of OutsideMixTable.sirenFloors (the
    /// rooms she was in are in the save, RoomTracker.Visited: no story flag).
    /// A layer with no clip (Resources/Audio/Sfx/&lt;key&gt;/) has no source and makes no warning: its level still moves, so the
    /// tests and the HUD of a later tool can read it. The single sounds play at random gaps while their layer is above 0.
    /// One object for the game, under "[GameAudio]", made at the start: no scene holds it.
    /// </summary>
    public sealed class OutsideMix : MonoBehaviour
    {
        public const string RainGlass = "rain_glass_loop", RainWall = "rain_wall_loop", Sirens = "sirens_far_loop";
        public const string SirenBurst = "siren_burst", AmbulanceFar = "ambulance_far", ThunderFar = "thunder_far";
        public static readonly string[] Keys = { RainGlass, RainWall, Sirens };

        public static OutsideMix Instance { get; private set; }

        private sealed class Layer
        {
            public string key;
            public AudioSource source;
            public ChannelSource channel;
            public float level, target, speed;
        }

        private readonly Layer[] layers = { new Layer { key = RainGlass }, new Layer { key = RainWall }, new Layer { key = Sirens } };
        private OutsideMixTable table;
        private Room room;
        private bool sirensOpen;
        private float nextSingle = -1f, gateWait;
        private readonly Dictionary<string, AudioClip> given = new Dictionary<string, AudioClip>();

        /// <summary>The table in use (the asset, or the one a test gave).</summary>
        public OutsideMixTable Table => table;
        /// <summary>The sirens started: she is or was on a floor of the table's sirenFloors.</summary>
        public bool SirensOpen => sirensOpen;
        /// <summary>The single sounds played since the start (the tests).</summary>
        public int Singles { get; private set; }
        /// <summary>The last single sound played, or "".</summary>
        public string LastSingle { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Instance != null) return;
            GameObject host = AudioHost.Instance != null ? AudioHost.Instance.gameObject : null;
            var obj = new GameObject("OutsideMix");
            if (host != null) obj.transform.SetParent(host.transform, false);
            else DontDestroyOnLoad(obj);
            obj.AddComponent<OutsideMix>();
        }

        private void Awake()
        {
            Instance = this;
            Use(Resources.Load<OutsideMixTable>(OutsideMixTable.ResourcePath));
            RoomTracker.OnChanged += Changed;
            SceneManager.sceneLoaded += Loaded;
        }

        private void OnDestroy()
        {
            RoomTracker.OnChanged -= Changed;
            SceneManager.sceneLoaded -= Loaded;
            if (Instance == this) Instance = null;
        }

        /// <summary>Another table (the tests), or the asset again with null. The levels go to the room's row of the new table.</summary>
        public void Use(OutsideMixTable other)
        {
            table = other != null ? other : Resources.Load<OutsideMixTable>(OutsideMixTable.ResourcePath);
            Retarget();
        }

        /// <summary>The level of a layer now, 0 to 1, before the layer's own volume.</summary>
        public float Level(string key) => Find(key)?.level ?? 0f;
        /// <summary>The level a layer goes to.</summary>
        public float Target(string key) => Find(key)?.target ?? 0f;
        /// <summary>The source of a layer, or null when its event has no clip.</summary>
        public AudioSource Source(string key) => Find(key)?.source;

        /// <summary>The clip of a layer, in place of the event's file (the tests). A layer that plays takes it at its next start from silence.</summary>
        public void Give(string key, AudioClip clip)
        {
            given[key] = clip;
            Layer l = Find(key);
            if (l != null && l.source != null) { Destroy(l.source.gameObject); l.source = null; l.channel = null; }
        }

        /// <summary>The time to the next single sound (game seconds), or -1 when none waits.</summary>
        public float NextSingle => nextSingle;

        private Layer Find(string key)
        {
            foreach (Layer l in layers) if (l.key == key) return l;
            return null;
        }

        private void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            // A new scene: no room yet, and the gate reads the rooms she was in again (a load of a save fills them).
            room = null;
            sirensOpen = false;
            gateWait = 0.5f;
            foreach (Layer l in layers) Set(l, 0f, table != null ? Mathf.Max(0.05f, table.fadeSeconds) : 2f);
        }

        private void Changed(Room from, Room to) => Enter(to);

        /// <summary>She is in this room now (null: in no room). RoomTracker.OnChanged calls it; the tests call it with their own rooms.</summary>
        public void Enter(Room to)
        {
            room = to;
            Retarget();
        }

        private void Retarget()
        {
            OpenSirens();
            OutsideMixTable.Row row = table != null && room != null ? table.Find(room.id) : null;
            float fade = table != null ? Mathf.Max(0.05f, table.fadeSeconds) : 2f;
            Set(layers[0], row != null ? row.rainGlass : 0f, fade);
            Set(layers[1], row != null ? row.rainWall : 0f, fade);
            Set(layers[2], row != null && sirensOpen ? row.sirens : 0f, fade);
        }

        private static void Set(Layer l, float target, float fade)
        {
            l.target = Mathf.Clamp01(target);
            l.speed = Mathf.Abs(l.target - l.level) / fade; // every change takes the same time, large or small
        }

        /// <summary>The gate of the sirens: her room now, or a room she was in, is on one of the floors of the table.</summary>
        private void OpenSirens()
        {
            if (sirensOpen || table == null || table.sirenFloors == null || table.sirenFloors.Count == 0) return;
            if (room != null && table.sirenFloors.Contains(room.floor)) { sirensOpen = true; return; }
            foreach (Room r in Room.All)
                if (r != null && table.sirenFloors.Contains(r.floor) && RoomTracker.WasIn(r.id)) { sirensOpen = true; return; }
        }

        /// <summary>The tests drive the steps themselves (Tick): Update does nothing.</summary>
        public bool manual;

        private void Update()
        {
            if (!manual) Tick(Time.unscaledDeltaTime, Time.deltaTime);
        }

        /// <summary>One step of the fades (real seconds) and of the single sounds (game seconds). Update calls it; the tests call it with their own times.</summary>
        public void Tick(float realSeconds, float gameSeconds)
        {
            // The gate reads the rooms she was in: a load puts them back after the scene starts, so look again now and then.
            if (!sirensOpen && (gateWait -= Mathf.Max(0f, realSeconds)) <= 0f)
            {
                gateWait = 0.5f;
                OpenSirens();
                if (sirensOpen) Retarget();
            }
            foreach (Layer l in layers)
            {
                if (!Mathf.Approximately(l.level, l.target)) l.level = Mathf.MoveTowards(l.level, l.target, l.speed * Mathf.Max(0f, realSeconds));
                Apply(l);
            }
            Single(gameSeconds);
        }

        private void Apply(Layer l)
        {
            if (l.source == null)
            {
                given.TryGetValue(l.key, out AudioClip clip);
                if (clip == null) clip = Sfx.First(l.key);
                if (l.level <= 0f || clip == null) return; // no clip: no source and no warning
                var holder = new GameObject(l.key);
                holder.transform.SetParent(transform, false);
                l.source = holder.AddComponent<AudioSource>();
                GameAudio.Bind(l.source, SoundChannel.Sfx, 0f, false);
                l.source.clip = clip;
                l.source.loop = true;
                l.source.Play();
                l.channel = l.source.GetComponent<ChannelSource>();
            }
            float volume = l.level * Volume(l.key);
            if (l.channel != null) l.channel.Set(l.source, SoundChannel.Sfx, volume);
            else l.source.volume = volume;
        }

        private float Volume(string key)
        {
            if (table == null) return 1f;
            return key == RainGlass ? table.rainGlassVolume : key == RainWall ? table.rainWallVolume : table.sirensVolume;
        }

        /// <summary>The single sounds: one at a random gap, of those whose layer she hears now, at that layer's level.</summary>
        private void Single(float gameSeconds)
        {
            if (table == null || gameSeconds <= 0f) return;
            // A layer that fades out in a room with no row plays no single sound: the room she is in must have the layer.
            float Heard(Layer l) => l.target > 0f ? l.level : 0f;
            float rain = Mathf.Max(Heard(layers[0]), Heard(layers[1])), sirens = Heard(layers[2]);
            if (rain <= 0.01f && sirens <= 0.01f) { nextSingle = -1f; return; }
            if (nextSingle < 0f) nextSingle = Random.Range(table.singleGap.x, Mathf.Max(table.singleGap.x, table.singleGap.y));
            nextSingle -= gameSeconds;
            if (nextSingle > 0f) return;
            nextSingle = -1f;
            var can = new List<(string key, float level)>();
            if (sirens > 0.01f) { can.Add((SirenBurst, sirens * Volume(Sirens))); can.Add((AmbulanceFar, sirens * Volume(Sirens))); }
            if (rain > 0.01f) can.Add((ThunderFar, rain * Mathf.Max(Volume(RainGlass), Volume(RainWall))));
            (string key, float level) pick = can[Random.Range(0, can.Count)];
            LastSingle = pick.key;
            Singles++;
            if (Sfx.Has(pick.key)) Sfx.Play(pick.key, transform.position, SoundChannel.Sfx, pick.level, false, 0f);
        }
    }
}
