using System.Collections;
using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Rooms;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// A fixture of the world (DEMO_PLAN.md §3.4, round 30, Bruno: the player can microwave food, drink coffee, flush a
    /// toilet and run a faucet, no gameplay effect): the Interact key, a sound and a small animation of the prop, not of
    /// her. The microwave runs its seconds with the light on, then dings. The coffee machine fills a cup, she drinks,
    /// nothing changes. The toilet flushes, and a hider of the room answers it once ("Occupied."). The faucet runs until
    /// she leaves the room, or until she turns it off. The sounds are placeholders (tools/fixture_placeholders.py).
    /// Round 553: a coffee machine may have a stream, a steam and a lamp (Act1PlayFixes.CoffeeRun sets them); with none it runs as before.
    /// </summary>
    public sealed class Fixture : Interactable
    {
        public enum Kind { Microwave, Coffee, Toilet, Faucet }

        public const string HumKey = "microwave_hum", DingKey = "microwave_ding", PumpKey = "coffee_pump", FlushKey = "toilet_flush", RunKey = "faucet_run";
        public const float FillSeconds = 3f, DrinkSeconds = 2f, FlushSeconds = 3f;

        public Kind kind;
        public string thing = "the microwave";
        [Tooltip("The microwave's light, the faucet's stream, the coffee cup: shown while it runs (the cup hides while she drinks).")]
        public GameObject shown;
        [Tooltip("The coffee in the cup (it grows), the toilet's water (it drops and comes back).")]
        public Transform moving;
        [Min(0.5f)] public float runSeconds = 12f;
        [Tooltip("The toilet: a hider of the room says it once when it flushes (the plan: the hider in G6, \"Occupied.\").")]
        public string answerLine = "";

        [Header("The coffee machine (round 553; empty: the greybox run)")]
        [Tooltip("The stream from the spout into the cup: shown while it pours, with a little wobble.")]
        public GameObject stream;
        [Tooltip("The steam over the full cup: it plays when the cup is full and stops when she drinks.")]
        public ParticleSystem steam;
        [Tooltip("A lamp of the machine (its lit button): on while it runs.")]
        public GameObject runLight;

        /// <summary>The coffee machine: the stream starts this long after the pump, and stops this long before the cup is full.</summary>
        public const float StreamDelay = 0.3f, StreamStopsEarly = 0.25f;

        public bool Running { get; private set; }
        public int Uses { get; private set; }
        public bool Answered { get; private set; }
        public static int Dings { get; private set; }

        private AudioSource loop;
        private Coroutine run;
        private Transform her;
        private Vector3 restScale;
        private Vector3 restPosition;

        public override string Hint => "use " + thing;
        public override InteractKind KindFor(Interactor who) => InteractKind.Act;
        public override string TextFor(Interactor who) => "";

        private void Awake()
        {
            if (moving != null)
            {
                restScale = moving.localScale;
                restPosition = moving.localPosition;
            }
            if (kind == Kind.Coffee) SetFill(0f); // the cup starts empty
        }

        public override string Confirm(Interactor who)
        {
            Uses++;
            RunTelemetry.Event("fixture", $"{kind}:{name}");
            switch (kind)
            {
                case Kind.Microwave:
                    if (Running) return "fixture:busy:" + name;
                    run = StartCoroutine(Microwave());
                    return "fixture:microwave";
                case Kind.Coffee:
                    if (Running) return "fixture:busy:" + name;
                    run = StartCoroutine(Coffee());
                    return "fixture:coffee";
                case Kind.Toilet:
                    if (Running) return "fixture:busy:" + name;
                    run = StartCoroutine(Toilet());
                    return "fixture:toilet";
                default:
                    if (Running)
                    {
                        StopFaucet();
                        return "fixture:faucet_off";
                    }
                    StartFaucet(who != null ? who.transform : null);
                    return "fixture:faucet_on";
            }
        }

        private void Update()
        {
            // The faucet runs until she leaves the room (the plan).
            if (Running && kind == Kind.Faucet && her != null && !Room.Same(transform.position, her.position)) StopFaucet();
        }

        private IEnumerator Microwave()
        {
            Running = true;
            if (shown != null) shown.SetActive(true);
            loop = Sfx.Loop(HumKey, gameObject, 0.6f);
            yield return new WaitForSeconds(runSeconds);
            StopLoop();
            if (shown != null) shown.SetActive(false);
            Sfx.Play(DingKey, Point, 0.9f, 0f);
            Dings++;
            Running = false;
        }

        private IEnumerator Coffee()
        {
            Running = true;
            if (runLight != null) runLight.SetActive(true);
            Sfx.Play(PumpKey, Point, 0.8f, 0f);
            float t = 0f, pour = FillSeconds - StreamStopsEarly;
            Vector3 streamScale = stream != null ? stream.transform.localScale : Vector3.one;
            while (t < FillSeconds)
            {
                t += Time.deltaTime;
                if (stream != null)
                {
                    // Round 553: the coffee runs from the spout a beat after the pump, and stops just before the cup is full.
                    bool on = t >= StreamDelay && t < pour;
                    if (stream.activeSelf != on) stream.SetActive(on);
                    if (on) { float w = 1f + 0.18f * Mathf.Sin(t * 37f) * Mathf.Sin(t * 11f); stream.transform.localScale = new Vector3(streamScale.x * w, streamScale.y, streamScale.z * w); }
                    SetFill(Mathf.Clamp01((t - StreamDelay) / (pour - StreamDelay)));
                }
                else SetFill(Mathf.Clamp01(t / FillSeconds));
                yield return null;
            }
            if (stream != null) { stream.SetActive(false); stream.transform.localScale = streamScale; }
            if (steam != null) steam.Play(true);
            yield return new WaitForSeconds(1f);
            // She drinks: the cup leaves the machine for a moment and comes back empty. Nothing changes (L9: ORAL INTAKE: NONE).
            if (steam != null) steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (shown != null) shown.SetActive(false);
            yield return new WaitForSeconds(DrinkSeconds);
            SetFill(0f);
            if (shown != null) shown.SetActive(true);
            if (runLight != null) runLight.SetActive(false);
            Running = false;
        }

        /// <summary>The coffee in the cup: its height from nothing to the rest scale, standing on the cup's floor.</summary>
        private void SetFill(float u)
        {
            if (moving == null) return;
            float h = Mathf.Lerp(0.004f, restScale.y, u);
            moving.localScale = new Vector3(restScale.x, h, restScale.z);
            moving.localPosition = restPosition + Vector3.up * (h - restScale.y) * 0.5f;
        }

        private IEnumerator Toilet()
        {
            Running = true;
            Sfx.Play(FlushKey, Point, 0.9f, 0f);
            float t = 0f;
            while (t < FlushSeconds)
            {
                t += Time.deltaTime;
                if (moving != null)
                {
                    float drop = t < 0.8f ? t / 0.8f : Mathf.Clamp01(1f - (t - 0.8f) / 2.2f);
                    moving.localPosition = restPosition + Vector3.down * 0.12f * drop;
                }
                if (!Answered && t >= 0.6f) Answer();
                yield return null;
            }
            if (moving != null) moving.localPosition = restPosition;
            Running = false;
        }

        /// <summary>A hider of this room, alive, answers the flush once.</summary>
        private void Answer()
        {
            Answered = true;
            if (string.IsNullOrEmpty(answerLine)) return;
            foreach (CivilianBrain brain in FindObjectsByType<CivilianBrain>(FindObjectsSortMode.None))
            {
                if (!brain.Hides || !Room.Same(brain.transform.position, transform.position)) continue;
                var health = brain.GetComponent<GlorifiedBody.Core.Health>();
                if (health != null && health.IsDead) continue;
                Bark.SayForced(brain.gameObject, answerLine, 2f);
                return;
            }
        }

        private void StartFaucet(Transform who)
        {
            Running = true;
            her = who;
            if (shown != null) shown.SetActive(true);
            loop = Sfx.Loop(RunKey, gameObject, 0.5f);
            if (loop != null) { loop.rolloffMode = AudioRolloffMode.Linear; loop.maxDistance = AmbientLoop.Reach; } // it fades out, so it never sounds far away (round 399)
        }

        private void StopFaucet()
        {
            Running = false;
            her = null;
            if (shown != null) shown.SetActive(false);
            StopLoop();
        }

        private void StopLoop()
        {
            if (loop != null) Destroy(loop);
            loop = null;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (run != null) StopCoroutine(run);
            run = null;
            StopLoop();
            if (Running && kind == Kind.Faucet && shown != null) shown.SetActive(false); // no water without its sound
            if (stream != null) stream.SetActive(false);
            if (runLight != null) runLight.SetActive(false);
            if (steam != null) steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            Running = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Dings = 0;
    }
}
