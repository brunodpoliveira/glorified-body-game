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

        /// <summary>
        /// The shadow budget (round 463): while this camera is on, only the first lamps of shadowRank keep their shadows, at most this many.
        /// Negative: no budget. A lamp that is off (broken, dark) does not take a place. The G5 test: 4 lamps took the shadow of the statue
        /// from Cam_G5_04 (its lamp was fifth), so the number follows the frame: the first ShadowFloor lamps, then each lamp whose shadow
        /// changes at least ShadowKeepScore of the frame.
        /// </summary>
        public static int ShadowBudget = 6;
        /// <summary>The lamps that keep their shadows in any frame (when their score reaches ShadowMinScore).</summary>
        public static int ShadowFloor = 2;
        /// <summary>Past ShadowFloor, a lamp keeps its shadow when the shadow changes this part of the frame (0.01: 1 %).</summary>
        public static float ShadowKeepScore = 0.01f;
        /// <summary>A lamp under this score loses its shadow in any case: its shadow changes less than this part of the frame.</summary>
        public static float ShadowMinScore = 0.002f;
        /// <summary>The lamp budget (round 466): the faint lamps of this camera go off while it is on. False: they stay on (the perf bot).</summary>
        public static bool LampBudget = true;

        [Tooltip("Drawn by the room cull, but never in this camera's frame: off while this camera is on.")]
        public Renderer[] hidden = new Renderer[0];
        [Tooltip("Out of the frame, but its shadow can fall in it: shadow only while this camera is on.")]
        public Renderer[] shadowOnly = new Renderer[0];
        [Tooltip("Lamps of the rooms drawn whose light touches nothing in the frame: off while this camera is on.")]
        public Light[] dark = new Light[0];
        [Tooltip("Lamps whose light changes almost nothing in the frame (the lamp budget): off while this camera is on.")]
        public Light[] faint = new Light[0];
        [Tooltip("The lamps with shadows that stay on, the most important shadow first: the light that would leak into the frame without the shadow.")]
        public Light[] shadowRank = new Light[0];
        [Tooltip("The score of each lamp of shadowRank: the part of the frame (0 to 1) that the shadow of the lamp changes.")]
        public float[] shadowScore = new float[0];
        [Tooltip("A directional light with shadows shines on the rooms: every caster of shadowOnly keeps its shadow.")]
        public bool sun;
        [Tooltip("The bake: renderers looked at, seen, the date.")]
        public string baked = "";
    }
}
