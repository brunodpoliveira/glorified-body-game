using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Rendering
{
    /// <summary>
    /// Fire (round 399, Bruno: "fire too"): flames from our own flipbook (tools/fx/flame_flipbook.py, a fluid simulation), embers, smoke
    /// and a light that flickers. It burns on a body (the flames come off the bones) or over a box (the drapes of H4, the crates of
    /// G17). Stop lets the flames that are there die, then it removes itself. Wet makes steam (the sprinklers).
    /// </summary>
    public sealed class FireFx : MonoBehaviour
    {
        private const string Folder = "Effects/Fx/";
        private static Material flame, dot, puff;

        [Tooltip("The box that burns, local to this object (no figure).")]
        public Vector3 size = new Vector3(1f, 0.2f, 0.4f);
        [Tooltip("The height of a flame, metres.")]
        public float flameHeight = 0.9f;
        [Tooltip("Flames a second.")]
        public float rate = 22f;
        public bool light = true;

        private static readonly HumanBodyBones[] Bones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
        };

        private ParticleSystem flames, embers, smoke;
        private Light glow;
        private readonly List<Transform> bones = new List<Transform>();
        private GameObject body;
        private bool made, stopping;
        private float owed, stopAt, wetUntil, seed;

        /// <summary>The fires that burn now (the tests).</summary>
        public static int Burning { get; private set; }
        private bool counted;
        private static readonly System.Collections.Generic.List<FireFx> live = new System.Collections.Generic.List<FireFx>();
        /// <summary>The fires on now, with no search of the scene (the sprinklers read it each half second).</summary>
        public static System.Collections.Generic.IReadOnlyList<FireFx> Live => live;
        /// <summary>True after Stop: no new flames.</summary>
        public bool Stopping => stopping;

        /// <summary>Fire on a figure. A second call keeps the first fire.</summary>
        public static FireFx On(GameObject victim)
        {
            foreach (FireFx old in victim.GetComponentsInChildren<FireFx>())
                if (old.body == victim && !old.stopping) return old;
            FireFx fx = Take(victim.transform, victim); // round 527: a whole rig from the pool
            fx.flameHeight = 0.62f;
            fx.rate = 34f;
            Animator a = victim.GetComponentInChildren<Animator>();
            if (a != null && a.isHuman)
                foreach (HumanBodyBones b in Bones)
                {
                    Transform t = a.GetBoneTransform(b);
                    if (t != null) fx.bones.Add(t);
                }
            return fx;
        }

        // ── The pool (round 527) ─────────────────────────────────────
        // A fire on a body or on a thing built 3 particle systems and a light, and the end of the fire destroyed them. A rig now comes
        // from a pool made at the load and goes back when its last flame dies. A fire placed in a room keeps its own rig, as before.
        private const int WarmRigs = 10;
        private static readonly Stack<FireFx> spare = new Stack<FireFx>();
        private static Transform poolRoot;
        private bool pooled;
        /// <summary>A new number each time the rig is taken: a holder that keeps the number knows the rig is still its own.</summary>
        public int Use { get; private set; }
        /// <summary>Rigs made in play because the pool had none (the tests).</summary>
        public static int Made { get; private set; }

        private static Transform PoolRoot()
        {
            if (poolRoot != null) return poolRoot;
            spare.Clear(); // the rigs of the last level went with it
            poolRoot = new GameObject("[FirePool]").transform; // in the active scene: it goes with the level
            return poolRoot;
        }

        private static FireFx NewRig()
        {
            var go = new GameObject("Fire");
            go.SetActive(false);
            go.transform.SetParent(PoolRoot(), false);
            FireFx fx = go.AddComponent<FireFx>();
            fx.pooled = true;
            fx.Make();
            return fx;
        }

        /// <summary>The loading screen: the rigs of the first fires.</summary>
        public static void Warm()
        {
            PoolRoot();
            while (spare.Count < WarmRigs) spare.Push(NewRig());
        }

        /// <summary>A rig from the pool under the parent: on the body (bones, a light high up) or on a thing (body null).</summary>
        public static FireFx Take(Transform parent, GameObject body)
        {
            PoolRoot();
            FireFx fx = null;
            while (fx == null && spare.Count > 0) fx = spare.Pop();
            if (fx == null) { fx = NewRig(); Made++; }
            fx.Use++;
            fx.transform.SetParent(parent, false);
            fx.transform.localPosition = Vector3.zero;
            fx.transform.localRotation = Quaternion.identity;
            fx.body = body;
            fx.bones.Clear();
            fx.stopping = false;
            fx.owed = 0f;
            fx.wetUntil = 0f;
            fx.size = new Vector3(1f, 0.2f, 0.4f);
            fx.flameHeight = 0.9f;
            fx.rate = 22f;
            if (fx.glow != null)
            {
                fx.glow.transform.localPosition = Vector3.up * (body != null ? 1.1f : 0.6f);
                fx.glow.intensity = 0f;
            }
            fx.gameObject.SetActive(true);
            fx.flames.Play();
            fx.embers.Play();
            fx.smoke.Play();
            return fx;
        }

        private void Return()
        {
            foreach (ParticleSystem p in new[] { flames, embers, smoke }) if (p != null) p.Clear(true);
            body = null;
            bones.Clear();
            gameObject.SetActive(false);
            if (PoolRoot() != null) transform.SetParent(poolRoot, false);
            spare.Push(this);
        }

        private void OnEnable()
        {
            seed = Random.value * 100f;
            Make();
            if (!counted) { counted = true; Burning++; live.Add(this); }
            stopping = false;
        }

        private void OnDisable()
        {
            if (counted) { counted = false; Burning--; live.Remove(this); }
        }

        /// <summary>No new flames; it is gone when the last one dies (a fire of the room only goes off).</summary>
        public void Stop()
        {
            if (stopping) return;
            stopping = true;
            stopAt = Time.time + 1.6f;
            if (embers != null) embers.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>Water on it: steam for the seconds.</summary>
        public void Wet(float seconds) => wetUntil = Mathf.Max(wetUntil, Time.time + seconds);

        private void Make()
        {
            if (made) return;
            made = true;
            if (flame == null) flame = Resources.Load<Material>(Folder + "M_Fx_flame");
            if (dot == null) dot = Resources.Load<Material>(Folder + "M_Fx_dot");
            if (puff == null) puff = Resources.Load<Material>(Folder + "M_Fx_puff");
            flames = System("Flames", flame, 180);
            ParticleSystem.MainModule m = flames.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.16f, 0.16f);
            ParticleSystem.TextureSheetAnimationModule sheet = flames.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = sheet.numTilesY = 8;
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.45f));
            Fade(flames, 0.12f, 0.6f);
            Grow(flames, 0.65f, 1.1f);
            ParticleSystemRenderer r = flames.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            r.pivot = new Vector3(0f, 0.36f, 0f); // a flame stands on its foot
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend });

            embers = System("Embers", dot, 60);
            m = embers.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.022f);
            m.startColor = new Color(1f, 0.55f, 0.15f, 1f);
            ParticleSystem.NoiseModule n = embers.noise;
            n.enabled = true; n.strength = 0.5f; n.frequency = 1.2f;
            Fade(embers, 0.05f, 0.6f);

            smoke = System("Smoke", puff, 50);
            m = smoke.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            Fade(smoke, 0.25f, 0.5f);
            Grow(smoke, 0.5f, 1.8f);
            smoke.GetComponent<ParticleSystemRenderer>().sortingFudge = 2f;

            if (light)
            {
                var go = new GameObject("Fire_Light");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.up * (body != null ? 1.1f : 0.6f);
                glow = go.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = new Color(1f, 0.55f, 0.2f);
                glow.range = 5f;
                glow.shadows = LightShadows.None;
            }
        }

        private ParticleSystem System(string name, Material material, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.layer = gameObject.layer;
            ParticleSystem p = go.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = p.main;
            m.loop = true;
            m.playOnAwake = false;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = max;
            m.startSpeed = 0f;
            ParticleSystem.EmissionModule e = p.emission;
            e.enabled = false; // Update emits: it knows where the fire is
            ParticleSystem.ShapeModule s = p.shape;
            s.enabled = false;
            ParticleSystemRenderer r = p.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            p.Play();
            return p;
        }

        private static void Fade(ParticleSystem p, float rise, float fall)
        {
            ParticleSystem.ColorOverLifetimeModule c = p.colorOverLifetime;
            c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, rise), new GradientAlphaKey(1f, fall), new GradientAlphaKey(0f, 1f) });
            c.color = g;
        }

        private static void Grow(ParticleSystem p, float from, float to)
        {
            ParticleSystem.SizeOverLifetimeModule s = p.sizeOverLifetime;
            s.enabled = true;
            s.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, to));
        }

        private void Update()
        {
            bool wet = Time.time < wetUntil;
            if (stopping)
            {
                if (glow != null) glow.intensity = Mathf.MoveTowards(glow.intensity, 0f, Time.deltaTime * 4f);
                if (Time.time >= stopAt) { if (pooled) Return(); else if (body != null) Destroy(gameObject); else gameObject.SetActive(false); }
            }
            else if (glow != null)
                glow.intensity = (1.6f + 1.4f * Mathf.PerlinNoise(Time.time * 7f, seed)) * (wet ? 0.6f : 1f);

            owed += (stopping ? 0f : rate * (wet ? 0.45f : 1f)) * Time.deltaTime;
            while (owed >= 1f)
            {
                owed -= 1f;
                Vector3 at = Place(out float tall);
                var e = new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = new Vector3(Random.Range(-0.08f, 0.08f), Random.Range(0.25f, 0.7f), Random.Range(-0.08f, 0.08f)),
                    startSize3D = new Vector3(tall * Random.Range(0.55f, 0.8f), tall * Random.Range(0.8f, 1.25f), 1f),
                    startColor = new Color(1f, 1f, 1f, Random.Range(0.6f, 0.95f)),
                };
                flames.Emit(e, 1);
                if (Random.value < 0.35f)
                    embers.Emit(new ParticleSystem.EmitParams { position = at + Vector3.up * tall * 0.4f, velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.9f, 2f), Random.Range(-0.3f, 0.3f)) }, 1);
                if (Random.value < (wet ? 0.5f : 0.16f))
                    smoke.Emit(new ParticleSystem.EmitParams
                    {
                        position = at + Vector3.up * tall * 0.9f,
                        velocity = new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(0.5f, 0.9f), Random.Range(-0.1f, 0.1f)),
                        startSize = tall * Random.Range(0.6f, 1.1f),
                        startColor = wet ? new Color(0.85f, 0.88f, 0.92f, 0.3f) : new Color(0.07f, 0.065f, 0.06f, 0.34f), // steam, or smoke
                    }, 1);
            }
        }

        private Vector3 Place(out float tall)
        {
            tall = flameHeight * Random.Range(0.75f, 1.2f);
            if (bones.Count > 0)
            {
                Transform t = bones[Random.Range(0, bones.Count)];
                if (t != null)
                {
                    Vector2 r = Random.insideUnitCircle * 0.11f;
                    return t.position + new Vector3(r.x, Random.Range(-0.12f, 0.1f), r.y);
                }
            }
            if (body != null) return transform.position + new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.1f, 1.4f), Random.Range(-0.2f, 0.2f));
            return transform.TransformPoint(new Vector3(Random.Range(-0.5f, 0.5f) * size.x, Random.Range(0f, 1f) * size.y, Random.Range(-0.5f, 0.5f) * size.z));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            Burning = 0;
            live.Clear();
            flame = dot = puff = null;
            spare.Clear();
            poolRoot = null;
            Made = 0;
        }
    }
}
