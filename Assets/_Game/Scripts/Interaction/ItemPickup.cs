using UnityEngine;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// An item lying in the room (a log, a key, a pill). The Interact key on it asks "Take it?"; a yes puts it in
    /// the inventory and removes it from the room (a log opens for reading at once). A grabbable that finds no
    /// free slot stays. The pickup is drawn unlit so it stands out of the room light (Bruno, 2026-10-22, after
    /// Resident Evil 4).
    /// A paper log (a log with a page that shows its words, Act1Logs) is different (Bruno, round 553): no question, the press saves it
    /// and the interactor shows the closeup of the page, then the text. The page stays where it is (PageReread), for a second read.
    /// </summary>
    public sealed class ItemPickup : Interactable
    {
        public ItemDefinition item;
        [Tooltip("A log: the words on its paper (a TextMeshPro) for the closeup. Empty = the first TextMeshPro under the pickup. A log with none has no closeup.")]
        public Transform page;

        public override bool Available => base.Available && item != null && !Taken;

        /// <summary>She took it, or a load removed it: the saves count it as taken, even while it is still in the room.</summary>
        public bool Taken { get; private set; }

        /// <summary>A load removes a taken item (SaveSystem: this, then the object goes). A paper log leaves its page in the room.</summary>
        public void MarkTaken()
        {
            if (!Taken && IsPaperLog && gameObject.activeInHierarchy) PageReread.Leave(this);
            Taken = true;
        }

        private bool pageSearched;
        private Transform foundPage;

        /// <summary>The words on the paper of a log, or null (no log, or no page).</summary>
        public Transform Page
        {
            get
            {
                if (page != null) return page;
                if (!pageSearched)
                {
                    pageSearched = true;
                    TMPro.TextMeshPro words = item != null && item.kind == ItemKind.Log ? GetComponentInChildren<TMPro.TextMeshPro>() : null;
                    foundPage = words != null ? words.transform : null;
                }
                return foundPage;
            }
        }

        /// <summary>A log with a page that shows its words: no question, a closeup, and the page stays in the room.</summary>
        public bool IsPaperLog => item != null && item.kind == ItemKind.Log && Page != null;

        public string Name => item == null ? "it"
            : ItemDefinition.Spoken(item.ShownName).StartsWith("the ") ? ItemDefinition.Spoken(item.ShownName) // "THE WARD SISTER'S CARD"
            : "the " + ItemDefinition.Spoken(item.ShownName);

        public override string Hint => (IsPaperLog ? "read " : "take ") + Name;

        public override ItemDefinition Gives => item;

        public override InteractKind KindFor(Interactor who) => IsPaperLog ? InteractKind.Act : InteractKind.Ask;

        public override string TextFor(Interactor who) => IsPaperLog ? "" : $"Take {Name}?";

        /// <summary>
        /// A pickup made in play (a scripted beat, the tutorial): a box with a trigger, the item's colour unlit, the
        /// pickup range of the room builders (ItemAssets.Pickup makes the same in the editor).
        /// </summary>
        public static ItemPickup Spawn(ItemDefinition item, string name, Vector3 position, Vector3 scale, Quaternion rotation)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetPositionAndRotation(position, rotation);
            obj.transform.localScale = scale;
            obj.GetComponent<Collider>().isTrigger = true;
            Renderer renderer = obj.GetComponent<Renderer>();
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
            {
                var material = new Material(unlit);
                material.SetColor("_BaseColor", item != null ? item.colour : Color.white);
                renderer.sharedMaterial = material;
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ItemPickup pickup = obj.AddComponent<ItemPickup>();
            pickup.item = item;
            pickup.range = 1.6f;
            return pickup;
        }

        public override string Confirm(Interactor who)
        {
            ItemInventory inventory = who != null ? who.Inventory : null;
            if (inventory == null || !inventory.TryAdd(item)) return "full:" + item.itemId;
            if (IsPaperLog && gameObject.activeInHierarchy) PageReread.Leave(this); // the paper stays on the wall
            Taken = true;
            gameObject.SetActive(false);
            Destroy(gameObject);
            return "taken:" + item.itemId;
        }
    }
}
