using UnityEngine;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// The palm reader of the tower lift T1 (DEMO_PLAN §5.2b, round 766: "a body can be a key"). It knows one person: the
    /// executive of the private room P4. When he is within reach of the reader, alive or dead, it raises its flag and the
    /// lift opens. She brings him on his bed with mk_orzabal (BedRider). The Interact key reads the panel. Before him the
    /// lamp is red, after him green. The words are PLACEHOLDER.
    /// </summary>
    public sealed class PalmReader : Interactable
    {
        [Tooltip("The flag it raises when it reads the palm.")]
        public string flag = "";
        [Tooltip("The name of the figure whose palm it knows (the figure takes the name of its marker).")]
        public string personName = "";
        [Min(0.5f)] public float reach = 1.8f;
        public GameObject redLamp, greenLamp;
        [TextArea] public string redText = "A palm reader. The light is red. NO MATCH. It wants the hand of someone on its list.";
        [TextArea] public string greenText = "The light is green. EXECUTIVE ACCESS.";

        public const float CheckGap = 0.25f;

        public bool Open => !string.IsNullOrEmpty(flag) && StoryFlags.Has(flag);
        /// <summary>The palms it read (the tests).</summary>
        public int Reads { get; private set; }

        private Transform person, hips;
        private float nextCheck;
        private bool shown;

        public override string Hint => "read the panel";
        public override InteractKind KindFor(Interactor who) => InteractKind.Message;
        public override string TextFor(Interactor who) => Open ? greenText : redText;
        public override string Confirm(Interactor who) => "palm_reader:" + name;

        private void Start() => Lamps();

        private void Update()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + CheckGap;
            if (Open) { if (!shown) Lamps(); return; }
            Transform at = Person();
            if (at == null) return;
            Vector3 d = at.position - Point;
            if (Mathf.Abs(d.y) > 2.2f) return;
            d.y = 0f;
            if (d.magnitude <= reach) Read();
        }

        /// <summary>The place of his body: the hips of a figure with a skeleton (a dead body lies away from its root), else its root.</summary>
        private Transform Person()
        {
            if (person == null)
            {
                if (string.IsNullOrEmpty(personName)) return null;
                GameObject obj = GameObject.Find(personName);
                if (obj == null || obj.GetComponentInChildren<Health>() == null) return null; // the marker still waits for its figure
                person = obj.transform;
                Animator animator = obj.GetComponentInChildren<Animator>();
                hips = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            }
            return hips != null ? hips : person;
        }

        /// <summary>The reader takes the palm: the flag goes up (the tests call it too).</summary>
        public void Read()
        {
            if (Open) return;
            Reads++;
            StoryFlags.Raise(flag);
            GlorifiedBody.Audio.Sfx.Play(GlorifiedBody.Audio.Sfx.UiConfirm, Point);
            RunTelemetry.Event("palm_read", name);
            Lamps();
        }

        private void Lamps()
        {
            bool open = Open;
            shown = open;
            if (redLamp != null) redLamp.SetActive(!open);
            if (greenLamp != null) greenLamp.SetActive(open);
        }
    }
}
