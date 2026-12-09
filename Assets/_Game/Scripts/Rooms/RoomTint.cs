using System.Collections.Generic;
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
    /// The reflections (round 471): the room's reflection probe takes a copy of its baked cubemap with the same purple and blue
    /// added from the two sides (Act1Tint.Reflections), so the black tile and the steel reflect the tint too.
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

        [Tooltip("The brightness of the room's ambient: 1 the level's base ambient; below 1 the corners and the gaps go darker (round 661).")]
        [Range(0f, 1f)] public float ambient = 1f;

        [Tooltip("The room's reflection probe, its baked cubemap, and the copy with the tint.")]
        public ReflectionProbe probe;
        public Texture plainReflection, tintReflection;

        private static readonly List<RoomTint> all = new List<RoomTint>();
        private static float scale = 1f;

        /// <summary>A multiplier on every room's strength (the stills, the tests). 1 in the game. Above a full tint, the purple and the blue
        /// get stronger too. At 0 the reflection probes take their plain cubemaps.</summary>
        public static float Scale
        {
            get => scale;
            set { scale = value; foreach (RoomTint t in all) t.Reflect(); }
        }

        private void OnEnable() { all.Add(this); Reflect(); }

        private void OnDisable() => all.Remove(this);

        private void Reflect()
        {
            if (probe == null || tintReflection == null) return;
            Texture want = scale > 0f ? tintReflection : plainReflection;
            if (probe.customBakedTexture != want) probe.customBakedTexture = want;
        }

        /// <summary>The colour the tint adds to a reflection seen in the direction d (linear), at this strength.</summary>
        public Color ReflectionAdd(Vector3 d, Color baseAmbient)
        {
            float y = Luma(baseAmbient);
            Vector3 from = new Vector3(purpleFrom.x, 0f, 0f).normalized;
            float x = Vector3.Dot(d.normalized, from);
            return (Same(purple, y) * Mathf.Max(0f, x) + Same(blue, y) * Mathf.Max(0f, -x)) * strength;
        }

        /// <summary>The ambient probe of the room, from the level's base ambient (a flat colour).</summary>
        public SphericalHarmonicsL2 Probe(Color baseAmbient)
        {
            baseAmbient *= ambient;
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
