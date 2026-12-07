using System.Collections;
using System.Collections.Generic;
using GlorifiedBody.Audio;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using UnityEngine;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// What the building does with the order of the plinths (the obligatory art puzzle, RULINGS rounds 583 to 586, DEMO_PLAN §10.5b).
    /// Azoth trains her as it was trained. No words, no damage.
    /// - A wrong order (PlinthPuzzle.WrongOrder): after the chime, about two seconds of hard static from the PA, and the foyer lamps
    ///   flicker. Then they come back as they were.
    /// - The right order (PlinthPuzzle.Sorted): after the chime, a soft warm tone, and the foyer lamps go warm. Then the memory of
    ///   Modesty plays (cutscene 08b), and it costs her SHORT +10 (the round 34 rule, as the name card of G12). Back in the foyer, the
    ///   far clank of the U0 door (the flag opened it already) and the reward drawer slides out of the base of Modesty.
    /// A load, or a flag raised by other code (a bot, a test, the debug keys), gives the end state at once: warm lamps, drawer open,
    /// no sound and no cutscene. Numbers PROPOSED.
    /// </summary>
    public sealed class PlinthReward : MonoBehaviour
    {
        public const string StaticSound = "pa_static", WarmSound = "warm_tone", FarClankSound = "far_clank";

        public PlinthPuzzle puzzle;
        [Tooltip("The foyer's lamps: they flicker at a wrong order and go warm at the right one.")]
        public Light[] lamps = new Light[0];
        [Tooltip("The PA speaker of the foyer: the static and the tone play here.")]
        public Transform pa;
        public CutsceneAsset memory;
        public PlinthDrawer drawer;
        public Color warm = new Color(1f, 0.78f, 0.55f);
        [Range(0f, 1f)] public float warmShare = 0.55f;
        [Min(0f)] public float staticSeconds = 2f, chimeSeconds = 1.1f, warmSeconds = 2.5f, shortGain = 10f;

        public static int Statics { get; private set; }
        public static int Rewards { get; private set; }
        /// <summary>The lamps flicker now (the tests).</summary>
        public bool Flickering { get; private set; }
        /// <summary>The share of the way from the lamps' own colour to the warm colour now (the tests): 0 to warmShare.</summary>
        public float Warmth { get; private set; }
        /// <summary>The reward plays (the chime, the tone, the memory, the drawer).</summary>
        public bool Running { get; private set; }

        private readonly List<(Light l, Color colour, float intensity)> own = new List<(Light, Color, float)>();
        private Coroutine flicker;

        private void Awake()
        {
            foreach (Light l in lamps) if (l != null) own.Add((l, l.color, l.intensity));
        }

        private void OnEnable()
        {
            if (puzzle != null) { puzzle.WrongOrder += OnWrong; puzzle.Sorted += OnSorted; }
            StoryFlags.OnChanged += OnFlag;
        }

        private void OnDisable()
        {
            if (puzzle != null) { puzzle.WrongOrder -= OnWrong; puzzle.Sorted -= OnSorted; }
            StoryFlags.OnChanged -= OnFlag;
        }

        private string Flag => puzzle != null ? puzzle.flag : "";

        private void Start()
        {
            if (!string.IsNullOrEmpty(Flag) && StoryFlags.Has(Flag)) EndState();
        }

        /// <summary>A load sets the end state or the lamps' own colour. A raise by other code than the puzzle: the end state, no show.</summary>
        private void OnFlag(string changed)
        {
            if (changed != null && changed != Flag) return;
            bool up = !string.IsNullOrEmpty(Flag) && StoryFlags.Has(Flag);
            if (changed == null) { if (up) EndState(); else Reset(); return; }
            if (up && !Running) StartCoroutine(RaisedElsewhere());
        }

        /// <summary>The puzzle raises the flag before Sorted: wait one frame, and act only when Sorted did not start the show.</summary>
        private IEnumerator RaisedElsewhere()
        {
            yield return null;
            if (!Running) EndState();
        }

        private void OnWrong()
        {
            if (Running) return;
            if (flicker != null) StopCoroutine(flicker);
            flicker = StartCoroutine(Static());
        }

        private void OnSorted()
        {
            if (Running) return;
            StopAllCoroutines();
            Restore();
            StartCoroutine(Reward());
        }

        private Vector3 PaPoint => pa != null ? pa.position : transform.position + Vector3.up * 3f;

        /// <summary>About two seconds of hard static from the PA, and the lamps flicker with it.</summary>
        private IEnumerator Static()
        {
            yield return new WaitForSeconds(chimeSeconds);
            Statics++;
            RunTelemetry.Event("plinths_static", "");
            Sfx.Play(StaticSound, PaPoint, 0.6f, 0f); // hard, but under the chime: the clip is dense (RMS/peak 0.42)
            Flickering = true;
            float t0 = Time.time;
            while (Time.time - t0 < staticSeconds)
            {
                float n = Mathf.PerlinNoise((Time.time - t0) * 14f, 0.61f);
                float k = n > 0.5f ? 1f : n > 0.32f ? 0.35f : 0.05f;
                foreach ((Light l, Color c, float i) in own) if (l != null) l.intensity = i * k;
                yield return null;
            }
            foreach ((Light l, Color c, float i) in own) if (l != null) l.intensity = i;
            Flickering = false;
            flicker = null;
        }

        private IEnumerator Reward()
        {
            Running = true;
            Rewards++;
            RunTelemetry.Event("plinths_reward", "");
            yield return new WaitForSeconds(chimeSeconds);
            Sfx.Play(WarmSound, PaPoint, 0.9f, 0f);
            float t0 = Time.time;
            while (Time.time - t0 < warmSeconds)
            {
                SetWarmth(warmShare * Mathf.SmoothStep(0f, 1f, (Time.time - t0) / warmSeconds));
                yield return null;
            }
            SetWarmth(warmShare);
            yield return new WaitForSeconds(0.6f);
            if (memory != null && CutscenePlayer.Play(memory))
            {
                yield return null;
                while (CutscenePlayer.IsPlaying) yield return null;
            }
            PsychicStats stats = FindAnyObjectByType<PsychicStats>();
            if (stats != null && shortGain > 0f) stats.AddShort(shortGain);
            yield return new WaitForSeconds(0.5f);
            // "Far off, a steel door unlocks" (round 586, shot 7): the U0 door, heard through the building, not from its place.
            Sfx.Play(FarClankSound, PaPoint, SoundChannel.Sfx, 0.7f, false, 0f);
            yield return new WaitForSeconds(1.2f);
            if (drawer != null) drawer.Open(true);
            Running = false;
        }

        /// <summary>Warm lamps and the drawer open, at once.</summary>
        public void EndState()
        {
            if (flicker != null) { StopCoroutine(flicker); flicker = null; Flickering = false; }
            foreach ((Light l, Color c, float i) in own) if (l != null) l.intensity = i;
            SetWarmth(warmShare);
            if (drawer != null) drawer.Open(false);
        }

        /// <summary>The lamps as built, the drawer shut (a load of a save before the puzzle).</summary>
        public void Reset()
        {
            StopAllCoroutines();
            Running = false;
            Restore();
            if (drawer != null) drawer.Shut();
        }

        private void Restore()
        {
            Flickering = false;
            flicker = null;
            foreach ((Light l, Color c, float i) in own) if (l != null) { l.intensity = i; l.color = c; }
            Warmth = 0f;
        }

        private void SetWarmth(float k)
        {
            Warmth = k;
            foreach ((Light l, Color c, float i) in own) if (l != null) l.color = Color.Lerp(c, warm, k);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() { Statics = 0; Rewards = 0; }
    }
}
