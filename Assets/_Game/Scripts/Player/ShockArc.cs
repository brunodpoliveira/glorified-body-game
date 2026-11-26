using UnityEngine;
using GlorifiedBody.Rendering;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// The arc of one shock of the short, from her chest to the victim's chest (Bruno, 2026-10-25: "as of now it is
    /// not clear who the shock is damaging"). Round 399: the final look, a forked bolt (Rendering.Lightning) with a second thinner one, glints at
    /// the victim and a light there. It goes after Seconds.
    /// </summary>
    public sealed class ShockArc : MonoBehaviour
    {
        public const float Seconds = 0.15f;
        private static readonly Color Colour = new Color(0.75f, 0.88f, 1f);

        private Light glow;
        private float endAt;

        /// <summary>The number of arcs alive now (the tests).</summary>
        public static int Alive { get; private set; }

        public static ShockArc Show(Vector3 from, Vector3 to)
        {
            var obj = new GameObject("ShockArc");
            obj.transform.position = to;
            var arc = obj.AddComponent<ShockArc>();
            arc.endAt = Time.time + Seconds;
            Lightning.Strike(from, to, Seconds, 0.035f, 0.12f, 2);
            Lightning.Strike(from, to, Seconds, 0.015f, 0.2f);
            GlorifiedBody.Destruction.DestructionFx.Glints(to, 10);
            arc.glow = obj.AddComponent<Light>();
            arc.glow.type = LightType.Point;
            arc.glow.color = Colour;
            arc.glow.range = 3f;
            arc.glow.intensity = 3f;
            arc.glow.shadows = LightShadows.None;
            return arc;
        }

        private void OnEnable() => Alive++;
        private void OnDisable() => Alive--;

        private void Update()
        {
            if (Time.time >= endAt) { Destroy(gameObject); return; }
            if (glow != null) glow.intensity = Random.Range(1.5f, 4.5f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Alive = 0;
    }
}
