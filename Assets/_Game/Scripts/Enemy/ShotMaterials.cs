using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The plain unlit materials of the shots (round 523): one for each colour, shared. Each bullet, grenade and rocket made two
    /// new materials (its body and its trail) that nothing destroyed, so they grew until the next level load, and each one looked
    /// up the shader by name. The look is the same: the same shader and the same colours.
    /// </summary>
    public static class ShotMaterials
    {
        private static Shader shader;
        private static readonly Dictionary<Color, Material> byColour = new Dictionary<Color, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            shader = null;
            byColour.Clear();
        }

        /// <summary>The shared unlit material of this colour (null without the shader).</summary>
        public static Material Get(Color colour)
        {
            if (byColour.TryGetValue(colour, out Material m) && m != null) return m;
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (shader == null) return null;
            m = new Material(shader) { color = colour, name = "Shot_" + ColorUtility.ToHtmlStringRGBA(colour) };
            byColour[colour] = m;
            return m;
        }
    }
}
