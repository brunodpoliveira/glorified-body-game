using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Subtitles;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The casualty calls of the Dining Hall squad (round 603, CANON: "as enemies are picked off, they report their
    /// casualties: 1st one dies: alpha down etc."). When a soldier of the squad dies, a living one calls it on the radio by
    /// call sign, in the order of the deaths: the first death is Alpha, the second Bravo, and on to Foxtrot. The call marked
    /// "backup" asks for the heavy, and HeavyArrival lets the power armour out after it (BackupSaidAt). The double call
    /// (SOLDIER 1, SOLDIER 2, SOLDIER 1: "I just said that, Larry") is fixed to its death, so the player always hears it.
    /// The words are the writer's game/lines/G18_casualty_calls.md (RFab takes, Bruno's picks), copied to
    /// Resources/Writer/G18_casualty_calls.txt by CasualtyCallsSetup.Build. The lines are forced barks: subtitles now, voices
    /// later (round 592). HeavyArrival adds this component at the start of the level when the file has calls.
    /// </summary>
    public sealed class CasualtyCalls : MonoBehaviour
    {
        public const string ResourcePath = "Writer/G18_casualty_calls";
        public const string Soldier = "SOLDIER", Soldier1 = "SOLDIER 1", Soldier2 = "SOLDIER 2", Armour = "ARMOUR";
        /// <summary>s from the death to the call: the shock of the others comes first.</summary>
        public const float CallDelay = 0.8f;
        /// <summary>The second "Delta down" starts this far into the first: right after him.</summary>
        public const float EchoAt = 0.8f;
        private const float LineGap = 0.15f;
        private const float MinLineSeconds = 1.3f;

        public sealed class CallLine
        {
            public string who, line;
        }

        public sealed class Call
        {
            public int number;
            public string id;
            public bool backup;
            public readonly List<CallLine> lines = new List<CallLine>();
        }

        /// <summary>One line that played: the death it called, the tag of the file, the speaker, the words.</summary>
        public readonly struct Said
        {
            public readonly int call;
            public readonly string who, speaker, line;
            public readonly float at;
            public Said(int call, string who, string speaker, string line, float at) { this.call = call; this.who = who; this.speaker = speaker; this.line = line; this.at = at; }
        }

        public Transform squad;
        public Transform armourGroup;

        public int Deaths { get; private set; }
        /// <summary>The calls that finished (or found nobody to say them).</summary>
        public int CallsDone { get; private set; }
        /// <summary>The time the backup call started; -1 before.</summary>
        public float BackupSaidAt { get; private set; } = -1f;
        /// <summary>The backup call came, or nobody was left to make it: the armour does not wait for it.</summary>
        public bool BackupOver => BackupSaidAt >= 0f || backupSkipped;
        public bool HasBackupCall { get { foreach (Call c in Calls) if (c.backup) return true; return false; } }
        public IReadOnlyList<Said> Log => log;
        public List<Call> Calls => calls ??= Load();

        private static readonly List<CasualtyCalls> live = new List<CasualtyCalls>();
        private List<Call> calls;
        private readonly List<Said> log = new List<Said>();
        private readonly List<SoldierBrain> roster = new List<SoldierBrain>();
        private readonly List<SoldierBrain> found = new List<SoldierBrain>();
        private readonly List<EnemySpawn> markers = new List<EnemySpawn>();
        private readonly Queue<int> pending = new Queue<int>();
        private bool playing;
        private bool backupSkipped;
        private float nextCheck;

        /// <summary>The man is one of a squad with casualty calls: its own "man down" barks stay quiet (FireTeam, SoldierBrain).</summary>
        public static bool Covers(SoldierBrain man)
        {
            if (man == null) return false;
            foreach (CasualtyCalls c in live)
                if (c != null && c.squad != null && man.transform.IsChildOf(c.squad) && !c.InArmour(man.transform)) return true;
            return false;
        }

        /// <summary>The calls of the writer's file in Resources; empty when it is missing.</summary>
        public static List<Call> Load()
        {
            TextAsset text = Resources.Load<TextAsset>(ResourcePath);
            return text != null ? Parse(text.text) : new List<Call>();
        }

        private static readonly Regex Heading = new Regex(@"^###\s+(\d+)\.\s+([A-Za-z_]+)");
        private static readonly Regex Spoken = new Regex(@"^(SOLDIER 1|SOLDIER 2|SOLDIER|ARMOUR):\s*(.+)$");

        /// <summary>
        /// The calls under "## The calls": a heading "### N. id" for the Nth death (an id with "backup" in it asks for the
        /// heavy), then its lines "SPEAKER: line  (direction)". The direction (after two spaces) is not shown.
        /// </summary>
        public static List<Call> Parse(string text)
        {
            var result = new List<Call>();
            bool inCalls = false;
            Call current = null;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.StartsWith("## ")) { inCalls = line.Trim() == "## The calls"; current = null; continue; }
                if (!inCalls) continue;
                Match h = Heading.Match(line);
                if (h.Success)
                {
                    current = new Call { number = int.Parse(h.Groups[1].Value), id = h.Groups[2].Value };
                    current.backup = current.id.Contains("backup");
                    result.Add(current);
                    continue;
                }
                if (current == null) continue;
                Match s = Spoken.Match(line.Trim());
                if (!s.Success) continue;
                string words = s.Groups[2].Value;
                int direction = words.IndexOf("  (");
                if (direction >= 0) words = words.Substring(0, direction);
                words = words.Trim();
                if (words.Length > 0) current.lines.Add(new CallLine { who = s.Groups[1].Value, line = words });
            }
            return result;
        }

        private void OnEnable() => live.Add(this);
        private void OnDisable() => live.Remove(this);

        private bool InArmour(Transform t) => armourGroup != null && t.IsChildOf(armourGroup);

        private static bool Up(SoldierBrain m) => m != null && m.gameObject.activeInHierarchy && m.Current != SoldierBrain.Phase.Dead && !(m.TryGetComponent(out Health h) && h.IsDead);

        private void Update()
        {
            if (squad == null || Time.time < nextCheck) return;
            nextCheck = Time.time + 0.1f;
            if (roster.Count == 0 && !TakeRoster()) return;
            int dead = 0;
            foreach (SoldierBrain m in roster) if (!Up(m)) dead++;
            while (Deaths < dead)
            {
                Deaths++;
                pending.Enqueue(Deaths);
                RunTelemetry.Event("casualty", $"{name}:{Deaths}");
            }
            if (pending.Count > 0 && !playing) StartCoroutine(Play());
        }

        /// <summary>The men of the squad, once every marker spawned its man (the armour is not one of them).</summary>
        private bool TakeRoster()
        {
            squad.GetComponentsInChildren(true, markers);
            foreach (EnemySpawn e in markers) if (!InArmour(e.transform)) return false;
            squad.GetComponentsInChildren(found);
            foreach (SoldierBrain m in found) if (!InArmour(m.transform)) roster.Add(m);
            return roster.Count > 0;
        }

        private IEnumerator Play()
        {
            playing = true;
            yield return new WaitForSeconds(CallDelay);
            while (pending.Count > 0)
            {
                int number = pending.Dequeue();
                Call call = Calls.Find(c => c.number == number);
                if (call != null) yield return Say(call);
                if (call != null && call.backup && BackupSaidAt < 0f) backupSkipped = true;
                CallsDone++;
            }
            playing = false;
        }

        private IEnumerator Say(Call call)
        {
            SoldierBrain first = null, second = null;
            for (int i = 0; i < call.lines.Count; i++)
            {
                CallLine l = call.lines[i];
                SoldierBrain who = Speaker(l.who, ref first, ref second);
                if (who == null)
                {
                    RunTelemetry.Event("casualty_call_skipped", $"{call.id}:{l.who}");
                    yield break; // nobody left to say it (the rest of an exchange needs its two men)
                }
                float seconds = Mathf.Max(MinLineSeconds, SubtitleService.ReadSeconds(l.line));
                Bark.SayForced(who.gameObject, l.line, seconds);
                if (call.backup && BackupSaidAt < 0f) BackupSaidAt = Time.time;
                log.Add(new Said(call.number, l.who, who.name, l.line, Time.time));
                RunTelemetry.Event("casualty_call", $"{call.id}:{who.name}:{l.line}");
                bool echo = i + 1 < call.lines.Count && call.lines[i + 1].who == Soldier2;
                yield return new WaitForSeconds(echo ? seconds * EchoAt : seconds + LineGap);
            }
        }

        /// <summary>
        /// The speaker of a tag: SOLDIER and SOLDIER 1 are one living man of the squad, SOLDIER 2 another, ARMOUR the operator
        /// of the power armour. A tag with nobody falls back: a soldier to the armour, the armour to a soldier.
        /// </summary>
        private SoldierBrain Speaker(string tag, ref SoldierBrain first, ref SoldierBrain second)
        {
            SoldierBrain armour = TheArmour();
            if (tag == Armour) return armour ?? AnyMan(null);
            if (tag == Soldier2)
            {
                if (!Up(second)) second = AnyMan(first) ?? (armour != first ? armour : null);
                return second;
            }
            if (!Up(first)) first = AnyMan(second) ?? (armour != second ? armour : null);
            return first;
        }

        private SoldierBrain AnyMan(SoldierBrain not)
        {
            foreach (SoldierBrain m in roster) if (m != not && Up(m)) return m;
            return null;
        }

        private SoldierBrain TheArmour()
        {
            if (armourGroup == null || !armourGroup.gameObject.activeInHierarchy) return null;
            SoldierBrain a = armourGroup.GetComponentInChildren<SoldierBrain>();
            return Up(a) ? a : null;
        }
    }
}
