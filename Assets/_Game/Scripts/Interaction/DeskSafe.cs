using UnityEngine;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// The desk safe of the chief in E3 (DEMO_PLAN §5.2b; CANON, rounds 766 to 770). Its keypad is nine round brass keys,
    /// three by three, each with its digit (round 783: no digit plate): 1 2 3 on the top row, 7 8 9 on the bottom row. The code has four digits (7349). A wrong code gives a dull buzz and nothing else: no
    /// lockout, no damage. The right code raises openFlag: the door of the safe goes and the things in it show (FlagGate).
    /// The Interact key opens the keypad (SafeKeypadUI).
    /// </summary>
    public sealed class DeskSafe : Interactable
    {
        public string code = "7349";
        public string openFlag = "";
        [TextArea] public string openText = "The safe is open.";
        public string hint = "use the safe";

        /// <summary>The codes entered here, right or wrong (the tests).</summary>
        public int Tries { get; private set; }
        public bool IsOpen => !string.IsNullOrEmpty(openFlag) && StoryFlags.Has(openFlag);

        public override string Hint => hint;
        public override bool Available => base.Available && !IsOpen; // open: the key reaches the things inside
        public override InteractKind KindFor(Interactor who) => IsOpen ? InteractKind.Message : InteractKind.Act;
        public override string TextFor(Interactor who) => IsOpen ? openText : "";

        public override string Confirm(Interactor who)
        {
            if (IsOpen) return "safe_open:" + name;
            return GlorifiedBody.UI.SafeKeypadUI.Open(this) ? "safe_keypad:" + name : "safe_keypad_failed:" + name;
        }

        /// <summary>A code from the keypad. True when it is the code: the safe opens.</summary>
        public bool TryCode(string digits)
        {
            Tries++;
            bool right = digits == code;
            RunTelemetry.Event("safe_code", right ? "open" : "wrong");
            if (right && !string.IsNullOrEmpty(openFlag)) StoryFlags.Raise(openFlag);
            GlorifiedBody.Audio.Sfx.Ui(right ? GlorifiedBody.Audio.Sfx.UiConfirm : GlorifiedBody.Audio.Sfx.Refuse, right ? 0.8f : 0.6f); // the dull buzz
            return right;
        }
    }
}
