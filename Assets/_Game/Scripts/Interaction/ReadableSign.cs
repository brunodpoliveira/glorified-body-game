using UnityEngine;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// A sign or a page that she reads in place but does not keep (Bruno, round 553: "the halon warning should be clearly readable to
    /// the player that is paying attention, hence the closeup if interacted with; but not interesting enough to be re-read hence no
    /// collection"). Interact shows the closeup of the page, the next Interact the words as text, and the next one closes it. Nothing goes
    /// into the inventory, and it reads again on every Interact (the Interactor routes it, PageCloseup frames it). Its focus priority is
    /// the lowest, so a door or an item next to the sign still gets the key.
    /// </summary>
    public class ReadableSign : Interactable
    {
        [Tooltip("The name in the hint and on the reader, e.g. \"the halon warning\".")]
        public string title = "the sign";
        [TextArea(3, 12)] public string words = "";
        [Tooltip("The closeup target: a TextMeshPro, or a plain renderer (a \"Face\" quad with the words in its texture). Empty = the first TextMeshPro under the sign, else its first renderer. None = straight to the text.")]
        public Transform page;

        /// <summary>Never saved, gives nothing.</summary>
        public bool ReadOnly => true;

        public override int Priority => 0;

        public override ItemDefinition Gives => null;

        public override bool Available => base.Available && !string.IsNullOrEmpty(words);

        public override string Hint => "read " + title;

        /// <summary>The Interactor shows the closeup and the text. Without it (an older Interactor) the words show as a message.</summary>
        public override InteractKind KindFor(Interactor who) => InteractKind.Message;

        public override string TextFor(Interactor who) => words;

        public override float MessageTime => Mathf.Clamp(words != null ? words.Length * 0.06f : 2f, Interactor.MessageSeconds, 12f);

        public override string Confirm(Interactor who) => "read:" + name;

        /// <summary>The closeup target: the page field, else the first TextMeshPro under the sign, else its first renderer, else null.</summary>
        public Transform Page
        {
            get
            {
                if (page != null) return page;
                TMPro.TextMeshPro t = GetComponentInChildren<TMPro.TextMeshPro>();
                if (t != null) return t.transform;
                Renderer r = GetComponentInChildren<Renderer>();
                return r != null ? r.transform : null;
            }
        }

        private ItemDefinition asText;

        /// <summary>The words as a log for the reader only (never in the inventory).</summary>
        public ItemDefinition AsText
        {
            get
            {
                if (asText == null) asText = ScriptableObject.CreateInstance<ItemDefinition>();
                asText.itemId = "sign_" + name;
                asText.displayName = (title ?? "").ToUpperInvariant();
                asText.kind = ItemKind.Log;
                asText.logText = words ?? "";
                asText.readFlag = "";
                return asText;
            }
        }

        private void OnDestroy()
        {
            if (asText != null) Destroy(asText);
        }
    }
}
