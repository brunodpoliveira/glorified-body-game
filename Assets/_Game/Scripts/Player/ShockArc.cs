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

        // Round 545: the arcs come from a free list (each shock made an object and a light, and destroyed them after 0.15 s).
        private static readonly System.Collections.Generic.Stack<ShockArc> free = new System.Collections.Generic.Stack<ShockArc>();

        private static ShockArc Make()
        {
            var obj = new GameObject("ShockArc");
            obj.SetActive(false);
            var arc = obj.AddComponent<ShockArc>();
            arc.glow = obj.AddComponent<Light>();
            arc.glow.type = LightType.Point;
            arc.glow.color = Colour;
            arc.glow.range = 3f;
            arc.glow.shadows = LightShadows.None;
            return arc;
        }

        /// <summary>The loading screen: two arcs before the first shock.</summary>
        public static void Warm()
        {
            while (free.Count < 2) free.Push(Make());
        }

        public static ShockArc Show(Vector3 from, Vector3 to)
        {
            ShockArc arc = null;
            while (arc == null && free.Count > 0) arc = free.Pop(); // an arc of the last level is gone: null
            if (arc == null) arc = Make();
            arc.transform.position = to;
            arc.endAt = Time.time + Seconds;
            arc.glow.intensity = 3f;
            arc.gameObject.SetActive(true);
            Lightning.Strike(from, to, Seconds, 0.035f, 0.12f, 2);
            Lightning.Strike(from, to, Seconds, 0.015f, 0.2f);
            GlorifiedBody.Destruction.DestructionFx.Glints(to, 10);
            return arc;
        }

        private void OnEnable() => Alive++;
        private void OnDisable() => Alive--;

        private void Update()
        {
            if (Time.time >= endAt) { gameObject.SetActive(false); free.Push(this); return; }
            if (glow != null) glow.intensity = Random.Range(1.5f, 4.5f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            Alive = 0;
            free.Clear();
        }
    }
}
