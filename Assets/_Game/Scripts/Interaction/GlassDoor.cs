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
    /// The locked glass door of the booth in H4. Its electric lock releases on the fire alarm (openFlag, §3.5 item 3): the leaf
    /// slides into the wall. The Interact key on the shut door shows its sign.
    /// Nothing breaks it (2026-12-05, Bruno: "remove the glass break solution"; "every room teaches one power: warspite, erebus,
    /// then orzabal. as it is the theater control room can be passed without using erebus power"). The Theater teaches mk_erebus:
    /// fire on the nurse, or on the drapes of the surgery table, rings the alarm. Before, two blasts of mk_warspite or the gurney
    /// thrown with mk_orzabal broke the glass. Awake makes the pane Invincible (it cracks at a hit and holds, as the other glass of
    /// the Hold) and takes the door off the lock, so a scene built before this change needs no rebuild. A save with the old
    /// broken flag still loads the door broken.
    /// </summary>
    public sealed class GlassDoor : Interactable
    {
        public const int BlastsToBreak = 2; // the old rule, for the old destructible pane of a saved scene (GlassPanes.BoothDoor)

        public Transform leaf;
        public Vector3 openOffset = new Vector3(-1.2f, 0f, 0f);
        public string openFlag = "hold_h4_alarm";
        public string brokenFlag = "hold_h4_glass_broken";
        public GameObject shards;
        public string lockedText = "LOCKED FROM INSIDE. IN A FIRE ALARM THIS DOOR RELEASES.";

        public int Blasts => pane != null ? pane.Blasts : 0;
        public bool IsOpen { get; private set; }
        public bool IsBroken { get; private set; }

        private Vector3 shut;
        private GlassPane pane;

        public override bool Available => base.Available && !IsOpen && !IsBroken;
        public override string Hint => "try the door";
        public override InteractKind KindFor(Interactor who) => InteractKind.Message;
        public override string TextFor(Interactor who) => lockedText;
        public override string Confirm(Interactor who) => "locked:" + name;

        private void Awake()
        {
            if (leaf != null) shut = leaf.position;
            pane = leaf != null ? leaf.GetComponent<GlassPane>() : GetComponent<GlassPane>();
            if (pane != null && !pane.IsInvincible) pane.Configure(GlassPane.Kind.Invincible, pane.MaxHealth, 0, pane.MaxCracks, GlassPane.DefaultCrackSize, null);
            foreach (LockOnTargetable target in GetComponents<LockOnTargetable>()) target.enabled = false; // no lock on a door that never breaks
            if (shards != null) shards.SetActive(false);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            StoryFlags.OnChanged += OnFlag;
            if (pane != null) pane.Broken += OnPaneBroken;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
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

        /// <summary>The glass falls out of the frame: only a save with the old broken flag (before 2026-12-05) loads it so.</summary>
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
