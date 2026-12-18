using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Combat;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Audio
{
    public enum MusicState { Silent, Menu, Ambient, Tension, Combat, Score }

    /// <summary>
    /// The music (Bruno, 2026-10-26: "music for combat, tension, ambient for sectors/environments, and placeholders in
    /// case there's a gap"). One director for the whole game, so the music runs on through a door.
    /// - The state: Combat while an enemy aims at her, or for CombatHoldSeconds after a hit from her or on her.
    ///   Tension while an armed enemy in her room or a room next door hunts her (alerted, alive, not in retreat). Else Ambient. Menu on
    ///   the main menu, Silent on the death screen (the sting plays) and for a cutscene (Hold).
    /// - A death ends every music (round 556, Bruno: "on game over screen music continues playting and through the loading
    ///   screen as well"): the game-over screen drops a hold, a score and a set piece, and the music fades out over
    ///   DeathFadeSeconds. The loading screen after it stays silent (no music, no room tone) until the level is in play.
    /// - The track: Resources/Audio/Music/&lt;room key&gt;/&lt;state&gt;, the room key from a RoomMusic in the scene (a
    ///   sector name) or the scene name. Else the demo's piece, Resources/Audio/Music/_demo/&lt;state&gt; (the T44 kit,
    ///   tools/music_kit_import.sh). A gap takes Resources/Audio/Music/_placeholder/&lt;state&gt; and logs once.
    /// - A change of track crossfades over FadeSeconds. The pause and the inventory duck the music.
    /// - Every track starts on the DSP clock (PlayScheduled), so the director knows where its bar lines are.
    /// - The combat arc (Bruno, 2026-11-15, the T44 kit, "yes, hunted a works"): after ArcAfterBars of combat (or StartArc),
    ///   the break (the song's own drop-out) starts on the next bar line of the theme, the payoff right after it, then the theme again from its bar 1. No
    ///   fade between the sections (the files have 5 ms at their ends). A fight that ends in the arc crossfades out of it.
    /// - The room tone (a hum, vents) loops under it on the SFX channel: &lt;room key&gt;/room_tone, else the placeholder.
    /// - The guitar track (rounds 662, 666 and round 681, T78 take F): the challenge maps play Resources/Audio/Music/_guitar/&lt;state&gt;
    ///   in place of the room's key (MusicKey, TrackKey). Act 1 from the last kill of the Dining Hall fight until U1 plays
    ///   _violin/&lt;state&gt; (round 759, the T88 Lyria take, 105 BPM) the same way. Each has its own tempo: each source keeps the
    ///   bar length of its track, so a set piece starts on its bar lines.
    /// </summary>
    public sealed partial class MusicDirector : MonoBehaviour
    {
        public const string Folder = "Audio/Music/";
        public const string Placeholder = "_placeholder";
        /// <summary>The main menu's track: Resources/Audio/Music/_menu/menu.</summary>
        public const string MenuKey = "_menu";
        public const float CombatHoldSeconds = 8f;
        public const float FadeSeconds = 2f;
        /// <summary>The fade out when she dies: the game-over screen is silent but the sting (round 556). PROPOSED.</summary>
        public const float DeathFadeSeconds = 0.5f;
        public const float DuckLevel = 0.4f;
        public const float VoiceDuckLevel = 0.6f;
        public const float RoomToneLevel = 0.22f;
        private const float HuntCheckSeconds = 0.5f;

        /// <summary>The demo's piece for every room with no track of its own (the T44 kit: the theme and its two states).</summary>
        public const string DemoKey = "_demo";
        /// <summary>One composition, 4/4 (round 126). T44 "hunted a": 83.00 BPM. One bar = 2.8916 s = 138,795.18 samples at 48 kHz.</summary>
        public const double Bpm = 83.0;
        public const int BeatsPerBar = 4;
        public const double BarSeconds = 60.0 * BeatsPerBar / Bpm;
        /// <summary>The arc starts after this much combat: one full theme, as in the v4 file Bruno picked. PROPOSED.</summary>
        public const int ArcAfterBars = 12;
        public const int BreakBars = 4;
        public const int PayoffBars = 24;
        public const string BreakName = "combat_break";
        public const string PayoffName = "combat_payoff";

        /// <summary>The Spanish guitar track of the challenge maps (CANON, rounds 662, 666 and round 681: T78 take F;
        /// tools/music_guitar_import.sh). The T44 states.</summary>
        public const string GuitarKey = "_guitar";
        /// <summary>T78 take F: 120.00 BPM, one bar = 2.000 s = 96,000 samples at 48 kHz. The loop is 56 bars.</summary>
        public const double GuitarBpm = 120.0;
        /// <summary>The violin track of act 1 after the Dining Hall fight (CANON, round 759, Bruno: "it is a better fit to the post
        /// setpiece battle soundtrack, so replace the current one with this one": T88 Lyria take t88d_lyria_order_3, in place of
        /// the T44 violin take of round 681; tools/music_violin_import.sh). The T44 states.</summary>
        public const string ViolinKey = "_violin";
        /// <summary>The T88 take: 105.00 BPM, one bar = 2.2857 s. The loop is bars 1 to 60 (60 bars, 6,582,857 samples).</summary>
        public const double ViolinBpm = 105.0;
        /// <summary>The act 1 keys that take the violin after the Dining Hall fight (the ground floor and the ward; not the coda).</summary>
        public static readonly string[] AfterHallKeys = { "public", "ward" };
        /// <summary>RoomScore raises it at the last kill of the Dining Hall fight (G18): the violin starts (round 662).</summary>
        public const string HallWonFlag = "g18_fight_won";
        /// <summary>The violin ends at U1 (round 668, Bruno: "Until U1 / the brain"): her room U1, or the Crown beat's flag.</summary>
        public const string AfterHallEndRoom = "U1";
        public const string AfterHallEndFlag = "demo_u1_crown";

        /// <summary>The key of the music for a room key and her room: the guitar in a challenge run, the violin in act 1 after
        /// the Dining Hall fight until U1; else the room key. A key of its own kind (the menu, a set piece, "_" keys) stays.</summary>
        public static string TrackKey(string roomKey, string roomId)
        {
            if (string.IsNullOrEmpty(roomKey) || roomKey[0] == '_' || roomKey == "coda") return roomKey;
            if (GlorifiedBody.Story.ChallengeMode.Active) return GuitarKey;
            if (Array.IndexOf(AfterHallKeys, roomKey) < 0) return roomKey;
            if (!GlorifiedBody.Saving.StoryFlags.Has(HallWonFlag) || GlorifiedBody.Saving.StoryFlags.Has(AfterHallEndFlag) || roomId == AfterHallEndRoom) return roomKey;
            return ViolinKey;
        }

        /// <summary>The track key that a room key can switch to in this level (the guitar in a challenge run, the violin for an
        /// act 1 key), else null: the loading screen and Preload load it.</summary>
        public static string ExtraKey(string roomKey) =>
            GlorifiedBody.Story.ChallengeMode.Active ? GuitarKey : Array.IndexOf(AfterHallKeys, roomKey) >= 0 ? ViolinKey : null;

        /// <summary>The bar length of a key's track: the guitar at 120 BPM, the violin at 105 BPM, the rest on the demo's 83 BPM.</summary>
        public static double BarSecondsOf(string key) =>
            key == GuitarKey ? 240.0 / GuitarBpm : key == ViolinKey ? 240.0 / ViolinBpm : BarSeconds;

        /// <summary>The key of the music now: the room key through TrackKey.</summary>
        public string MusicKey => TrackKey(RoomKey, GlorifiedBody.Rooms.RoomTracker.CurrentId);
        /// <summary>The key the current state track came from (the room's, the demo's, the placeholder's).</summary>
        public string TrackFrom { get; private set; } = "";
        /// <summary>A scheduled start is at least this far ahead of the DSP clock (a few audio buffers).</summary>
        public const double ScheduleLead = 0.1;
        /// <summary>A start on a known bar line may be this close to the DSP clock (one or two audio buffers).</summary>
        public const double MinLead = 0.03;
        /// <summary>Two loops of one piece may differ by a rounding sample (the T43 theme was 1,645,715, the T41 states 1,645,714).</summary>
        public const int SamePieceSlack = 2;
        private const int PoolSize = 7;

        public static MusicDirector Instance { get; private set; }

        private readonly AudioSource[] pool = new AudioSource[PoolSize];
        /// <summary>For each pool source: its scheduled start, the DSP time of its sample 0, its scheduled end.</summary>
        private readonly double[] srcStart = new double[PoolSize];
        private readonly double[] srcAnchor = new double[PoolSize];
        private readonly double[] srcEnd = new double[PoolSize];
        /// <summary>For each pool source: the bar length of its track (s).</summary>
        private readonly double[] srcBar = new double[PoolSize];
        /// <summary>After a set piece: the next track starts on this bar line (the end of its last section), at full level.</summary>
        private double resumeAt = -1;
        private AudioSource current;
        private AudioSource previous;
        /// <summary>The DSP time of the current clip's sample 0 (its bar 1). Every bar line is anchor + n bars.</summary>
        private double anchor;
        private double combatSince;
        private bool arcNow;
        private AudioSource arcTheme, arcBreak, arcPayoff, arcReturn;
        private AudioSource roomTone;
        private float fade = 1f;
        private float lastThreat = -100f;
        private float nextHuntCheck;
        private bool hunting;
        private MusicState? hold;
        /// <summary>From the game-over screen until the next level is in play (the loading screen after a death is silent).</summary>
        private bool afterDeath;
        public bool AfterDeath => afterDeath;
        private float voiceDuckUntil;
        private AudioClip score;
        private readonly HashSet<string> warned = new HashSet<string>();

        public MusicState State { get; private set; } = MusicState.Silent;
        public AudioClip CurrentClip => current != null ? current.clip : null;
        public bool CurrentIsPlaceholder { get; private set; }
        public string RoomKey { get; private set; } = "";
        public float CurrentVolume => current != null ? current.volume : 0f;
        public bool Crossfading => fade < 1f;
        public int Changes { get; private set; }
        public AudioClip RoomToneClip => roomTone != null ? roomTone.clip : null;
        /// <summary>The music's level now, 0..1, before the slider: the pause, a voice line, a tape (tests).</summary>
        public float DuckFactor { get; private set; } = 1f;
        /// <summary>A fight with its own track (a boss): a tape waits as in Combat.</summary>
        public bool InFight => State == MusicState.Combat || (State == MusicState.Score && fightScore);
        private bool fightScore;

        private void Awake()
        {
            Instance = this;
            for (int i = 0; i < PoolSize; i++)
            {
                pool[i] = MakeSource("Music" + (char)('A' + i));
                srcStart[i] = -1;
                srcEnd[i] = double.MaxValue;
                srcBar[i] = BarSeconds;
            }
            current = pool[0];
            roomTone = gameObject.AddComponent<AudioSource>();
            GameAudio.Configure(roomTone, SoundChannel.Sfx, RoomToneLevel, false);
            roomTone.loop = true;
            HitEventBus.OnHit += OnHit;
            GlorifiedBody.Rooms.RoomTracker.OnChanged += OnRoomChanged;
        }

        private void OnDestroy()
        {
            HitEventBus.OnHit -= OnHit;
            GlorifiedBody.Rooms.RoomTracker.OnChanged -= OnRoomChanged;
            if (Instance == this) Instance = null;
        }

        private AudioSource MakeSource(string name)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(transform, false);
            var source = obj.AddComponent<AudioSource>();
            GameAudio.Configure(source, SoundChannel.Music, 0f, false);
            source.loop = true;
            return source;
        }

        /// <summary>Another system says: a threat now (the director also hears every hit of hers or on her).</summary>
        public static void Threat()
        {
            if (Instance != null) Instance.lastThreat = Time.time;
        }

        /// <summary>A cutscene or a scripted beat holds a state (Silent for a cutscene); null lets the room decide.</summary>
        public static void Hold(MusicState? state)
        {
            if (Instance == null) return;
            Instance.hold = state;
            if (state != MusicState.Score) { Instance.score = null; Instance.fightScore = false; Instance.spRequested = false; }
        }

        /// <summary>A cutscene's own track (Score) until Hold(null); a null clip holds the silence. fight: a boss's track,
        /// which counts as a fight (a tape waits).</summary>
        public static void Score(AudioClip clip, bool fight = false)
        {
            if (Instance == null) return;
            Instance.spRequested = false;
            if (Instance.setPiece != null) Instance.spAbort = true;
            Instance.score = clip;
            Instance.fightScore = clip != null && fight;
            Instance.hold = clip != null ? MusicState.Score : MusicState.Silent;
        }

        private void OnHit(HitInfo hit)
        {
            if (hit == null) return;
            bool hers = hit.Attacker != null && hit.Attacker.CompareTag("Player");
            bool onHer = hit.Victim != null && hit.Victim.CompareTag("Player");
            if (hers || onHer) lastThreat = Time.time;
        }

        /// <summary>A room change in the world scene: a new key starts its music; the same key changes nothing (a chase goes on).</summary>
        private void OnRoomChanged(GlorifiedBody.Rooms.Room from, GlorifiedBody.Rooms.Room to)
        {
            RoomMusic music = to != null ? to.GetComponentInChildren<RoomMusic>() : null;
            string key = music != null && !string.IsNullOrEmpty(music.Key) ? music.Key : RoomKey;
            if (key == RoomKey && from != null) return;
            EnterRoom(SceneManager.GetActiveScene());
        }

        private static readonly List<AudioClip> preloaded = new List<AudioClip>();

        /// <summary>
        /// Loads the music of the level now (round 476: a track loads its data at Resources.Load, and the first combat track read its file for
        /// 159 ms in the frame the fight started): every clip of the keys of the scene's RoomMusic, of the demo set and of the placeholders.
        /// The loading screen calls it ("THE MUSIC"), RoomTracker calls it at a level start with no loading screen. Returns the clip count.
        /// </summary>
        public static int Preload()
        {
            var keys = new HashSet<string> { DemoKey, Placeholder };
            foreach (RoomMusic m in FindObjectsByType<RoomMusic>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!string.IsNullOrEmpty(m.Key))
                {
                    keys.Add(m.Key);
                    string extra = ExtraKey(m.Key);
                    if (extra != null) keys.Add(extra);
                }
            preloaded.Clear();
            foreach (string key in keys)
                foreach (AudioClip c in Resources.LoadAll<AudioClip>(Folder + key))
                {
                    if (c == null) continue;
                    if (c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
                    preloaded.Add(c);
                }
            return preloaded.Count;
        }

        private GameObject player;

        /// <summary>Her object, found again only when it is gone (round 474: a tag search every frame).</summary>
        private bool HasPlayer()
        {
            if (player == null) player = GameObject.FindGameObjectWithTag("Player");
            return player != null;
        }

        /// <summary>A new room: its key, its room tone. The music goes on if the new room has the same track.</summary>
        public void EnterRoom(Scene scene)
        {
            // In the world scene (2026-11-02) every room has its RoomMusic: the one of her room counts.
            GlorifiedBody.Rooms.Room here = GlorifiedBody.Rooms.RoomTracker.Current;
            RoomMusic room = here != null ? here.GetComponentInChildren<RoomMusic>() : FindFirstObjectByType<RoomMusic>();
            RoomKey = room != null && !string.IsNullOrEmpty(room.Key) ? room.Key : scene.name;
            hunting = false;
            lastThreat = -100f;
            nextHuntCheck = 0f;
            bool gameplay = GameObject.FindGameObjectWithTag("Player") != null;
            AudioClip tone = gameplay ? Resolve(RoomKey, Sfx.RoomTone, out _) ?? Sfx.Pick(Sfx.RoomTone) : null;
            if (roomTone.clip != tone)
            {
                roomTone.Stop();
                roomTone.clip = tone;
                if (tone != null) roomTone.Play();
            }
            RunTelemetry.Event("music_room", RoomKey);
        }

        // Round 483: the lower-case name of each state, made once (ToString and ToLowerInvariant made two strings each frame).
        private static readonly string[] StateKeys = System.Array.ConvertAll((MusicState[])System.Enum.GetValues(typeof(MusicState)), s => s.ToString().ToLowerInvariant());

        private void Update()
        {
            StepDeath();
            MusicState target = Decide();
            double dsp = AudioSettings.dspTime;
            SetState(target, dsp);
            bool setPieceOwns = StepSetPiece(dsp);
            if (!setPieceOwns && hold == null && State == MusicState.Score)
            {
                // The set piece ended this frame: the room decides again.
                target = Decide();
                SetState(target, dsp);
            }
            if (setPieceOwns) { }
            else if (ArcActive)
            {
                if (target == MusicState.Combat) StepArc(dsp);
                else CancelArc(dsp);
            }
            if (!setPieceOwns && !ArcActive)
            {
                bool placeholder = false;
                string from = "";
                AudioClip clip = target == MusicState.Silent ? null : target == MusicState.Score ? score : Resolve(target == MusicState.Menu ? MenuKey : MusicKey, StateKeys[(int)target], out placeholder, out from);
                if (clip != CurrentClip || (clip == null && current.isPlaying))
                {
                    StartTrack(clip, dsp, BarSecondsOf(from));
                    TrackFrom = from;
                    CurrentIsPlaceholder = clip != null && placeholder;
                }
                else if (target == MusicState.Combat) TryArc(dsp);
            }
            fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / (afterDeath ? DeathFadeSeconds : FadeSeconds));
            DuckFactor = Duck();
            float level = GameAudio.Volume(SoundChannel.Music) * DuckFactor;
            if (setPieceOwns) SetPieceVolumes(level);
            else if (ArcActive)
            {
                // The sections join with no fade: each one is at full level, a scheduled one is silent until its bar line.
                arcTheme.volume = arcBreak.volume = arcPayoff.volume = arcReturn.volume = level;
            }
            else
            {
                current.volume = level * fade * (CurrentIsPlaceholder ? 0.7f : 1f);
                if (previous != null)
                {
                    previous.volume = level * (1f - fade) * 0.7f;
                    if (fade >= 1f) { Release(previous); previous = null; }
                }
            }
            roomTone.volume = afterDeath ? 0f : RoomToneLevel * GameAudio.Volume(SoundChannel.Sfx);
        }

        /// <summary>
        /// Round 556: a hold (a set piece, a boss track, a scripted beat) won over the game-over state in Decide, so the Dining
        /// Hall set piece played on over the death screen, and on through the loading screen until the old scene went. On the
        /// game-over screen each frame drops the hold, the score and a set piece; the music then fades out as Silent.
        /// </summary>
        private void StepDeath()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            GameManager.GameState now = gm.CurrentState;
            if (now == GameManager.GameState.GameOver)
            {
                if (!afterDeath) RunTelemetry.Event("music_death", $"{State}{(SetPieceActive ? " (set piece)" : "")}{(hold.HasValue ? " hold " + hold.Value : "")}");
                afterDeath = true;
                hold = null;
                score = null;
                fightScore = false;
                arcNow = false;
                spRequested = false;
                spRequestKit = null;
            }
            else if (now != GameManager.GameState.Loading) afterDeath = false;
        }

        private void SetState(MusicState target, double dsp)
        {
            if (target == State) return;
            RunTelemetry.Event("music", $"{State}->{target}");
            if (target == MusicState.Combat) combatSince = dsp;
            State = target;
        }

        private float Duck()
        {
            float voice = Time.unscaledTime < voiceDuckUntil ? VoiceDuckLevel : 1f;
            // A tape plays: the music drops to almost nothing (Bruno, 2026-10-31).
            if (TapePlayer.Instance != null && TapePlayer.Instance.IsPlaying) voice = Mathf.Min(voice, TapePlayer.MusicLevel);
            if (GlorifiedBody.Interaction.InWorldScreen.AnyDucking) voice = Mathf.Min(voice, TapePlayer.MusicLevel); // a screen speaks near her
            GameManager gm = GameManager.Instance;
            if (gm == null) return voice;
            bool stopped = gm.CurrentState == GameManager.GameState.Paused || gm.CurrentState == GameManager.GameState.Inventory
                           || gm.CurrentState == GameManager.GameState.Reading;
            return Mathf.Min(voice, stopped ? DuckLevel : 1f);
        }

        /// <summary>A spoken line lowers the music for its length.</summary>
        public static void DuckForVoice(float seconds)
        {
            if (Instance != null) Instance.voiceDuckUntil = Mathf.Max(Instance.voiceDuckUntil, Time.unscaledTime + seconds);
        }

        public bool VoiceDucking => Time.unscaledTime < voiceDuckUntil;

        private MusicState Decide()
        {
            if (hold.HasValue) return hold.Value;
            GameManager gm = GameManager.Instance;
            if (gm == null) return State;
            switch (gm.CurrentState)
            {
                case GameManager.GameState.MainMenu: return MusicState.Menu;
                case GameManager.GameState.Loading: return afterDeath ? MusicState.Silent : State;
                case GameManager.GameState.GameOver: return MusicState.Silent;
                case GameManager.GameState.Cutscene: return MusicState.Silent;
            }
            if (!HasPlayer()) return MusicState.Silent;
            if (ShooterScheduler.ActiveCount > 0 || Time.time - lastThreat < CombatHoldSeconds) return MusicState.Combat;
            if (Time.unscaledTime >= nextHuntCheck)
            {
                nextHuntCheck = Time.unscaledTime + HuntCheckSeconds;
                hunting = false;
                GlorifiedBody.Rooms.Room here = GlorifiedBody.Rooms.RoomTracker.Current;
                foreach (SoldierBrain brain in SoldierBrain.All) // round 474: the list the soldiers keep, not a scene search
                {
                    if (brain == null || !brain.isActiveAndEnabled || !brain.Alerted) continue;
                    if (!InSearchScope(brain.transform.position, here)) continue;
                    SoldierBrain.Phase p = brain.Current;
                    if (p == SoldierBrain.Phase.Dead || p == SoldierBrain.Phase.Retreat || p == SoldierBrain.Phase.Cower) continue;
                    hunting = true;
                    break;
                }
            }
            return hunting ? MusicState.Tension : MusicState.Ambient;
        }

        /// <summary>
        /// The scope of the search (Bruno, 2026-11-13: "how about it being on the room and the attached room? like if lucy is
        /// a room right next to where they're searching the song changes and the player has time to strategize"): a hunter
        /// counts in her room and in every room that shares a doorway with it (Room.neighbours, from the exits: a locked or
        /// jammed door still joins two rooms). A hunter two doors away does not. A hunter in no room (a doorway line)
        /// counts. A scene with no rooms (the test rooms): every hunter counts. Combat does not change: an aim or a hit.
        /// </summary>
        public static bool InSearchScope(Vector3 hunter, GlorifiedBody.Rooms.Room here)
        {
            if (here == null) return true;
            GlorifiedBody.Rooms.Room at = GlorifiedBody.Rooms.Room.At(hunter + Vector3.up * 0.1f);
            return at == null || at == here || here.IsNeighbour(at.id);
        }

        /// <summary>The clip of the room for the name, else the placeholder (logged once).</summary>
        private AudioClip Resolve(string roomKey, string name, out bool placeholder) => Resolve(roomKey, name, out placeholder, out _);

        /// <summary>The clip of the room for the name, else the demo's, else the placeholder (logged once); from: the key it came from.</summary>
        private AudioClip Resolve(string roomKey, string name, out bool placeholder, out string from)
        {
            placeholder = false;
            from = roomKey;
            AudioClip clip = string.IsNullOrEmpty(roomKey) ? null : Resources.Load<AudioClip>(Folder + roomKey + "/" + name);
            if (clip != null) return clip;
            if (name == Sfx.RoomTone) return null;
            from = DemoKey;
            clip = Resources.Load<AudioClip>(Folder + DemoKey + "/" + name);
            if (clip != null) return clip;
            from = Placeholder;
            placeholder = true;
            if (warned.Add(roomKey + "/" + name))
                RunTelemetry.Event("music_placeholder", $"{roomKey}/{name}");
            return Resources.Load<AudioClip>(Folder + Placeholder + "/" + name);
        }

        /// <summary>
        /// One piece with three states (rounds 119 and 126, CANON: exploration, search and combat are cut from the same
        /// audio, so they lock by construction and the game can switch on any beat). Ambient is exploration, Tension is
        /// search (a squad hunts her, no fight yet), Combat is combat. When the old and the new clip are two states of one
        /// piece (the same length in samples), the new one starts at the old one's sample: the crossfade keeps the beat.
        /// </summary>
        public static bool SamePiece(AudioClip from, AudioClip to) =>
            from != null && to != null && from != to && Math.Abs(from.samples - to.samples) <= SamePieceSlack && from.frequency == to.frequency;

        /// <summary>The sample the music plays now (a test of the lock reads it).</summary>
        public int CurrentSample => current != null && current.clip != null ? current.timeSamples : 0;
        public int Locks { get; private set; }

        private void StartTrack(AudioClip clip, double dsp, double bar = 0)
        {
            if (previous != null) Release(previous);
            // After a set piece: on the bar line where its last section ends, at full level, from bar 1 (no lock, no fade).
            bool onBar = resumeAt > 0;
            double resume = resumeAt;
            resumeAt = -1;
            AudioSource next = Free();
            next.Stop();
            next.clip = clip;
            next.volume = 0f;
            bool locked = !onBar && SamePiece(current.clip, clip) && current.isPlaying && State != MusicState.Score && State != MusicState.Menu;
            if (clip != null)
            {
                // The bar line of a hand-back while it is still ahead of the audio clock; else the usual lead.
                double at = onBar && resume > dsp + MinLead ? resume : dsp + ScheduleLead;
                int start = 0;
                if (locked)
                {
                    // The new state starts at the old one's sample at the same DSP time: the beat goes on.
                    start = SampleAt(anchor, at, current.clip.samples, current.clip.frequency) % clip.samples;
                    Locks++;
                }
                Schedule(next, clip, true, start, at, bar);
                anchor = at - (double)start / clip.frequency;
            }
            if (onBar)
            {
                // The last section plays to its end at its own level; the new track takes over on that bar line.
                if (clip != null) Cut(current, CurrentStartAtOf(next));
                previous = null;
                current = next;
                fade = 1f;
                Changes++;
                return;
            }
            previous = current;
            current = next;
            fade = 0f;
            Changes++;
        }

        // ── The combat arc (T44: theme, break, payoff, theme) ──────────────────────────────

        /// <summary>A combat event asks for the arc now: the break starts on the next bar line (a scripted beat, a test).</summary>
        public static void StartArc()
        {
            if (Instance != null) Instance.arcNow = true;
        }

        public bool ArcActive => arcReturn != null;
        /// <summary>The DSP times of the last arc: the break, the payoff, the theme again. -1 before the first.</summary>
        public double ArcBreakAt { get; private set; } = -1;
        public double ArcPayoffAt { get; private set; } = -1;
        public double ArcReturnAt { get; private set; } = -1;
        /// <summary>The DSP time of the theme's bar 1 when the last arc was scheduled (its bar lines are this + n bars).</summary>
        public double ArcThemeAnchor { get; private set; } = -1;
        /// <summary>The theme's length in samples and rate when the last arc was scheduled.</summary>
        public int ArcThemeSamples { get; private set; }
        public int ArcThemeFrequency { get; private set; }
        /// <summary>The DSP time of the current clip's sample 0 (tests).</summary>
        public double Anchor => anchor;
        /// <summary>The DSP time at which the combat state (or the theme after an arc) began: the arc waits ArcAfterBars from it.</summary>
        public double CombatSince => combatSince;
        public int Arcs { get; private set; }

        private void TryArc(double dsp)
        {
            if (fade < 1f || previous != null) return;
            if (!arcNow && dsp - combatSince < ArcAfterBars * BarSeconds) return;
            AudioClip theme = current.clip;
            if (theme == null || !current.isPlaying) return;
            AudioClip brk = ResolveKit(BreakName);
            AudioClip pay = ResolveKit(PayoffName);
            if (brk == null || pay == null) { arcNow = false; return; }
            arcNow = false;
            double at = NextBarLine(anchor, dsp + ScheduleLead, theme.samples, theme.frequency);
            ArcThemeAnchor = anchor;
            ArcThemeSamples = theme.samples;
            ArcThemeFrequency = theme.frequency;
            ArcBreakAt = at;
            ArcPayoffAt = at + BreakBars * BarSeconds;
            ArcReturnAt = ArcPayoffAt + PayoffBars * BarSeconds;
            arcTheme = current;
            arcTheme.SetScheduledEndTime(at);
            arcBreak = Free();
            Schedule(arcBreak, brk, false, 0, ArcBreakAt);
            arcPayoff = Free();
            Schedule(arcPayoff, pay, false, 0, ArcPayoffAt);
            arcReturn = Free();
            Schedule(arcReturn, theme, true, 0, ArcReturnAt);
            Arcs++;
            RunTelemetry.Event("music_arc", $"{RoomKey} break at bar {Math.Round((at - anchor) / BarSeconds)}");
        }

        /// <summary>In the arc: the source that sounds now is the current one. After the payoff the theme is the track again.</summary>
        private void StepArc(double dsp)
        {
            if (dsp >= ArcReturnAt)
            {
                Release(arcTheme);
                Release(arcBreak);
                Release(arcPayoff);
                current = arcReturn;
                anchor = ArcReturnAt;
                combatSince = ArcReturnAt;
                ClearArc();
                return;
            }
            current = Sounding(dsp);
        }

        /// <summary>The fight ends in the arc: the sections not started yet stop, the one that sounds fades out as usual.</summary>
        private void CancelArc(double dsp)
        {
            AudioSource sounding = Sounding(dsp);
            foreach (AudioSource s in new[] { arcTheme, arcBreak, arcPayoff, arcReturn })
                if (s != sounding) Release(s);
            if (sounding == arcTheme) arcTheme.SetScheduledEndTime(dsp + 3600.0); // the theme goes on: no stop at the bar line
            current = sounding;
            RunTelemetry.Event("music_arc_cancel", sounding.clip != null ? sounding.clip.name : "");
            ClearArc();
        }

        private AudioSource Sounding(double dsp) => dsp >= ArcPayoffAt ? arcPayoff : dsp >= ArcBreakAt ? arcBreak : arcTheme;

        private void ClearArc()
        {
            arcTheme = arcBreak = arcPayoff = arcReturn = null;
        }

        /// <summary>A section of the kit of the key the theme came from (TrackFrom): a room's own, or the demo's. No placeholder:
        /// with no kit, no arc. The guitar and the violin have no break and no payoff (each loop holds its own breakdown and solo), so no arc:
        /// a demo section at 83 BPM must never cut into a track of another tempo.</summary>
        private static AudioClip ResolveKit(string name)
        {
            string key = Instance != null ? Instance.TrackFrom : "";
            if (string.IsNullOrEmpty(key) || key == Placeholder) return null;
            return Resources.Load<AudioClip>(Folder + key + "/" + name);
        }

        /// <summary>A source no one holds: first one that is silent, else one that plays out to its cut (not reached).</summary>
        private AudioSource Free()
        {
            for (int pass = 0; pass < 2; pass++)
                foreach (AudioSource s in pool)
                {
                    if (s == current || s == previous || s == arcTheme || s == arcBreak || s == arcPayoff || s == arcReturn || HeldBySetPiece(s)) continue;
                    if (pass == 0 && s.isPlaying) continue;
                    return s;
                }
            return pool[0] == current ? pool[1] : pool[0];
        }

        private int IndexOf(AudioSource source) => Array.IndexOf(pool, source);

        /// <summary>A source the director is done with: stopped, and no clip (a stale clip looked like the track).</summary>
        private void Release(AudioSource source)
        {
            if (source == null) return;
            source.Stop();
            source.clip = null;
            int i = IndexOf(source);
            if (i >= 0) { srcStart[i] = -1; srcEnd[i] = double.MaxValue; srcBar[i] = BarSeconds; }
        }

        /// <summary>bar: the bar length of the clip's track (0: the demo's, BarSeconds).</summary>
        private void Schedule(AudioSource source, AudioClip clip, bool loop, int startSample, double at, double bar = 0)
        {
            source.Stop();
            source.clip = clip;
            source.loop = loop;
            source.timeSamples = startSample;
            source.PlayScheduled(at);
            int i = IndexOf(source);
            if (i >= 0)
            {
                srcStart[i] = at;
                srcAnchor[i] = at - (double)startSample / clip.frequency;
                srcEnd[i] = double.MaxValue;
                srcBar[i] = bar > 0 ? bar : BarSeconds;
            }
        }

        /// <summary>The source stops on a bar line (it plays at its level until then).</summary>
        private void Cut(AudioSource source, double at)
        {
            if (source == null || source.clip == null) return;
            source.SetScheduledEndTime(at);
            int i = IndexOf(source);
            if (i >= 0) srcEnd[i] = at;
        }

        /// <summary>Undo a cut: the source plays on.</summary>
        private void Uncut(AudioSource source)
        {
            if (source == null || source.clip == null) return;
            source.SetScheduledEndTime(AudioSettings.dspTime + 3600.0);
            int i = IndexOf(source);
            if (i >= 0) srcEnd[i] = double.MaxValue;
        }

        /// <summary>Every source that sounds or waits: a start at or after the bar line is dropped, the rest stop on it.</summary>
        private void CutAll(double at)
        {
            double dsp = AudioSettings.dspTime;
            for (int i = 0; i < PoolSize; i++)
            {
                AudioSource s = pool[i];
                if (s.clip == null || (!s.isPlaying && srcStart[i] <= dsp)) continue;
                if (srcStart[i] >= at - 1e-6) Release(s);
                else Cut(s, at);
            }
        }

        private double CurrentStartAtOf(AudioSource s) { int i = IndexOf(s); return i >= 0 ? srcStart[i] : AudioSettings.dspTime; }

        /// <summary>The bar length of the current source's track (tests).</summary>
        public double CurrentBarSeconds { get { int i = IndexOf(current); return i >= 0 ? srcBar[i] : BarSeconds; } }

        /// <summary>The DSP time of the current source's scheduled start (tests).</summary>
        public double CurrentStartAt { get { int i = IndexOf(current); return i >= 0 ? srcStart[i] : -1; } }

        /// <summary>The next bar line of the music that sounds at the DSP time earliest (on the grid of its own track: the
        /// demo's BarSeconds, the guitar's 2 s); with no music, earliest itself.</summary>
        private double NextMusicBarLine(double earliest)
        {
            int best = -1;
            for (int i = 0; i < PoolSize; i++)
            {
                AudioSource s = pool[i];
                if (s.clip == null || !s.isPlaying || srcStart[i] > earliest || srcEnd[i] <= earliest) continue;
                if (!s.loop && srcAnchor[i] + (double)s.clip.samples / s.clip.frequency <= earliest) continue;
                if (best < 0 || srcStart[i] > srcStart[best]) best = i;
            }
            if (best < 0) return earliest;
            AudioClip c = pool[best].clip;
            return pool[best].loop
                ? NextBarLine(srcAnchor[best], earliest, c.samples, c.frequency, srcBar[best])
                : NextBarLineOnce(srcAnchor[best], earliest, srcBar[best]);
        }

        /// <summary>The first bar line at or after earliest, for a section that plays once from start.</summary>
        public static double NextBarLineOnce(double start, double earliest, double barSeconds)
        {
            if (earliest <= start) return start;
            return start + Math.Ceiling((earliest - start) / barSeconds - 1e-9) * barSeconds;
        }

        /// <summary>The sample a loop plays at DSP time t, when its sample 0 played at anchor.</summary>
        public static int SampleAt(double anchor, double t, int loopSamples, int frequency)
        {
            long pos = (long)Math.Round((t - anchor) * frequency);
            long m = pos % loopSamples;
            return (int)(m < 0 ? m + loopSamples : m);
        }

        /// <summary>
        /// The first bar line at or after the DSP time earliest, for a loop whose sample 0 played at anchor. The bar lines
        /// are at n bars into each pass of the loop; the end of a pass (the start of the next) is a bar line too. Bar math
        /// in DSP seconds, so a scheduled section starts on the sample of the grid.
        /// </summary>
        public static double NextBarLine(double anchor, double earliest, int loopSamples, int frequency) =>
            NextBarLine(anchor, earliest, loopSamples, frequency, BarSeconds);

        /// <summary>NextBarLine at another tempo (a set piece: 165 BPM).</summary>
        public static double NextBarLine(double anchor, double earliest, int loopSamples, int frequency, double barSeconds)
        {
            double loopSec = (double)loopSamples / frequency;
            int barsInLoop = Math.Max(1, (int)Math.Round(loopSec / barSeconds));
            double e = earliest - anchor;
            double pass = Math.Floor(e / loopSec);
            double inLoop = e - pass * loopSec;
            int k = (int)Math.Ceiling(inLoop / barSeconds - 1e-9);
            double t = k >= barsInLoop ? loopSec : k * barSeconds;
            return anchor + pass * loopSec + t;
        }
    }
}
