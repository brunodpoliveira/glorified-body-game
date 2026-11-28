using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Destruction;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// The locked glass door of the booth in H4 (round 118, CANON: "either set her on fire to activate the fire alarm and
    /// open the door, or use warspite to break it down"; DEMO_PLAN §10.6: the first blast cracks it, the second breaks
    /// it). A lock target that does not lift (heavy, not a prop, as the box wall of G17). Its electric lock releases on
    /// the fire alarm (openFlag, §3.5 item 3): the leaf slides into the wall. The flags keep both outcomes in the saves.
    /// The Interact key on the shut door shows its sign. The glass is a destructible GlassPane (rounds 491 and 492: every pane is
    /// built on the window helper): the pane shows a crack at each hit and breaks on the second direct blast; this door follows
    /// its break.
    /// </summary>
    public sealed class GlassDoor : Interactable
    {
        public const int BlastsToBreak = 2;

        public Transform leaf;
        public Vector3 openOffset = new Vector3(-1.2f, 0f, 0f);
        public string openFlag = "hold_h4_alarm";
        public string brokenFlag = "hold_h4_glass_broken";
        public GameObject shards;
        public string lockedText = "LOCKED FROM INSIDE. IN A FIRE ALARM THIS DOOR RELEASES.";

        public int Blasts => pane != null ? pane.Blasts : blasts;
        public bool IsOpen { get; private set; }
        public bool IsBroken { get; private set; }

        private Vector3 shut;
        private GlassPane pane;
        private int blasts;

        public override bool Available => base.Available && !IsOpen && !IsBroken;
        public override string Hint => "try the door";
        public override InteractKind KindFor(Interactor who) => InteractKind.Message;
        public override string TextFor(Interactor who) => lockedText;
        public override string Confirm(Interactor who) => "locked:" + name;

        private void Awake()
        {
            if (leaf != null) shut = leaf.position;
            pane = leaf != null ? leaf.GetComponent<GlassPane>() : GetComponent<GlassPane>();
            if (shards != null) shards.SetActive(false);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            HitEventBus.OnHit += OnHit;
            StoryFlags.OnChanged += OnFlag;
            if (pane != null) pane.Broken += OnPaneBroken;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            HitEventBus.OnHit -= OnHit;
            StoryFlags.OnChanged -= OnFlag;
            if (pane != null) pane.Broken -= OnPaneBroken;
        }

        private void Start()
        {
            if (StoryFlags.Has(brokenFlag)) Shatter(quiet: true);
            else if (StoryFlags.Has(openFlag)) Open(quiet: true);
        }

        private void OnFlag(string flag)
        {
            if (!IsOpen && !IsBroken && StoryFlags.Has(openFlag)) Open(quiet: false);
        }

        private void OnPaneBroken(GlassPane broken) => Shatter(quiet: false);

        private void OnHit(HitInfo hit)
        {
            if (hit == null || IsOpen || IsBroken || hit.Victim == null) return;
            if (hit.Victim != gameObject && (leaf == null || hit.Victim != leaf.gameObject)) return;
            if (hit.DamageType != DamageType.PsychicBlast) return;
            // The pane counts the blasts, cracks at the hit and breaks on the second (OnPaneBroken). A door with no pane: the count here.
            if (pane != null) { RunTelemetry.Event("glass_blast", $"{name}:{pane.Blasts}"); return; }
            blasts++;
            RunTelemetry.Event("glass_blast", $"{name}:{blasts}");
            if (blasts >= BlastsToBreak) Shatter(quiet: false);
            else Sfx.Play(Sfx.GlassCrack, transform.position + Vector3.up * 1.2f, 0.9f); // the crack
        }

        // A thing thrown at it breaks it at once (Bruno, 2026-11-15: "the gurney can be used to smash the door"): any thing she
        // throws with mk_orzabal that flies within ThrowReach of the leaf. Checked ten times a second.
        public const float ThrowReach = 0.8f;
        private float nextThrowCheck;

        private void Update()
        {
            if (IsOpen || IsBroken || Time.time < nextThrowCheck) return;
            nextThrowCheck = Time.time + 0.1f;
            Vector3 middle = leaf != null ? leaf.position : transform.position;
            foreach (TelekinesisLift lift in FindObjectsByType<TelekinesisLift>(FindObjectsSortMode.None))
            {
                if (lift == null || !lift.Launched) continue;
                Collider c = lift.GetComponentInChildren<Collider>();
                Vector3 near = c != null ? c.ClosestPoint(middle) : lift.transform.position;
                if (Vector3.Distance(near, middle) > ThrowReach + 0.6f) continue; // the leaf is about 1 m wide: its middle to an edge
                RunTelemetry.Event("glass_thrown", $"{name}:{lift.name}");
                Shatter(quiet: false);
                return;
            }
        }

        /// <summary>The fire alarm releases the lock: the leaf slides into the wall.</summary>
        public void Open(bool quiet)
        {
            if (IsOpen || IsBroken) return;
            IsOpen = true;
            if (leaf != null) leaf.position = shut + openOffset;
            Clear();
            if (!quiet) Sfx.Play(Sfx.GlassDoorOpen, transform.position + Vector3.up * 1.2f, 0.9f);
            RunTelemetry.Event("glass_open", name);
        }

        /// <summary>The second blast (or a throw): the glass falls out of the frame. The pane's break plays the glass break.</summary>
        public void Shatter(bool quiet)
        {
            if (IsBroken) return;
            IsBroken = true;
            if (pane != null && !pane.IsBroken) pane.Break(pane.transform.position, Vector3.zero, quiet);
            if (leaf != null) leaf.gameObject.SetActive(false);
            if (shards != null) shards.SetActive(true);
            Clear();
            StoryFlags.Raise(brokenFlag);
            if (!quiet && pane == null) Sfx.Play(Sfx.GlassDoorClose, transform.position + Vector3.up * 1.2f, 1f); // the glass
            RunTelemetry.Event("glass_broken", name);
        }

        /// <summary>No collider, no carve, no lock target: the way is open.</summary>
        private void Clear()
        {
            foreach (Collider c in GetComponents<Collider>()) c.enabled = false;
            if (leaf != null) foreach (Collider c in leaf.GetComponentsInChildren<Collider>()) c.enabled = false;
            UnityEngine.AI.NavMeshObstacle carve = GetComponent<UnityEngine.AI.NavMeshObstacle>();
            if (carve != null) carve.enabled = false;
            LockOnTargetable target = GetComponent<LockOnTargetable>();
            if (target != null) target.SetSelectable(false);
        }
    }
}
