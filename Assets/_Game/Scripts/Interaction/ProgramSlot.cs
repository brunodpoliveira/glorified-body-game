using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// A machine that runs only with its program (the induction chair of W8, rounds 569 and 570; DEMO_PLAN §10.5d): with no disc the
    /// Interact key shows the dead screen (deadText). With the disc in her inventory it asks, and a yes puts the disc in the machine: the
    /// inventory loses it, loadedFlag goes up (the machine wakes, its scan shows), and the disc stays in the machine for good, so it cannot
    /// be lost. A save keeps the flag, and a load keeps the machine awake.
    /// </summary>
    public sealed class ProgramSlot : Interactable
    {
        public string itemId = "program_disc";
        public string itemName = "the program disc";
        public string loadedFlag = "w8_disc_in";
        [TextArea] public string deadText = "NO PROGRAM.";
        [TextArea] public string runningText = "SESSION READY.";
        public string thing = "the chair";

        public bool Loaded => StoryFlags.Has(loadedFlag);

        private static bool HasDisc(Interactor who, string id) => who != null && who.Inventory != null && who.Inventory.Has(id);

        public override string Hint => Loaded ? "look at " + thing : "use " + thing;

        public override InteractKind KindFor(Interactor who) => !Loaded && HasDisc(who, itemId) ? InteractKind.Ask : InteractKind.Message;

        public override string TextFor(Interactor who) => Loaded ? runningText : HasDisc(who, itemId) ? $"Put {itemName} in {thing}?" : deadText;

        public override string Confirm(Interactor who)
        {
            if (Loaded) return "running:" + name;
            if (!HasDisc(who, itemId)) return "dead:" + name;
            ItemDefinition disc = ItemDefinition.Find(itemId);
            if (disc != null) who.Inventory.Remove(disc);
            StoryFlags.Raise(loadedFlag);
            Sfx.Play(Sfx.SwitchLever, transform.position + Vector3.up, 0.8f);
            RunTelemetry.Event("program_loaded", name);
            return "loaded:" + name;
        }
    }
}
