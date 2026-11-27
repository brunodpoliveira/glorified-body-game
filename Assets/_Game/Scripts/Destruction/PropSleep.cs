using UnityEngine;

namespace GlorifiedBody.Destruction
{
    /// <summary>
    /// Props sleep sooner (round 477, Bruno: "props sleep sooner"). At a level start every free rigid body of a prop (not a character, not a
    /// ragdoll bone, not Lucy) takes the sleep energy of DebrisPiece.SleepEnergy (0.03; the project default is 0.005), so a prop that
    /// comes to rest stops costing physics a little sooner. RoomTracker calls it.
    /// </summary>
    public static class PropSleep
    {
        public static int Apply()
        {
            int n = 0;
            foreach (Rigidbody b in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (b == null || b.GetComponentInParent<Animator>(true) != null || b.GetComponent<Joint>() != null) continue;
                if (b.GetComponentInParent<GlorifiedBody.Player.TankController>(true) != null || b.CompareTag("Player")) continue;
                if (b.sleepThreshold < DebrisPiece.SleepEnergy) { b.sleepThreshold = DebrisPiece.SleepEnergy; n++; }
            }
            return n;
        }
    }
}
