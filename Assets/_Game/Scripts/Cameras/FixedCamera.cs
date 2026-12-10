using UnityEngine;

namespace GlorifiedBody.Cameras
{
    /// <summary>
    /// One fixed camera of a room: a pose marker (this transform) and a field of view. The director copies the
    /// pose onto Camera.main when a CameraZone that points here becomes active. A camera may follow the player
    /// with its yaw inside a small cone, as some pre-rendered games pan their plates.
    /// </summary>
    public sealed class FixedCamera : MonoBehaviour
    {
        /// <summary>
        /// The near clip plane of the game camera, in metres (Bruno, round 302: "Yes, to 0.1 m"; it was 0.3 m). A wall nearer to the
        /// lens than this is cut away and the room behind it shows. The director sets it on the camera it drives; the scene builders
        /// set it on the camera they make (MenuLoopSetup.EnsureCamera); the sight check uses it (Rooms.RoomSight.NearClip).
        /// </summary>
        public const float NearClip = 0.1f;

        public string cameraName = "camera";
        [Min(1f)] public float fieldOfView = 50f;
        [Tooltip("Turn toward the player, but only up to followMaxYaw degrees from the base rotation.")]
        public bool followPlayerYaw;
        [Min(0f)] public float followMaxYaw = 20f;
        [Min(0f)] public float followSpeed = 60f;
        [Tooltip("The sun's shadow distance while this camera is on, in metres (0 = the pipeline's own). An exterior camera sets what it sees, so the shadow map is sharp there.")]
        [Min(0f)] public float shadowDistance;
        [Tooltip("Off while she fights or is hunted (round 399: the low cameras of G5). The zone under it takes over.")]
        public bool notInCombat;
        [Tooltip("Off for good once this story flag is up (round 673: the close-up of the hybrid on the ice of W16 is off from her wake). Empty: never.")]
        public string offAfterFlag = "";
        [Tooltip("The rooms this camera can see (Rooms.RoomSight, the builder fills it). Empty: the room cull draws her room and the rooms next door.")]
        public string[] sees = new string[0];

        /// <summary>
        /// Off now: a notInCombat camera in combat (round 399), or a camera whose offAfterFlag is up, for good (round 673: notInCombat alone
        /// gives the camera back when the fight ends). The zone under it takes over.
        /// </summary>
        public bool IsOff => (notInCombat && GlorifiedBody.UI.CombatState.Now) || (!string.IsNullOrEmpty(offAfterFlag) && GlorifiedBody.Saving.StoryFlags.Has(offAfterFlag));

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, 0.3f);
            Gizmos.DrawRay(transform.position, transform.forward * 2f);
        }
    }
}
