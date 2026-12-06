using UnityEngine;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// A security terminal that enrols a card after the site codes rotate (DEMO_PLAN §10.2, the code rotation, Bruno's
    /// puzzle; CANON round 52: "the details stand as written"). Without the card it says PRESENT CARD. With the card, after
    /// the rotation, the Interact key opens the keypad (KeypadUI): one digit for each digit of the code (Bruno, 2026-11-08: 8675309). The right code raises enrolledFlag and the
    /// card door's reader turns green (LockedDoor). A wrong code costs nothing: CODE NOT RECOGNISED, try again at once
    /// (CANON round 40: no guard, no alarm, no lock). The words of the screens are PROPOSED.
    /// A door keypad (the W8 to W9 door, round 570: the code is in the scan movie of the chair) needs no card: cardItemId empty. Its own
    /// words: enterText, rightText, wrongText, and hint.
    /// </summary>
    public sealed class CodeTerminal : Interactable
    {
        public string cardItemId = "";
        public string code = "8675309";
        public string rotatedFlag = "";
        public string enrolledFlag = "";
        [Tooltip("A door keypad: the screen before a code (empty: ENTER SITE CODE.).")]
        public string enterText = "";
        [Tooltip("A door keypad: the screen after the right code (empty: CARD ENROLLED.).")]
        public string rightText = "";
        [Tooltip("A door keypad: the screen after a wrong code (empty: CODE NOT RECOGNISED. CARD NOT ENROLLED.).")]
        public string wrongText = "";
        [Tooltip("The hint of the key (empty: use the terminal).")]
        public string hint = "";

        public const string PresentText = "PRESENT CARD. ENTER SITE CODE.";
        public const string ValidText = "CARD VALID. NO ACTION REQUIRED.";
        public const string EnrolledText = "CARD ENROLLED.";
        public const string WrongText = "CODE NOT RECOGNISED. CARD NOT ENROLLED.";

        /// <summary>The codes entered here, right or wrong (the tests).</summary>
        public int Tries { get; private set; }

        public bool HasCard(Interactor who) => string.IsNullOrEmpty(cardItemId) || (who != null && who.Inventory != null && who.Inventory.Has(cardItemId));
        public string EnterText => string.IsNullOrEmpty(enterText) ? "ENTER SITE CODE." : enterText;
        public string RightText => string.IsNullOrEmpty(rightText) ? EnrolledText : rightText;
        public string WrongCodeText => string.IsNullOrEmpty(wrongText) ? WrongText : wrongText;
        public bool Rotated => string.IsNullOrEmpty(rotatedFlag) || StoryFlags.Has(rotatedFlag);
        public bool Enrolled => !string.IsNullOrEmpty(enrolledFlag) && StoryFlags.Has(enrolledFlag);

        public override string Hint => string.IsNullOrEmpty(hint) ? "use the terminal" : hint;

        public override InteractKind KindFor(Interactor who) => HasCard(who) && Rotated && !Enrolled ? InteractKind.Act : InteractKind.Message;

        public override string TextFor(Interactor who) => !HasCard(who) ? PresentText : Enrolled ? RightText : !Rotated ? ValidText : EnterText;

        public override string Confirm(Interactor who)
        {
            if (KindFor(who) != InteractKind.Act) return "terminal:" + name;
            return GlorifiedBody.UI.KeypadUI.Open(this) ? "keypad:" + name : "keypad_failed:" + name;
        }

        /// <summary>A code from the keypad. True when it is the code: the card is enrolled.</summary>
        public bool TryCode(string digits)
        {
            Tries++;
            bool right = digits == code;
            RunTelemetry.Event("terminal_code", right ? "enrolled" : "wrong");
            if (right && !string.IsNullOrEmpty(enrolledFlag)) StoryFlags.Raise(enrolledFlag);
            GlorifiedBody.Audio.Sfx.Ui(right ? GlorifiedBody.Audio.Sfx.UiConfirm : GlorifiedBody.Audio.Sfx.Refuse); // the world sound waits while the keypad is open
            return right;
        }
    }
}
