using UnityEngine;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// The page of a paper log after she took it (Bruno, round 553: a note on the wall is read, then saved like a note). The pickup goes
    /// as before (the saves, the map and the tests count it as taken); its paper stays where it was, on this object, and the Interact key
    /// on it shows the closeup and the text again. It asks nothing and adds nothing. Its focus priority is the lowest, so a door or an
    /// item next to the page still gets the key. A load makes it again from the scene's pickup (ItemPickup.MarkTaken).
    /// </summary>
    public sealed class PageReread : Interactable
    {
        public ItemDefinition item;
        /// <summary>The words on the paper (a TextMeshPro): the closeup frames them.</summary>
        public Transform page;

        public override int Priority => 0;

        public override bool Available => base.Available && item != null && page != null;

        public override ItemDefinition Gives => item;

        public string Name => item == null ? "it"
            : ItemDefinition.Spoken(item.ShownName).StartsWith("the ") ? ItemDefinition.Spoken(item.ShownName) : "the " + ItemDefinition.Spoken(item.ShownName);

        public override string Hint => "read " + Name;

        public override InteractKind KindFor(Interactor who) => InteractKind.Act;

        public override string TextFor(Interactor who) => "";

        public override string Confirm(Interactor who) => "reread:" + (item != null ? item.itemId : "none");

        /// <summary>Moves the look of the pickup (its children: the paper, the words) to a new PageReread in the same place.</summary>
        public static PageReread Leave(ItemPickup pickup)
        {
            Transform words = pickup.Page;
            if (words == null) return null;
            Transform from = pickup.transform;
            var kept = new GameObject(pickup.name + "_Page");
            kept.SetActive(false); // set up before it registers
            kept.transform.SetParent(from.parent, false);
            kept.transform.SetPositionAndRotation(from.position, from.rotation);
            kept.transform.localScale = from.localScale;
            while (from.childCount > 0) from.GetChild(0).SetParent(kept.transform, true);
            // A page that is the pickup's own mesh (no Look child): the same mesh on the new object.
            if (from.TryGetComponent(out MeshRenderer ownRenderer) && ownRenderer.enabled && from.TryGetComponent(out MeshFilter ownMesh) && ownMesh.sharedMesh != null)
            {
                kept.AddComponent<MeshFilter>().sharedMesh = ownMesh.sharedMesh;
                MeshRenderer copy = kept.AddComponent<MeshRenderer>();
                copy.sharedMaterials = ownRenderer.sharedMaterials;
                copy.shadowCastingMode = ownRenderer.shadowCastingMode;
            }
            PageReread read = kept.AddComponent<PageReread>();
            read.item = pickup.item;
            read.page = words == from ? kept.transform : words; // a page that was the pickup itself: its mesh copy
            read.range = pickup.range;
            read.needsSight = pickup.needsSight;
            read.point = pickup.point != null && pickup.point.IsChildOf(kept.transform) ? pickup.point : null;
            if (read.point == null && pickup.point != null)
            {
                var p = new GameObject("Point").transform;
                p.SetParent(kept.transform, false);
                p.position = pickup.point.position;
                read.point = p;
            }
            kept.SetActive(true);
            return read;
        }
    }
}
