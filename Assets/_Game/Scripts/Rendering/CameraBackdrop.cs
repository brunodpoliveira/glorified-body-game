using GlorifiedBody.Rooms;
using UnityEngine;

namespace GlorifiedBody.Rendering
{
    /// <summary>
    /// A view behind a glass that has no real floor on the map (round 399, G9b: the hall of the supercomputers stands over the next room).
    /// The backdrop is on only while the main camera stands in this room, as the mirror of W4 (MirrorDouble). On the room's root.
    /// </summary>
    public sealed class CameraBackdrop : MonoBehaviour
    {
        public GameObject backdrop;

        private Room room;

        public bool Showing => backdrop != null && backdrop.activeSelf;

        private void Awake() => room = GetComponentInParent<Room>(true);

        private void LateUpdate()
        {
            if (backdrop == null || room == null) return;
            Camera view = Camera.main;
            bool want = view != null && room.Contains(view.transform.position, 0.2f);
            if (backdrop.activeSelf != want) backdrop.SetActive(want);
        }
    }
}
