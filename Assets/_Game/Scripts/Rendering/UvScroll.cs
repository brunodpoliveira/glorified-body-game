using UnityEngine;

namespace GlorifiedBody.Rendering
{
    /// <summary>
    /// Slides a material's texture across its surface (round 541: the swell on the sea of the practice beach). URP Lit shares one tiling
    /// and offset for its base map and its normal map, so both move. It moves this renderer's own copy of the material.
    /// </summary>
    public sealed class UvScroll : MonoBehaviour
    {
        [Tooltip("Texture repeats a second, in u and v.")] public Vector2 speed = new Vector2(0.004f, 0.012f);
        [Tooltip("A slow sway across the drift, in repeats.")] public float sway = 0.01f;

        private Material material;
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        private void Start()
        {
            var r = GetComponent<Renderer>();
            if (r != null) material = r.material;
        }

        private void Update()
        {
            if (material == null) return;
            float t = Time.time;
            material.SetTextureOffset(BaseMap, speed * t + new Vector2(Mathf.Sin(t * 0.21f) * sway, 0f));
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
