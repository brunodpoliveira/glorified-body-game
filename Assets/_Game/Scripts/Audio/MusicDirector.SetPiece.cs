using System;
using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.Audio
{
    /// <summary>The events of a set piece: the power armour comes in, the fight ends.</summary>
    public enum SetPieceEvent { Armour, End }

    /// <summary>
    /// A set piece's own music, cut by event (Bruno, 2026-11-15: the Dining Hall, "Still B", "Yes, cut it"; round 104: the
    /// set piece has its own music). The files are in Resources/Audio/Music/_setpiece/&lt;room id&gt;/ (tools/setpiece_import.sh):
    /// entry (once), fight_loop, armour_entry (once), armour_loop, end (once). Every file starts on a bar line of its tempo.
    /// The hybrid fight of W16 (CANON, rounds 675, 713 and 714, tools/hybrid_music_import.sh) adds entry_muffled and fight_loop_muffled:
    /// the same files, low-passed, that play in step with them behind the locked door (MusicDirector.SetPieceMuffle).
    /// </summary>
    public sealed class SetPieceMusic
    {
        public const string Folder = "Audio/Music/_setpiece/";
        public const string Entry = "entry", FightLoop = "fight_loop", ArmourEntry = "armour_entry", ArmourLoop = "armour_loop", End = "end";
        public const string FightLoopMuffled = "fight_loop_muffled", EntryMuffled = "entry_muffled";

        public string Key { get; private set; }
        public double Bpm { get; private set; }
        public double BarSeconds => 240.0 / Bpm;
        public AudioClip EntryClip, FightLoopClip, ArmourEntryClip, ArmourLoopClip, EndClip;
        /// <summary>The fight loop and the entry low-passed (each one length with its clear file), or null.</summary>
        public AudioClip FightLoopMuffledClip, EntryMuffledClip;
        /// <summary>The entry starts at once (the schedule lead), not on the next bar line of the music before it: the W16 entry
        /// opens on a hit that goes with the glass break of the wake. False: the Dining Hall rule (the next bar line).</summary>
        public bool StartNow;

        /// <summary>The kit of a room, or null when it has no entry or no fight loop.</summary>
        public static SetPieceMusic Load(string key, double bpm)
        {
            if (string.IsNullOrEmpty(key) || bpm <= 0) return null;
            var kit = new SetPieceMusic
            {
                Key = key,
                Bpm = bpm,
                EntryClip = Resources.Load<AudioClip>(Folder + key + "/" + Entry),
                FightLoopClip = Resources.Load<AudioClip>(Folder + key + "/" + FightLoop),
                ArmourEntryClip = Resources.Load<AudioClip>(Folder + key + "/" + ArmourEntry),
                ArmourLoopClip = Resources.Load<AudioClip>(Folder + key + "/" + ArmourLoop),
                EndClip = Resources.Load<AudioClip>(Folder + key + "/" + End),
                FightLoopMuffledClip = Resources.Load<AudioClip>(Folder + key + "/" + FightLoopMuffled),
                EntryMuffledClip = Resources.Load<AudioClip>(Folder + key + "/" + EntryMuffled),
            };
            return kit.EntryClip != null && kit.FightLoopClip != null ? kit : null;
        }

        /// <summary>The length of a clip in bars of this tempo (a whole number for a cut file).</summary>
        public int Bars(AudioClip clip) => clip == null ? 0 : (int)Math.Round(clip.samples / (BarSeconds * clip.frequency));
    }

    /// <summary>One section of a set piece as scheduled (tests read the order and the times).</summary>
    public readonly struct SetPieceStart
    {
        public readonly string Name;
        public readonly double At;
        public SetPieceStart(string name, double at) { Name = name; At = at; }
        public override string ToString() => $"{Name}@{At:0.000000}";
    }

    public sealed partial class MusicDirector
    {
        private sealed class Section
        {
            public AudioSource Source;
            /// <summary>The muffled twin of a loop: the same start, the same length, so it plays the same sample (or null).</summary>
            public AudioSource Twin;
            public double Start;
            public string Name;
        }

        /// <summary>The crossfade between the fight loop and its muffled twin (PROPOSED).</summary>
        public const float MuffleSeconds = 0.4f;
        private bool spMuffleOn;
        private float spMuffle;

        private SetPieceMusic setPiece;
        private SetPieceMusic spRequestKit;
        private bool spRequested, spRequestArmour, spRequestMuffled, spAbort, spCueArmour, spCueEnd;
        private bool spArmour, spEnding;
        private double spDoneAt = -1;
        private AudioSource spBefore;
        private readonly List<Section> spSections = new List<Section>();
        private readonly List<SetPieceStart> spLog = new List<SetPieceStart>();

        /// <summary>
        /// A set piece starts (RoomScore: she is in the room and the squad sees her). Its entry starts on the next bar line
        /// of the music that plays (the combat track's grid), then its fight loop. It holds the music (Score, a fight) until
        /// its end section is over or Hold(null). armourAlready: the armour came before (a load): the entry goes to the
        /// armour loop. muffled: it starts muffled (the W16 music when Lucy comes back behind the locked door, round 714).
        /// </summary>
        public static void SetPiece(SetPieceMusic kit, bool armourAlready = false, bool muffled = false)
        {
            if (Instance == null || kit == null) return;
            Instance.spRequestKit = kit;
            Instance.spRequestArmour = armourAlready;
            Instance.spRequestMuffled = muffled;
            Instance.spRequested = true;
            Instance.score = null;
            Instance.fightScore = true;
            Instance.hold = MusicState.Score;
        }

        /// <summary>An event of the set piece: its section starts on the next bar line of the set piece. No set piece: nothing.</summary>
        public static void SetPieceCue(SetPieceEvent e)
        {
            if (Instance == null || (Instance.setPiece == null && !Instance.spRequested)) return;
            if (e == SetPieceEvent.End) Instance.spCueEnd = true;
            else Instance.spCueArmour = true;
        }

        /// <summary>
        /// The set piece plays muffled (true) or clear (false): the hybrid fight behind the locked door of W16 (CANON, round 675).
        /// A loop with a muffled twin crossfades to it over MuffleSeconds; both play all the time from one start, so the loop
        /// position stays in step. A section with no twin (the end, the Dining Hall files) plays clear.
        /// </summary>
        public static void SetPieceMuffle(bool on)
        {
            if (Instance != null) Instance.spMuffleOn = on;
        }

        public bool SetPieceActive => setPiece != null || spRequested;
        /// <summary>The key of the set piece that plays or waits (G18, W16), or null.</summary>
        public string SetPieceKey => setPiece != null ? setPiece.Key : spRequested && spRequestKit != null ? spRequestKit.Key : null;
        /// <summary>The muffle now: 0 clear, 1 muffled (tests).</summary>
        public float SetPieceMuffleLevel => spMuffle;
        /// <summary>The sections of the last set piece in the order they were scheduled, with their DSP start times.</summary>
        public IReadOnlyList<SetPieceStart> SetPieceLog => spLog;
        /// <summary>The bar line where the end section of the last set piece stops (the music hands back there). -1 before.</summary>
        public double SetPieceDoneAt => spDoneAt;
        public double SetPieceBarSeconds => setPiece != null ? setPiece.BarSeconds : 0;
        public int SetPieces { get; private set; }

        private bool HeldBySetPiece(AudioSource s)
        {
            foreach (Section x in spSections) if (x.Source == s || x.Twin == s) return true;
            return false;
        }

        /// <summary>The set piece owns the music this frame (true), or it ended or stopped (false: the normal path runs).</summary>
        private bool StepSetPiece(double dsp)
        {
            if (spRequested) BeginSetPiece(dsp);
            if (setPiece == null) { spCueArmour = spCueEnd = false; return false; }
            if (spAbort || hold != MusicState.Score)
            {
                spAbort = false;
                CancelSetPiece(dsp);
                return false;
            }
            if (spCueEnd && !spEnding) CueEnd(dsp);
            else if (spCueArmour && !spArmour && !spEnding) CueArmour(dsp);
            spCueArmour = spCueEnd = false;
            Section now = SectionAt(dsp);
            current = now != null ? now.Source : spSections[0].Source;
            // A section before the one that plays, and silent now, gives its source back.
            for (int i = spSections.Count - 1; i >= 0; i--)
            {
                Section x = spSections[i];
                if (x != now && now != null && x.Start < now.Start && !x.Source.isPlaying)
                {
                    Release(x.Source);
                    Release(x.Twin);
                    spSections.RemoveAt(i);
                }
            }
            // The music before the set piece, cut on the entry's bar line, gives its source back once the cut is past: a cut source kept
            // its clip and its level, and one could still read as heard on the game-over screen (GameOverMusicTests, 2026-12-10).
            for (int i = 0; i < PoolSize; i++)
            {
                AudioSource s = pool[i];
                if (s.clip != null && srcEnd[i] <= dsp && s != current && !HeldBySetPiece(s)) Release(s);
            }
            // A quarter second before the end section stops: the normal state is scheduled on that bar line.
            if (spEnding && dsp >= spDoneAt - 0.25)
            {
                FinishSetPiece();
                return false;
            }
            return true;
        }

        private void BeginSetPiece(double dsp)
        {
            spRequested = false;
            SetPieceMusic kit = spRequestKit;
            spRequestKit = null;
            if (setPiece != null) ReleaseSections();
            double at = kit.StartNow ? dsp + ScheduleLead : NextMusicBarLine(dsp + ScheduleLead);
            spBefore = current;
            CutAll(at);
            ClearArc();
            previous = null;
            setPiece = kit;
            spLog.Clear();
            spArmour = spRequestArmour && kit.ArmourLoopClip != null;
            spEnding = false;
            spDoneAt = -1;
            spCueArmour = spCueEnd = false;
            spMuffleOn = spRequestMuffled;
            spMuffle = spRequestMuffled ? 1f : 0f;
            AddSection(kit.EntryClip, false, at, SetPieceMusic.Entry, kit.EntryMuffledClip);
            double next = at + kit.Bars(kit.EntryClip) * kit.BarSeconds;
            if (spArmour) AddSection(kit.ArmourLoopClip, true, next, SetPieceMusic.ArmourLoop);
            else AddSection(kit.FightLoopClip, true, next, SetPieceMusic.FightLoop, kit.FightLoopMuffledClip);
            current = spSections[0].Source;
            fade = 1f;
            CurrentIsPlaceholder = false;
            SetPieces++;
            RunTelemetry.Event("music_setpiece", $"{kit.Key}:entry");
        }

        private void CueArmour(double dsp)
        {
            spArmour = true;
            if (setPiece.ArmourEntryClip == null && setPiece.ArmourLoopClip == null) return;
            double at = NextSetPieceBarLine(dsp + ScheduleLead);
            CutSections(at);
            double next = at;
            if (setPiece.ArmourEntryClip != null)
            {
                AddSection(setPiece.ArmourEntryClip, false, at, SetPieceMusic.ArmourEntry);
                next = at + setPiece.Bars(setPiece.ArmourEntryClip) * setPiece.BarSeconds;
            }
            AddSection(setPiece.ArmourLoopClip != null ? setPiece.ArmourLoopClip : setPiece.FightLoopClip, true, next, SetPieceMusic.ArmourLoop);
            RunTelemetry.Event("music_setpiece", $"{setPiece.Key}:armour");
        }

        private void CueEnd(double dsp)
        {
            spEnding = true;
            double at = NextSetPieceBarLine(dsp + ScheduleLead);
            CutSections(at);
            if (setPiece.EndClip != null) AddSection(setPiece.EndClip, false, at, SetPieceMusic.End);
            spDoneAt = at + setPiece.Bars(setPiece.EndClip) * setPiece.BarSeconds;
            RunTelemetry.Event("music_setpiece", $"{setPiece.Key}:end");
        }

        /// <summary>The end section is over: the normal states take the music on its last bar line (StartTrack, resumeAt).</summary>
        private void FinishSetPiece()
        {
            resumeAt = spDoneAt;
            Section last = spSections.Count > 0 ? spSections[spSections.Count - 1] : null;
            foreach (Section x in spSections)
            {
                if (last == null || x.Source != last.Source) Release(x.Source);
                Release(x.Twin);
            }
            if (last != null) current = last.Source;
            spSections.Clear();
            setPiece = null;
            spBefore = null;
            hold = null;
            score = null;
            fightScore = false;
            RunTelemetry.Event("music_setpiece", "done");
        }

        /// <summary>She left the room, a cutscene, a death: the sections that wait are dropped, the one that plays fades out
        /// as any track (a muffled loop fades out muffled). Before the entry sounds, the music before it plays on.</summary>
        private void CancelSetPiece(double dsp)
        {
            Section now = SectionAt(dsp);
            AudioSource keep = now == null ? null : now.Twin != null && spMuffle >= 0.5f ? now.Twin : now.Source;
            foreach (Section x in spSections)
            {
                if (x.Source != keep) Release(x.Source);
                if (x.Twin != keep) Release(x.Twin);
            }
            if (keep != null)
            {
                Uncut(keep);
                current = keep;
            }
            else if (spBefore != null && spBefore.clip != null)
            {
                Uncut(spBefore);
                current = spBefore;
            }
            // A source the set piece cut and no one holds now (the track that faded out when the set piece came) stops here: else it
            // played on at its old level until the entry's bar line, up to one bar into a death screen (GameOverMusicTests, 2026-12-10).
            for (int i = 0; i < PoolSize; i++)
            {
                AudioSource s = pool[i];
                if (s != current && s.clip != null && srcEnd[i] < double.MaxValue) Release(s);
            }
            spSections.Clear();
            setPiece = null;
            spBefore = null;
            spCueArmour = spCueEnd = false;
            previous = null;
            fade = 1f;
            RunTelemetry.Event("music_setpiece", "stopped");
        }

        private void ReleaseSections()
        {
            foreach (Section x in spSections) { Release(x.Source); Release(x.Twin); }
            spSections.Clear();
        }

        /// <summary>A section on its start time. twin: a muffled copy of the same length, started with it at no level.</summary>
        private void AddSection(AudioClip clip, bool loop, double at, string name, AudioClip twin = null)
        {
            if (clip == null) return;
            double bar = setPiece != null ? setPiece.BarSeconds : 0;
            AudioSource source = Free();
            Schedule(source, clip, loop, 0, at, bar);
            float level = GameAudio.Volume(SoundChannel.Music) * DuckFactor;
            source.volume = twin != null ? level * (1f - spMuffle) : level;
            var section = new Section { Source = source, Start = at, Name = name };
            spSections.Add(section); // before the twin's Free: the source is held
            if (twin != null && twin.samples == clip.samples && twin.frequency == clip.frequency)
            {
                AudioSource t = Free();
                Schedule(t, twin, loop, 0, at, bar);
                t.volume = level * spMuffle;
                section.Twin = t;
            }
            spLog.Add(new SetPieceStart(name, at));
        }

        /// <summary>The sections that start on or after the bar line are dropped; the one that plays stops on it.</summary>
        private void CutSections(double at)
        {
            for (int i = spSections.Count - 1; i >= 0; i--)
            {
                Section x = spSections[i];
                if (x.Start >= at - 1e-6) { Release(x.Source); Release(x.Twin); spSections.RemoveAt(i); }
                else { Cut(x.Source, at); Cut(x.Twin, at); }
            }
        }

        /// <summary>The section that plays at t: the last one scheduled to start at or before it.</summary>
        private Section SectionAt(double t)
        {
            Section best = null;
            foreach (Section x in spSections)
                if (x.Start <= t && (best == null || x.Start > best.Start)) best = x;
            return best;
        }

        /// <summary>The next bar line of the set piece's own tempo, from the section that plays then.</summary>
        private double NextSetPieceBarLine(double earliest)
        {
            double bar = setPiece.BarSeconds;
            Section s = SectionAt(earliest);
            if (s == null) s = spSections.Count > 0 ? spSections[0] : null;
            if (s == null) return earliest;
            return s.Source.loop
                ? NextBarLine(s.Start, earliest, s.Source.clip.samples, s.Source.clip.frequency, bar)
                : NextBarLineOnce(s.Start, earliest, bar);
        }

        private void SetPieceVolumes(float level)
        {
            spMuffle = Mathf.MoveTowards(spMuffle, spMuffleOn ? 1f : 0f, Time.unscaledDeltaTime / MuffleSeconds);
            foreach (Section x in spSections)
            {
                if (x.Twin == null) { x.Source.volume = level; continue; }
                x.Source.volume = level * (1f - spMuffle);
                x.Twin.volume = level * spMuffle;
            }
        }
    }
}
