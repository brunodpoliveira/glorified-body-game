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
            streak = null;
        }

        private static Material streak;

        /// <summary>The additive streak of a bullet (Bruno, 2026-12-06, on the store shots: the tracers "look bad", the bullets must
        /// read as fire). A copy of the fx glow (URP Particles/Unlit, additive, in the build) with no texture: the trail's own colours
        /// give the heat and fade it out. Null without the glow material: the caller keeps the plain unlit colour.</summary>
        public static Material Streak()
        {
            if (streak != null) return streak;
            var fx = Resources.Load<GlorifiedBody.Destruction.DestructionFxSettings>("Destruction/destruction_fx");
            if (fx == null || fx.glow == null) return null;
            streak = new Material(fx.glow) { name = "Shot_Streak" };
            if (streak.HasProperty("_BaseMap")) streak.SetTexture("_BaseMap", Texture2D.whiteTexture);
            if (streak.HasProperty("_BaseColor")) streak.SetColor("_BaseColor", new Color(1.6f, 1.6f, 1.6f, 1f)); // over the bloom threshold
            return streak;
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
