using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Spectacle
{
    /// <summary>
    /// The pooled effects of the combat spectacle (T64, Bruno 2026-11-25). One particle system for each kind of effect,
    /// made in code once per scene, world space, filled with Emit: so a hit costs no allocation and each kind has a hard
    /// cap (the GTX 1050). Kinds: the muzzle star, the jets, the sparks, the smoke, the dust, the room haze, the chips and
    /// the splinters (mesh particles that bounce on the room), plus a ring of point lights for the muzzle flash.
    /// The materials are copies of the destruction materials (Resources/Destruction/destruction_fx) with the T64
    /// textures (Resources/Spectacle, tools/spectacle_textures.py). Caps PROPOSED.
    /// </summary>
    public sealed class SpectacleRig : MonoBehaviour
    {
        public const int StarCap = 48, JetCap = 160, SparkCap = 360, SmokeCap = 420, DustCap = 420, HazeCap = 320, FlameCap = 64, ChipCap = 260, SplinterCap = 200;
        public const int LightCount = 4;

        public sealed class Emitter
        {
            public ParticleSystem System;
            public int Emitted;
            public int Alive => System != null ? System.particleCount : 0;
        }

        public Emitter Star, Flame, Jet, Spark, Smoke, Dust, Haze, Chip, Splinter;
        private Light[] lights;
        private float[] lightOff;
        private float[] lightPeak;
        private int nextLight;

        private static SpectacleRig current;

        /// <summary>The rig of the active scene (made on the first call).</summary>
        public static SpectacleRig Get()
        {
            if (current != null && current.gameObject.scene == SceneManager.GetActiveScene()) return current;
            var go = new GameObject("[Spectacle]");
            current = go.AddComponent<SpectacleRig>();
            current.Build();
            SpectacleFx.ResetHaze();
            return current;
        }

        /// <summary>The rig if one exists in the active scene (the tests read it), else null.</summary>
        public static SpectacleRig Existing => current != null && current.gameObject.scene == SceneManager.GetActiveScene() ? current : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => current = null;

        // ── Materials and textures ─────────────────────────────────

        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

        public static Texture2D Tex(string name)
        {
            if (textures.TryGetValue(name, out Texture2D t) && t != null) return t;
            t = Resources.Load<Texture2D>("Spectacle/" + name);
            if (t != null) t.wrapMode = TextureWrapMode.Clamp;
            textures[name] = t;
            return t;
        }

        private static Material Copy(Material source, Texture texture, string name)
        {
            if (source == null) return null;
            var m = new Material(source) { name = name };
            if (texture != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", texture);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", texture);
            }
            return m;
        }

        /// <summary>A lit opaque material for the mesh particles (they read the room light), the vertex colour tints it.</summary>
        public static Material LitParticles(string name)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Particles/Lit");
            if (shader == null) return null;
            var m = new Material(shader) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            return m;
        }

        /// <summary>
        /// A lit, alpha-blended particle material: the smoke and the dust take the room's light (an unlit puff glowed white in
        /// a dark room, the first stills). Null without the shader: the caller keeps the unlit copy.
        /// </summary>
        public static Material LitSmoke(string name, Texture texture, float glow = 0.16f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Simple Lit");
            if (shader == null || texture == null) return null;
            var m = new Material(shader) { name = name };
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Smoothness", 0f);
            // A little light of its own: in a near-black corner a lit puff went black (pass 2); this keeps it grey, not white.
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(glow, glow, glow * 1.04f));
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return m;
        }

        // ── Build ────────────────────────────────────────────────────

        private void Build()
        {
            var fx = Resources.Load<GlorifiedBody.Destruction.DestructionFxSettings>("Destruction/destruction_fx");
            Material glow = fx != null ? fx.glow : null, dust = fx != null ? fx.dust : null;
            Material star = Copy(glow, Tex("T_Spec_Star"), "Spec_Star");
            Material jet = Copy(glow, null, "Spec_Jet");
            Material smoke = LitSmoke("Spec_Smoke", Tex("T_Spec_Smoke")) ?? Copy(dust, Tex("T_Spec_Smoke"), "Spec_Smoke");
            // Plaster dust is near white: more light of its own, so it reads against a dark wall (round 2).
            Material plasterDust = LitSmoke("Spec_Dust", Tex("T_Spec_Smoke"), 0.38f) ?? smoke;
            // The haze is unlit and dim: a lit sprite caught the hard edge of a spot's cone (round 2).
            Material haze = Copy(dust, Tex("T_Spec_Smoke"), "Spec_Haze") ?? smoke;
            Material lit = LitParticles("Spec_Chips");

            Star = Make("Star", star, StarCap, ParticleSystemRenderMode.Billboard, 0f, Curve(1f, 1.35f), FadeFast());
            Jet = Make("Jet", jet, JetCap, ParticleSystemRenderMode.Stretch, 0f, Curve(1f, 0.6f), FadeFast());
            Stretch(Jet, 0.035f, 1.5f);
            // The flame: long tongues along the barrel and to the sides, stretched by their size, not their speed (they stay at the muzzle).
            Flame = Make("Flame", star, FlameCap, ParticleSystemRenderMode.Stretch, 0f, Curve(1f, 1.2f), FadeFast());
            Stretch(Flame, 0f, 5f);
            Spark = Make("Spark", jet, SparkCap, ParticleSystemRenderMode.Stretch, 1f, Curve(1f, 0.5f), FadeLate());
            Stretch(Spark, 0.03f, 1f);
            Smoke = Make("Smoke", smoke, SmokeCap, ParticleSystemRenderMode.Billboard, -0.012f, Curve(0.45f, 1f), FadeInOut(0.08f));
            Slow(Smoke, 0.35f, 0.25f);
            Turbulence(Smoke, 0.25f);
            Dust = Make("Dust", plasterDust, DustCap, ParticleSystemRenderMode.Billboard, 0.03f, Curve(0.35f, 1f), FadeInOut(0.05f));
            Slow(Dust, 0.25f, 0.35f);
            Turbulence(Dust, 0.15f);
            // The haze is full at once and thins over its life: 80 % at a third, half at two thirds, gone at the end (round 2).
            // No rise (round 2: a gravity of -0.002 lifted the haze to the ceiling in 15 s): it hangs where the fight was.
            Haze = Make("Haze", haze, HazeCap, ParticleSystemRenderMode.Billboard, 0f, Curve(0.6f, 1f), FadeInOut(0.02f));
            Slow(Haze, 0.1f, 0.05f);
            Chip = Make("Chip", lit, ChipCap, ParticleSystemRenderMode.Mesh, 1.6f, null, null);
            MeshParticles(Chip, ChunkMeshes.Rock(0));
            Bounce(Chip, 0.25f);
            Splinter = Make("Splinter", lit, SplinterCap, ParticleSystemRenderMode.Mesh, 1.3f, null, null);
            MeshParticles(Splinter, ChunkMeshes.Splinter());
            Bounce(Splinter, 0.2f);

            lights = new Light[LightCount];
            lightOff = new float[LightCount];
            lightPeak = new float[LightCount];
            for (int i = 0; i < LightCount; i++)
            {
                var l = new GameObject("Flash_" + i).AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.ForcePixel;
                l.enabled = false;
                lights[i] = l;
            }
        }

        private Emitter Make(string name, Material material, int cap, ParticleSystemRenderMode mode, float gravity, AnimationCurve size, Gradient colour)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true; // it plays for ever with no emission of its own: Emit fills it, and a stopped system would not run them
            main.playOnAwake = false;
            main.duration = 1f;
            main.maxParticles = cap;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.startSize3D = mode == ParticleSystemRenderMode.Mesh;
            main.startRotation3D = mode == ParticleSystemRenderMode.Mesh;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            if (size != null)
            {
                ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, size);
            }
            if (colour != null)
            {
                ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
                col.enabled = true;
                col.color = colour;
            }
            if (mode == ParticleSystemRenderMode.Mesh)
            {
                ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.separateAxes = true;
                rot.x = new ParticleSystem.MinMaxCurve(-8f, 8f);
                rot.y = new ParticleSystem.MinMaxCurve(-8f, 8f);
                rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
            }
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = mode;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = mode == ParticleSystemRenderMode.Mesh;
            renderer.sortingFudge = mode == ParticleSystemRenderMode.Billboard && name == "Haze" ? 20f : 0f;
            renderer.maxParticleSize = 4f; // a puff may fill a good part of the frame (The Matrix), not all of it
            ps.Play();
            return new Emitter { System = ps };
        }

        private static void Stretch(Emitter e, float velocityScale, float lengthScale)
        {
            var r = e.System.GetComponent<ParticleSystemRenderer>();
            r.velocityScale = velocityScale;
            r.lengthScale = lengthScale;
        }

        private static void Slow(Emitter e, float limit, float dampen)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule lv = e.System.limitVelocityOverLifetime;
            lv.enabled = true;
            lv.limit = limit;
            lv.dampen = dampen;
        }

        private static void Turbulence(Emitter e, float strength)
        {
            ParticleSystem.NoiseModule n = e.System.noise;
            n.enabled = true;
            n.strength = strength;
            n.frequency = 0.35f;
            n.quality = ParticleSystemNoiseQuality.Low;
        }

        private static void MeshParticles(Emitter e, Mesh mesh)
        {
            var r = e.System.GetComponent<ParticleSystemRenderer>();
            r.mesh = mesh;
            r.alignment = ParticleSystemRenderSpace.World;
        }

        private static void Bounce(Emitter e, float bounce)
        {
            ParticleSystem.CollisionModule c = e.System.collision;
            c.enabled = true;
            c.type = ParticleSystemCollisionType.World;
            c.mode = ParticleSystemCollisionMode.Collision3D;
            c.quality = ParticleSystemCollisionQuality.Low;
            c.collidesWith = LayerMask.GetMask("Default");
            c.bounce = bounce;
            c.dampen = 0.45f;
            c.lifetimeLoss = 0f;
            c.radiusScale = 0.6f;
        }

        private static AnimationCurve Curve(float from, float to) => AnimationCurve.EaseInOut(0f, from, 1f, to);

        private static Gradient FadeFast()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        private static Gradient FadeLate()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.55f, 0.3f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        private static Gradient FadeInOut(float inAt)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inAt), new GradientAlphaKey(0.7f, 0.55f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        // ── Emit ─────────────────────────────────────────────────────

        public static void Emit(Emitter e, Vector3 at, Vector3 velocity, float size, float life, Color colour, float rotationDeg = 0f)
        {
            if (e == null || e.System == null) return;
            var p = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = size,
                startLifetime = life,
                startColor = colour,
                rotation = rotationDeg,
                applyShapeToPosition = false
            };
            e.System.Emit(p, 1);
            e.Emitted++;
        }

        /// <summary>A mesh particle: its size in metres on each axis, a random turn.</summary>
        public static void Emit3D(Emitter e, Vector3 at, Vector3 velocity, Vector3 size, float life, Color colour)
        {
            if (e == null || e.System == null) return;
            var p = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize3D = size,
                startLifetime = life,
                startColor = colour,
                rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
                applyShapeToPosition = false
            };
            e.System.Emit(p, 1);
            e.Emitted++;
        }

        /// <summary>A point light for the muzzle flash: on for the seconds (one or two frames), then off.</summary>
        public Light Flash(Vector3 at, Color colour, float intensity, float range, float seconds)
        {
            Light l = lights[nextLight];
            lightOff[nextLight] = Time.time + seconds;
            lightPeak[nextLight] = intensity;
            nextLight = (nextLight + 1) % lights.Length;
            l.transform.position = at;
            l.color = colour;
            l.intensity = intensity;
            l.range = range;
            l.enabled = true;
            return l;
        }

        /// <summary>The summed alpha of the live haze puffs now (the tests read it: how much haze hangs in the room).</summary>
        public float HazeAlphaSum()
        {
            if (Haze == null || Haze.System == null) return 0f;
            var particles = new ParticleSystem.Particle[Haze.System.particleCount];
            int n = Haze.System.GetParticles(particles);
            float sum = 0f;
            for (int i = 0; i < n; i++) sum += particles[i].GetCurrentColor(Haze.System).a / 255f;
            return sum;
        }

        /// <summary>The mean height of the live haze puffs (world y; the tests read it), or 0.</summary>
        public float HazeMeanHeight()
        {
            if (Haze == null || Haze.System == null || Haze.System.particleCount == 0) return 0f;
            var particles = new ParticleSystem.Particle[Haze.System.particleCount];
            int n = Haze.System.GetParticles(particles);
            float sum = 0f;
            for (int i = 0; i < n; i++) sum += particles[i].position.y;
            return n > 0 ? sum / n : 0f;
        }

        /// <summary>The brightest flash light that is on now (the tests read it), or 0.</summary>
        public float LitIntensity
        {
            get
            {
                float best = 0f;
                if (lights != null)
                    foreach (Light l in lights)
                        if (l != null && l.enabled) best = Mathf.Max(best, l.intensity);
                return best;
            }
        }

        private void Update()
        {
            WallDamage.Drain(); // the wall marks that wait for this frame's budget (round 547)
            if (lights == null) return;
            for (int i = 0; i < lights.Length; i++)
                if (lights[i].enabled && Time.time >= lightOff[i]) lights[i].enabled = false;
        }
    }
}
