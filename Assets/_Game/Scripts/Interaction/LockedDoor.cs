using System.Collections;
using UnityEngine;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// A door that needs a key (Bruno, 2026-10-22: "a test key to open a locked door"). Without the key the
    /// Interact key shows "It is locked."; with it the game asks "Use the test key?", and a yes slides the leaf
    /// aside and clears the way. The key stays in the inventory (a key item takes no slot).
    /// The site code (DEMO_PLAN §10.2, the code rotation): once rotatedFlag is up, the card is refused ("CODE ROTATED.
    /// SEE SECURITY.", two bleats) until a terminal (CodeTerminal) raises enrolledFlag. The reader beside the door is red
    /// until then, and green after. The codes rotate at a story flag or after the card opens some doors (CodeRotation), or
    /// at the first try at the door of the way on (rotatesOnTry). At the first refusal she can say a line (rotatedLine).
    /// </summary>
    public sealed class LockedDoor : Interactable
    {
        public string keyItemId = "test_key";
        public string keyName = "the test key";
        [Tooltip("Raised when it opens (the Hold: the close-up of the drop shows from then on). Empty: none.")]
        public string openedFlag = "";
        [Tooltip("The leaf that slides: its collider goes when the door opens.")]
        public Transform leaf;
        public Vector3 openOffset = new Vector3(-1.25f, 0f, 0f);
        [Min(0.05f)] public float openSeconds = 0.8f;

        [Header("The site code")]
        [Tooltip("When this flag is up, the card works only after a terminal enrols it. Empty: no code.")]
        public string rotatedFlag = "";
        [Tooltip("The flag the terminal raises when the card is enrolled.")]
        public string enrolledFlag = "";
        [Tooltip("The reader beside the door: red until the card works here, green after.")]
        public Renderer reader;
        [Tooltip("The way on: a try with the card before the codes rotate rotates them at once (2026-11-08: the puzzle " +
                 "cannot be passed by going there first).")]
        public bool rotatesOnTry;
        [Tooltip("Her line at the first refusal of the card (Bruno, 2026-11-16: the PA says nothing; she says the code rotated). Empty: none.")]
        [TextArea] public string rotatedLine = "";
        [Tooltip("Raised when she says it: one time in the game, at any door that shares the flag.")]
        public string rotatedLineFlag = "";
        [Tooltip("The focus goes to the highest priority in reach (Interactable.Priority). 2: a card reader on the wall beats the gurney " +
                 "and the signs near the door (Bruno, 2026-12-04: the airlock's reader).")]
        public int priority = 1;

        public const string RotatedText = "CODE ROTATED. SEE SECURITY.";
        public static readonly Color ReaderRed = new Color(0.9f, 0.1f, 0.1f), ReaderGreen = new Color(0.15f, 0.85f, 0.25f);

        public bool IsOpen { get; private set; }

        /// <summary>The codes rotated and the card is not enrolled yet: the reader refuses it.</summary>
        public bool CodeBlocked => !string.IsNullOrEmpty(rotatedFlag) && StoryFlags.Has(rotatedFlag)
                                   && (string.IsNullOrEmpty(enrolledFlag) || !StoryFlags.Has(enrolledFlag));

        /// <summary>The reader shows green: the card works here now.</summary>
        public bool ReaderGreenNow => IsOpen || (!string.IsNullOrEmpty(enrolledFlag) && StoryFlags.Has(enrolledFlag));

        private bool? shownGreen;
        private MaterialPropertyBlock block;

        public override bool Available => base.Available && !IsOpen;

        public override int Priority => priority;

        public override string Hint => "open the door";

        public override InteractKind KindFor(Interactor who) => HasKey(who) && !CodeBlocked ? InteractKind.Ask : InteractKind.Message;

        public override string TextFor(Interactor who) => !HasKey(who) ? $"It is locked. It needs {keyName}." : CodeBlocked ? RotatedText : $"Use {keyName}?";

        public override void BeforeKey(Interactor who)
        {
            if (!rotatesOnTry || IsOpen || !HasKey(who) || string.IsNullOrEmpty(rotatedFlag) || StoryFlags.Has(rotatedFlag)) return;
            GlorifiedBody.Story.CodeRotation.RotateNow(keyItemId, rotatedFlag);
        }

        public override string Shown(Interactor who)
        {
            if (!HasKey(who) || !CodeBlocked) return null;
            StartCoroutine(Bleats());
            RunTelemetry.Event("door_code_rotated", name);
            if (!string.IsNullOrEmpty(rotatedLine) && (string.IsNullOrEmpty(rotatedLineFlag) || !StoryFlags.Has(rotatedLineFlag)))
            {
                if (!string.IsNullOrEmpty(rotatedLineFlag)) StoryFlags.Raise(rotatedLineFlag);
                GlorifiedBody.Audio.Voice.Say(who.gameObject, "lucy.codes_rotated", rotatedLine, GlorifiedBody.Audio.VoiceMode.World, 2.4f);
            }
            return "rotated:" + name;
        }

        public override string Confirm(Interactor who)
        {
            if (!HasKey(who)) return "locked:" + name;
            if (CodeBlocked) return "rotated:" + name;
            Open();
            return "opened:" + name;
        }

        private bool HasKey(Interactor who) => who != null && who.Inventory != null && who.Inventory.Has(keyItemId);

        /// <summary>Opens the door now (the key path, and tests). Instant: no slide (a load of a save).</summary>
        public void Open(bool instant = false)
        {
            if (IsOpen) return;
            IsOpen = true;
            if (leaf != null)
            {
                foreach (Collider c in leaf.GetComponentsInChildren<Collider>()) c.enabled = false;
                if (instant) leaf.position += openOffset;
                else StartCoroutine(Slide());
            }
            RunTelemetry.Event("door_opened", name);
            if (!string.IsNullOrEmpty(openedFlag)) StoryFlags.Raise(openedFlag);
            if (!instant) GlorifiedBody.Audio.Sfx.Play(GlorifiedBody.Audio.Sfx.DoorOpen, transform.position + Vector3.up * 1.2f, 0.9f);
        }

        /// <summary>The leaf back in the doorway, locked again (the fuse room, FuseLock: its lock loses power).</summary>
        public void Close(bool instant = false)
        {
            if (!IsOpen) return;
            IsOpen = false;
            StopAllCoroutines();
            if (leaf != null)
            {
                leaf.position -= openOffset;
                foreach (Collider c in leaf.GetComponentsInChildren<Collider>()) c.enabled = true;
            }
            RunTelemetry.Event("door_closed", name);
            if (!instant) GlorifiedBody.Audio.Sfx.Play(GlorifiedBody.Audio.Sfx.DoorClose, transform.position + Vector3.up * 1.2f, 0.9f);
        }

        private void Update()
        {
            // The reader beside the door: red until the card works here (a coded door: until a terminal enrols it), then green.
            if (reader == null) return;
            bool green = ReaderGreenNow;
            if (shownGreen == green) return;
            shownGreen = green;
            block ??= new MaterialPropertyBlock();
            reader.GetPropertyBlock(block);
            block.SetColor("_BaseColor", green ? ReaderGreen : ReaderRed);
            reader.SetPropertyBlock(block);
        }

        /// <summary>The two bleats of a refused card.</summary>
        private IEnumerator Bleats()
        {
            Vector3 at = reader != null ? reader.transform.position : transform.position + Vector3.up * 1.2f;
            GlorifiedBody.Audio.Sfx.Play(GlorifiedBody.Audio.Sfx.Refuse, at, 0.8f);
            yield return new WaitForSecondsRealtime(0.22f);
            GlorifiedBody.Audio.Sfx.Play(GlorifiedBody.Audio.Sfx.Refuse, at, 0.8f);
        }

        private IEnumerator Slide()
        {
            Vector3 from = leaf.position, to = leaf.position + openOffset;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / openSeconds;
                leaf.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
        }
    }
}
