using UnityEngine;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Destruction;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// Her comment on a pane of glass that never breaks (the outer windows, CANON rounds 483 to 486). The Interact key shows the
    /// line in the message box, as on a prop (Examinable): the writer's row Outer_Window before a crack, Outer_Window_Cracked
    /// after one (game/examine.csv; the editor call GlassPanes.Fit copies the rows in). No hint over it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GlassPaneComment : Interactable
    {
        [TextArea] public string comment = Examinable.DefaultComment;
        [Tooltip("After the first crack. Empty: the comment.")]
        [TextArea] public string crackedComment = "";
        [Tooltip("The words of the hint: \"look at the window\".")]
        public string thing = "the window";

        /// <summary>The times the key showed a comment here (the tests).</summary>
        public int Shows { get; private set; }

        private GlassPane pane;

        private Transform her;
        private float nextFollow;

        private void Awake() => pane = GetComponent<GlassPane>();

        // A window can be long (the Dining Hall: 14 m) and high: the point of the key follows her along the glass, ten times a second.
        private void Update()
        {
            if (point == null || pane == null || Time.time < nextFollow) return;
            nextFollow = Time.time + 0.1f;
            if (her == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p == null) return;
                her = p.transform;
            }
            Vector3 chest = her.position + Vector3.up * 1.2f;
            Vector3 near = pane.Nearest(chest);
            Vector3 toHer = chest - near;
            toHer.y = 0f;
            point.position = near + (toHer.sqrMagnitude > 0.0001f ? toHer.normalized * Mathf.Min(0.3f, toHer.magnitude) : Vector3.zero);
        }

        public bool ShowsCracked => pane != null && pane.Cracks > 0 && !string.IsNullOrEmpty(crackedComment);

        public override int Priority => 0;
        public override bool ShowsHint => false;
        public override bool Available => base.Available && (pane == null || !pane.IsBroken);
        public override string Hint => "look at " + thing;
        public override InteractKind KindFor(Interactor who) => InteractKind.Message;
        public override string TextFor(Interactor who) => ShowsCracked ? crackedComment : comment;

        public override string Shown(Interactor who)
        {
            Shows++;
            RunTelemetry.Event("examine", name);
            return (ShowsCracked ? "examined_cracked:" : "examined:") + name;
        }

        public override string Confirm(Interactor who) => "examined:" + name;
    }
}
