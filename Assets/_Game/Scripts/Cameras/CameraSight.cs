using UnityEngine;

namespace GlorifiedBody.Cameras
{
    /// <summary>
    /// What one fixed camera sees, baked (Bruno, round 449: "since we know what precise angles the player will watch the scene, we can push
    /// detail without breaking the bank"). The room cull (RoomTracker) draws whole rooms. This list takes away, while this camera is on, the
    /// renderers of those rooms that never show in its frame, and the lamps whose light touches nothing in its frame. A renderer out of the
    /// frame whose shadow can fall in it keeps its shadow only. Act1CameraSight bakes it, on the camera's own object.
    /// </summary>
    public sealed class CameraSight : MonoBehaviour
    {
        /// <summary>The switch for the whole game (the perf bot measures with it off and on).</summary>
        public static bool Enabled = true;

        [Tooltip("Drawn by the room cull, but never in this camera's frame: off while this camera is on.")]
        public Renderer[] hidden = new Renderer[0];
        [Tooltip("Out of the frame, but its shadow can fall in it: shadow only while this camera is on.")]
        public Renderer[] shadowOnly = new Renderer[0];
        [Tooltip("Lamps of the rooms drawn whose light touches nothing in the frame: off while this camera is on.")]
        public Light[] dark = new Light[0];
        [Tooltip("The bake: renderers looked at, seen, the date.")]
        public string baked = "";
    }
}
