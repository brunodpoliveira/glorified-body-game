using UnityEngine;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// The fuse room (DEMO_PLAN §10.5c item 7, CANON rounds 186 and 188; the room and the breaker puzzle PROPOSED by the game agent):
    /// the fuse powers the electric lock of the room's own door. The door stands open; when she takes the fuse the lock loses power
    /// and the door shuts on her (takenFlag). The breaker panel (a FlagSwitch that raises powerFlag) gives the lock power again from
    /// another line, and the door opens. She keeps the fuse: it opens the door of the room with a statue copy (a LockedDoor whose
    /// key is the fuse).
    /// </summary>
    public sealed class FuseLock : MonoBehaviour
    {
        public LockedDoor door;
        public string fuseItemId = "fuse";
        public string takenFlag = "fuse_taken", powerFlag = "fuse_room_power";

        public bool Shut { get; private set; }
        private ItemInventory inventory;

        private void Start()
        {
            if (door == null) return;
            if (StoryFlags.Has(takenFlag) && !StoryFlags.Has(powerFlag)) { door.Close(true); Shut = true; }
            else door.Open(true);
        }

        private void Update()
        {
            if (door == null) return;
            if (!Shut && !StoryFlags.Has(takenFlag))
            {
                if (inventory == null) { GameObject p = GameObject.FindWithTag("Player"); inventory = p != null ? p.GetComponentInChildren<ItemInventory>() : null; }
                if (inventory != null && inventory.Has(fuseItemId))
                {
                    StoryFlags.Raise(takenFlag);
                    door.Close(false);
                    Shut = true;
                    GlorifiedBody.Audio.Sfx.Play(GlorifiedBody.Audio.Sfx.DoorLockHeavy, door.transform.position + Vector3.up * 1.2f, 1f);
                    RunTelemetry.Event("fuse_lock", "shut");
                }
            }
            else if (Shut && StoryFlags.Has(powerFlag))
            {
                Shut = false;
                door.Open(false);
                RunTelemetry.Event("fuse_lock", "power back");
            }
        }
    }
}
