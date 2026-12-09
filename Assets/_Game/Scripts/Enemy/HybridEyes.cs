using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The ultraviolet eyes of the cryo hybrid (round 642: "when in the cold room the hybrid has the glowing ultraviolet eyes from
    /// reference", Belly frame 55; round 650: "Approve, add sprites"). Two parts, both on only while she stands in the cold room W16:
    /// 1. The emission map of her body (Models/cryo_hybrid_emission.png, black but for a small point in each eye) gets an HDR white
    ///    of <see cref="emission"/> through a property block; out of W16 the block gives black (the material keeps the white: URP
    ///    turns the _EMISSION keyword off on a black material, and a property block can not turn it on).
    /// 2. A small glow sprite on each eye (GB/EyeGlow, additive): her head hangs 32 degrees down, so the high W16 cameras see the lids
    ///    more than the eyes. Each sprite is a child of an anchor on the head bone (it follows the head through the clips), faces the
    ///    camera, and stands <see cref="pull"/> m out of the eye towards the camera, so the brow does not hide it. Seen from behind, the
    ///    head hides it (the depth test).
    /// No Light component: the eyes do not light the room (round 452). Built by HybridEyesSetup (CreateCharacterAssets.BuildHybrid).
    /// Round 653 (Bruno: "hybrid's eyes after she dies; lights go out"): when her Health dies, the emission and the sprites fade to
    /// nothing in <see cref="fadeSeconds"/> as she falls, then the sprites go off and the emission stays black. Nothing turns them
    /// on again: the death is a latch (the room check, a re-enable and a reload with her dead all keep them dark). The room's light
    /// mood (RoomLightMood) does not touch her emission: it skips the renderers under a HybridEyes.
    /// </summary>
    public sealed class HybridEyes : MonoBehaviour
    {
        public const string RoomId = "W16";
        [Tooltip("The body renderers that carry the emission map.")]
        public Renderer[] body = new Renderer[0];
        [Tooltip("The anchors on the head bone, one at each eye.")]
        public Transform[] anchors = new Transform[0];
        [Tooltip("The glow sprites, one for each anchor.")]
        public Transform[] sprites = new Transform[0];
        [Tooltip("The HDR intensity of the emission map's white (round 642: about 2 to 4).")]
        public float emission = 3f;
        [Tooltip("The sprite stands this far out of the eye, towards the camera (m).")]
        public float pull = 0.07f;
        [Tooltip("Debug and stills: glow in any room.")]
        public bool anyRoom;
        [Tooltip("Seconds of the fade to dark when she dies (round 653).")]
        public float fadeSeconds = 0.5f;

        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int Intensity = Shader.PropertyToID("_Intensity");
        private MaterialPropertyBlock block, spriteBlock;
        private GlorifiedBody.Core.Health health;
        private bool? on;
        private float nextCheck, fadeStart = -1f, spriteIntensity = -1f;

        public bool On => on == true;
        /// <summary>She is dead and her eyes are out for good (round 653).</summary>
        public bool Dark { get; private set; }

        private void OnEnable() { on = null; nextCheck = 0f; }

        private void OnDisable() => Apply(false);

        private bool IsDead()
        {
            if (health == null) health = GetComponentInParent<GlorifiedBody.Core.Health>();
            return health != null && health.IsDead;
        }

        private void LateUpdate()
        {
            if (Dark) return;
            if (IsDead())
            {
                // Round 653: the lights go out as she falls.
                if (on != true || fadeSeconds <= 0f) { GoDark(); return; }
                if (fadeStart < 0f) fadeStart = Time.time;
                float k = 1f - Mathf.Clamp01((Time.time - fadeStart) / fadeSeconds);
                if (k <= 0f) { GoDark(); return; }
                SetGlow(k);
            }
            else if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 0.25f;
                bool want = anyRoom || InColdRoom();
                if (on != want) Apply(want);
            }
            if (on != true) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            for (int i = 0; i < sprites.Length && i < anchors.Length; i++)
            {
                if (sprites[i] == null || anchors[i] == null) continue;
                Vector3 a = anchors[i].position;
                Vector3 to = eye - a;
                float d = to.magnitude;
                sprites[i].SetPositionAndRotation(d > 1e-4f ? a + to * (Mathf.Min(pull, d * 0.5f) / d) : a, cam.transform.rotation);
            }
        }

        private bool InColdRoom()
        {
            if (!GlorifiedBody.Rooms.Room.Any) return true; // a test scene with no rooms: on
            GlorifiedBody.Rooms.Room r = GlorifiedBody.Rooms.Room.At(transform.position);
            return r != null && r.id == RoomId;
        }

        /// <summary>Dark for good: the emission black, the sprites off (round 653).</summary>
        private void GoDark()
        {
            Apply(false);
            Dark = true;
        }

        private void Apply(bool glow)
        {
            on = glow;
            SetGlow(glow ? 1f : 0f);
            foreach (Transform s in sprites) if (s != null) s.gameObject.SetActive(glow);
        }

        /// <summary>The emission (each material slot of each body renderer) and the sprites at share k of full.</summary>
        private void SetGlow(float k)
        {
            if (block == null) block = new MaterialPropertyBlock();
            Color c = k > 0f ? Color.white * (emission * k) : Color.black;
            foreach (Renderer r in body)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(EmissionColor, c);
                r.SetPropertyBlock(block);
                for (int slot = 0; slot < r.sharedMaterials.Length; slot++)
                {
                    r.GetPropertyBlock(block, slot);
                    block.SetColor(EmissionColor, c);
                    r.SetPropertyBlock(block, slot);
                }
            }
            float i = -1f;
            foreach (Transform s in sprites)
            {
                if (s == null || !s.TryGetComponent(out Renderer sr) || sr.sharedMaterial == null) continue;
                if (i < 0f) i = spriteIntensity >= 0f ? spriteIntensity : (spriteIntensity = sr.sharedMaterial.GetFloat(Intensity));
                if (spriteBlock == null) spriteBlock = new MaterialPropertyBlock();
                sr.GetPropertyBlock(spriteBlock);
                spriteBlock.SetFloat(Intensity, i * k);
                sr.SetPropertyBlock(spriteBlock);
            }
        }

        /// <summary>The emission colour now on the first body renderer (slot 0), for the tests.</summary>
        public Color EmissionNow()
        {
            if (body.Length == 0 || body[0] == null) return Color.black;
            var b = new MaterialPropertyBlock();
            body[0].GetPropertyBlock(b, 0);
            return b.GetColor(EmissionColor);
        }
    }
}
