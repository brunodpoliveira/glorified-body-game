using UnityEngine;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The surf of the practice beach (round 533, after Bruno's reference: white surf on a black shore). Two kinds of foam strip:
    /// the wash at the shore slides up the sand and back, and a wave line rolls in from the sea and fades as it reaches the shore.
    /// It moves the strip and its alpha (a property block, so the one material stays shared). The game time drives it.
    /// </summary>
    public sealed class BeachSurf : MonoBehaviour
    {
        public enum Kind { Wash, Wave }

        public Kind kind = Kind.Wash;
        [Tooltip("Seconds for one cycle.")] public float period = 7f;
        [Tooltip("The share of a cycle this strip is late by (0 to 1).")] public float phase;
        [Tooltip("Wash: the reach up and down the sand. Wave: the distance it rolls in, in metres.")] public float reach = 1.2f;
        [Range(0f, 1f)] public float alpha = 0.85f;

        private Vector3 home;
        private Renderer strip;
        private MaterialPropertyBlock block;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            home = transform.position;
            strip = GetComponent<Renderer>();
            block = new MaterialPropertyBlock();
        }

        private void Update()
        {
            float u = Mathf.Repeat(Time.time / Mathf.Max(0.5f, period) + phase, 1f);
            float a;
            if (kind == Kind.Wash)
            {
                // Up the sand fast, back slow (the wash of a wave), brightest at the top of the reach.
                float up = u < 0.35f ? Mathf.SmoothStep(0f, 1f, u / 0.35f) : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.35f) / 0.65f);
                transform.position = home + Vector3.back * (reach * up);
                a = alpha * (0.45f + 0.55f * up);
            }
            else
            {
                // A line of white rolls in, grows, and fades into the wash.
                transform.position = home + Vector3.back * (reach * u);
                a = alpha * Mathf.Sin(u * Mathf.PI);
            }
            if (strip == null) return;
            strip.GetPropertyBlock(block);
            block.SetColor(BaseColor, new Color(1f, 1f, 1f, a));
            strip.SetPropertyBlock(block);
        }
    }
}
