using UnityEngine;
using UnityEngine.Rendering;

namespace GlorifiedBody.Rooms
{
    /// <summary>
    /// The purple and electric blue tint of the hospital (CANON rounds 84, 88 and 89: "light eletric blues and purples on its
    /// lighting, SUBTLE"; in the bounce light and the shadows, never in a material or a lamp; the strength of W09 v4b for every room
    /// of the hospital). The level has no light maps, so the tint is the ambient light of the room (round 470): the lamps of the
    /// room keep their own white or warm light, and the parts that no lamp reaches take the purple from one side and the blue
    /// from the other. The ambient keeps the brightness of the level's base ambient: the shadows change colour, not strength.
    /// RoomTracker puts the probe on while she is in the room. A room with no RoomTint keeps the base ambient.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoomTint : MonoBehaviour
    {
        public Color purple = new Color(0.62f, 0.22f, 1f);
        public Color blue = new Color(0.12f, 0.45f, 1f);
        [Tooltip("0: the base ambient. 1: all of the ambient in purple and blue.")]
        [Range(0f, 1f)] public float strength = 0.6f;
        [Tooltip("The side the purple comes from (the blue comes from the other side), in the world.")]
        public Vector3 purpleFrom = new Vector3(1f, 0.35f, 0.4f);

        /// <summary>A multiplier on every room's strength (the stills, the tests). 1 in the game. Above a full tint, the purple and the blue get stronger too.</summary>
        public static float Scale = 1f;

        /// <summary>The ambient probe of the room, from the level's base ambient (a flat colour).</summary>
        public SphericalHarmonicsL2 Probe(Color baseAmbient)
        {
            float want = Mathf.Max(0f, strength * Scale);
            float s = Mathf.Min(want, 1f), more = Mathf.Max(want, 1f);
            float y = Luma(baseAmbient);
            Color p = Same(purple, y), b = Same(blue, y);
            Color mid = (p + b) * 0.5f;
            var sh = new SphericalHarmonicsL2();
            // A part of the ambient stays flat, so no side of a prop goes black. The rest comes from the two sides.
            sh.AddAmbientLight(Color.Lerp(baseAmbient, mid, s) * (1f - 0.5f * s));
            Vector3 from = purpleFrom.sqrMagnitude > 0.001f ? purpleFrom.normalized : Vector3.right;
            sh.AddDirectionalLight(from, p * (0.5f * s * more), 1f);
            sh.AddDirectionalLight(-from, b * (0.5f * s * more), 1f);
            return sh;
        }

        private static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        /// <summary>The hue of c at the brightness y.</summary>
        private static Color Same(Color c, float y)
        {
            float l = Luma(c);
            return l > 0.0001f ? new Color(c.r * y / l, c.g * y / l, c.b * y / l) : new Color(y, y, y);
        }
    }
}
