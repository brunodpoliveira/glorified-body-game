using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Spectacle;

namespace GlorifiedBody.Rendering
{
    /// <summary>
    /// The look of a laser stream (rounds 445 and 446: a continuous stream, not bolts). Each path of the stream (the beam from
    /// the muzzle, and the strands that a deflect bends off) is three lines that face the camera: a thin white-hot core, a green
    /// halo and a wide faint glow (Bruno, 2026-11-26: "green beam color"), from the materials of the game's electricity
    /// (Resources/Effects/Fx, M_Fx_arc_core and M_Fx_arc_halo). The halo shimmers, the stream snaps on in a few frames and thins
    /// out at its end. A strand starts in the gold of the dome (round 408, the Akira frame) and turns green along its first
    /// metres. At the muzzle a glow and a green light; at each end on a surface a white-hot spot, a light, orange sparks, flame
    /// tongues and smoke (the pooled SpectacleRig), and a scorch that stays (LaserScorch). Numbers PROPOSED.
    /// </summary>
    public sealed class LaserBeamFx : MonoBehaviour
    {
        public const int MaxPaths = 3;
        public const float CoreWidth = 0.022f, HaloWidth = 0.1f, GlowWidth = 0.42f; // m
        public static readonly Color CoreColour = new Color(2.2f, 2.7f, 2.2f, 1f);
        public static readonly Color HaloColour = new Color(0.15f, 1f, 0.22f, 0.85f);
        public static readonly Color GlowColour = new Color(0.2f, 1f, 0.25f, 0.14f);
        public static readonly Color GoldColour = new Color(1f, 0.68f, 0.18f, 0.9f);
        private static readonly Color BeamLight = new Color(0.35f, 1f, 0.4f);
        private static readonly Color HotLight = new Color(0.75f, 0.85f, 0.3f); // the green of the beam and the orange of the burn
        private static readonly Color SparkColour = new Color(1f, 0.62f, 0.3f, 1f);
        private static readonly Color SmokeColour = new Color(0.12f, 0.11f, 0.1f, 0.45f);

        private static Material coreMaterial, haloMaterial;

        private sealed class Path
        {
            public LineRenderer core, halo, glow;
            public bool used, gold;
            public Light endLight;
            public LineRenderer endBlob;
            public Vector3 lastScorch;
            public float nextScorch, nextSpark, nextSmoke;
            public bool hasScorch;
        }

        private readonly Path[] paths = new Path[MaxPaths];
        private Light muzzleLight;
        private LineRenderer muzzleBlob;
        private float bornAt, seed;
        private bool ending;
        private float endAt;

        /// <summary>The paths drawn in the last frame (the tests read it).</summary>
        public int PathsShown { get; private set; }

        public static LaserBeamFx Make(Transform owner)
        {
            var go = new GameObject("LaserBeamFx");
            go.transform.SetParent(owner, false);
            LaserBeamFx fx = go.AddComponent<LaserBeamFx>();
            fx.Build();
            return fx;
        }

        private void Build()
        {
            if (coreMaterial == null) coreMaterial = Resources.Load<Material>("Effects/Fx/M_Fx_arc_core");
            if (haloMaterial == null) haloMaterial = Resources.Load<Material>("Effects/Fx/M_Fx_arc_halo");
            for (int i = 0; i < MaxPaths; i++)
            {
                var p = new Path();
                p.glow = Line("Glow_" + i, haloMaterial);
                p.halo = Line("Halo_" + i, haloMaterial);
                p.core = Line("Core_" + i, coreMaterial);
                p.endLight = NewLight("EndLight_" + i, HotLight, 3.5f);
                p.endBlob = Line("EndGlow_" + i, haloMaterial);
                p.endBlob.positionCount = 2;
                p.endBlob.numCapVertices = 6;
                paths[i] = p;
            }
            muzzleLight = NewLight("MuzzleLight", BeamLight, 3f);
            muzzleBlob = Line("MuzzleGlow", haloMaterial);
            muzzleBlob.positionCount = 2;
            muzzleBlob.numCapVertices = 6;
            seed = Random.value * 50f;
            Hide();
        }

        private LineRenderer Line(string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            LineRenderer l = go.AddComponent<LineRenderer>();
            l.useWorldSpace = true;
            l.alignment = LineAlignment.View;
            l.textureMode = LineTextureMode.Stretch;
            l.numCapVertices = 2;
            l.numCornerVertices = 2;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.receiveShadows = false;
            l.sharedMaterial = material;
            l.enabled = false;
            return l;
        }

        private Light NewLight(string name, Color colour, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = colour;
            l.range = range;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        /// <summary>The stream starts: it snaps on.</summary>
        public void Begin()
        {
            bornAt = Time.time;
            ending = false;
        }

        /// <summary>The stream ends: it thins out, then hides.</summary>
        public void End()
        {
            if (ending) return;
            ending = true;
            endAt = Time.time;
        }

        public bool Ending => ending;

        /// <summary>Starts a frame: every path is free again.</summary>
        public void Clear()
        {
            foreach (Path p in paths) p.used = false;
            PathsShown = 0;
        }

        /// <summary>
        /// Draws one path through the points this frame. hitSurface: the end is on the room (the glow, the sparks, the scorch);
        /// normal: the surface's. gold: a strand off the dome.
        /// </summary>
        public void Draw(int index, IList<Vector3> points, bool hitSurface, Vector3 normal, bool gold)
        {
            if (index < 0 || index >= MaxPaths || points == null || points.Count < 2) return;
            Path p = paths[index];
            p.used = true;
            p.gold = gold;
            PathsShown++;
            float strength = Strength();
            float flick = 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 23f, seed + index * 7f);
            Set(p.core, points, CoreWidth * Mathf.Lerp(0.6f, 1f, strength), Fade(CoreColour, strength), Fade(CoreColour, strength));
            Color start = gold ? GoldColour : HaloColour;
            Set(p.halo, points, HaloWidth * flick * strength, Fade(start, strength), Fade(HaloColour, strength));
            Color glowStart = gold ? new Color(GoldColour.r, GoldColour.g, GoldColour.b, GlowColour.a) : GlowColour;
            Set(p.glow, points, GlowWidth * (0.9f + 0.2f * flick) * strength, Fade(glowStart, strength), Fade(GlowColour, strength));
            if (gold) GoldStart(p, points);

            Vector3 end = points[points.Count - 1];
            p.endLight.enabled = hitSurface && strength > 0.05f;
            p.endBlob.enabled = hitSurface && strength > 0.05f;
            if (!hitSurface) return;
            p.endLight.transform.position = end + normal * 0.25f;
            p.endLight.intensity = (3.5f + 2f * Mathf.PerlinNoise(Time.time * 17f, seed)) * strength;
            Vector3 along = (points[points.Count - 1] - points[points.Count - 2]).normalized;
            Vector3 side = Vector3.Cross(normal, along).sqrMagnitude > 0.001f ? Vector3.Cross(normal, along).normalized : Vector3.right;
            p.endBlob.SetPosition(0, end + normal * 0.02f - side * 0.04f);
            p.endBlob.SetPosition(1, end + normal * 0.02f + side * 0.04f);
            p.endBlob.widthMultiplier = 0.32f * flick * strength;
            p.endBlob.startColor = p.endBlob.endColor = Fade(new Color(0.85f, 1f, 0.45f, 0.9f), strength); // the beam's green on a white-hot spot
            Impact(p, end, normal, along);
        }

        // The gold of the dome leaves the strand over its first two metres, and the green comes back.
        private static void GoldStart(Path p, IList<Vector3> points)
        {
            float total = 0f;
            for (int i = 1; i < points.Count; i++) total += Vector3.Distance(points[i - 1], points[i]);
            float t = Mathf.Clamp01(2f / Mathf.Max(0.1f, total));
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(GoldColour, 0f), new GradientColorKey(GoldColour, t * 0.4f), new GradientColorKey(HaloColour, t), new GradientColorKey(HaloColour, 1f) },
                new[] { new GradientAlphaKey(p.halo.startColor.a, 0f), new GradientAlphaKey(p.halo.endColor.a, 1f) });
            p.halo.colorGradient = g;
        }

        /// <summary>The muzzle glow and its light, along the beam.</summary>
        public void Muzzle(Vector3 at, Vector3 dir)
        {
            float strength = Strength();
            muzzleLight.enabled = strength > 0.05f;
            muzzleBlob.enabled = strength > 0.05f;
            muzzleLight.transform.position = at + dir * 0.1f;
            muzzleLight.intensity = 2.5f * strength * (0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 19f, seed + 3f));
            muzzleBlob.SetPosition(0, at - dir * 0.03f);
            muzzleBlob.SetPosition(1, at + dir * 0.05f);
            muzzleBlob.widthMultiplier = 0.2f * strength;
            muzzleBlob.startColor = muzzleBlob.endColor = Fade(new Color(0.3f, 1f, 0.35f, 0.9f), strength);
        }

        /// <summary>Ends the frame: a path not drawn this frame hides. True while the stream still shows (its end fades).</summary>
        public bool Commit()
        {
            foreach (Path p in paths)
            {
                if (p.used) continue;
                p.core.enabled = p.halo.enabled = p.glow.enabled = false;
                p.endLight.enabled = false;
                p.endBlob.enabled = false;
            }
            if (ending && Time.time - endAt >= FadeSeconds)
            {
                Hide();
                return false;
            }
            return true;
        }

        public void Hide()
        {
            foreach (Path p in paths)
            {
                if (p == null) continue;
                p.core.enabled = p.halo.enabled = p.glow.enabled = false;
                p.endLight.enabled = false;
                p.endBlob.enabled = false;
            }
            if (muzzleLight != null) muzzleLight.enabled = false;
            if (muzzleBlob != null) muzzleBlob.enabled = false;
            PathsShown = 0;
        }

        public const float SnapSeconds = 0.06f, FadeSeconds = 0.15f;

        // 0 to 1: the snap at the start, the thinning at the end.
        private float Strength()
        {
            float s = Mathf.Clamp01((Time.time - bornAt) / SnapSeconds);
            if (ending) s *= 1f - Mathf.Clamp01((Time.time - endAt) / FadeSeconds);
            return s;
        }

        private static Color Fade(Color c, float k) => new Color(c.r, c.g, c.b, c.a * k);

        private static void Set(LineRenderer l, IList<Vector3> points, float width, Color start, Color end)
        {
            l.enabled = width > 0.0005f;
            if (!l.enabled) return;
            l.positionCount = points.Count;
            for (int i = 0; i < points.Count; i++) l.SetPosition(i, points[i]);
            l.widthMultiplier = width;
            l.startColor = start;
            l.endColor = end;
        }

        // The end of a path on a surface: sparks, flame tongues, smoke, and the scorch where it drags.
        private void Impact(Path p, Vector3 point, Vector3 normal, Vector3 along)
        {
            if (ending) return;
            float now = Time.time;
            SpectacleRig rig = SpectacleRig.Get();
            if (now >= p.nextSpark)
            {
                p.nextSpark = now + 0.035f;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 v = (Vector3.Slerp(normal, Random.onUnitSphere, 0.45f) - along * 0.3f).normalized * Random.Range(2.5f, 7.5f);
                    SpectacleRig.Emit(rig.Spark, point + normal * 0.02f, v, Random.Range(0.012f, 0.026f), Random.Range(0.25f, 0.7f), SparkColour);
                }
                SpectacleRig.Emit(rig.Flame, point + normal * 0.06f, normal * 0.6f + Vector3.up * 0.4f, Random.Range(0.12f, 0.22f), Random.Range(0.06f, 0.1f), new Color(1f, 0.55f, 0.25f, 0.9f));
                SpectacleFx.SparksEmitted += 3;
            }
            if (now >= p.nextSmoke)
            {
                p.nextSmoke = now + 0.12f;
                SpectacleRig.Emit(rig.Smoke, point + normal * 0.08f, (normal * 0.3f + Vector3.up * 0.6f) * Random.Range(0.4f, 0.9f), Random.Range(0.25f, 0.45f), Random.Range(1.8f, 3f), SmokeColour, Random.Range(0f, 360f));
            }
            if (now >= p.nextScorch && (!p.hasScorch || Vector3.Distance(p.lastScorch, point) > 0.1f || now - p.nextScorch > 0.4f))
            {
                p.nextScorch = now + 0.05f;
                p.lastScorch = point;
                p.hasScorch = true;
                LaserScorch.Lay(point, normal, Random.Range(0.14f, 0.22f));
            }
        }
    }

    /// <summary>
    /// The scorch marks of the lasers: a dark burn with a hot rim that cools from orange to black in a few seconds, laid on the
    /// surface where a stream end passes (a burn line where it drags). They stay (Bruno's rule for the room: what breaks stays
    /// broken), up to Cap marks, the oldest first out. Not in the saves yet. The quads come from FloorStains.Make. PROPOSED.
    /// </summary>
    public static class LaserScorch
    {
        public const int Cap = 500;
        public const float CoolSeconds = 3f;
        private static readonly List<GameObject> marks = new List<GameObject>();
        // Round 527: spare marks made at the load (Warm). A new mark takes a spare. Past the cap the oldest mark moves to the new
        // place: no mark is destroyed and made again.
        private static readonly List<GameObject> spares = new List<GameObject>();
        private const int WarmMarks = 64;
        private static Material scorch, crack;
        private static Texture2D scorchTex, crackTex;

        public static int Count { get { marks.RemoveAll(m => m == null); return marks.Count; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            marks.Clear();
            spares.Clear();
            scorch = crack = null;
        }

        /// <summary>A burn on the surface.</summary>
        public static GameObject Lay(Vector3 point, Vector3 normal, float size) => Put(ScorchMaterial(), point, normal, size, true, "LaserScorch");

        /// <summary>The cracks of a floor under a weight (the slide of the deflect).</summary>
        public static GameObject Crack(Vector3 point, Vector3 normal, float size) => Put(CrackMaterial(), point, normal, size, false, "FloorCrack");

        private static GameObject Put(Material material, Vector3 point, Vector3 normal, float size, bool hot, string name)
        {
            if (material == null) return null;
            marks.RemoveAll(m => m == null);
            Vector3 at = point + normal * (0.004f + 0.0007f * (marks.Count % 6));
            Quaternion turn = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            var scale = new Vector3(size, size * Random.Range(0.8f, 1f), 1f);
            GameObject mark = null;
            if (marks.Count >= Cap) { mark = marks[0]; marks.RemoveAt(0); } // the oldest goes to the new place
            while (mark == null && spares.Count > 0) { mark = spares[spares.Count - 1]; spares.RemoveAt(spares.Count - 1); }
            if (mark != null)
            {
                mark.name = name;
                mark.GetComponent<Renderer>().sharedMaterial = material;
                mark.transform.SetPositionAndRotation(at, turn);
                mark.transform.localScale = scale;
                mark.SetActive(true);
            }
            else mark = GlorifiedBody.Gore.FloorStains.Make(material, at, turn, scale, name);
            marks.Add(mark);
            if (hot) ScorchCool.Heat(mark.transform);
            return mark;
        }

        /// <summary>The loading screen (round 527): the spare marks and the two materials, before the first laser.</summary>
        public static void Warm()
        {
            Material m = ScorchMaterial();
            CrackMaterial();
            ScorchCool.Warm();
            if (m == null) return;
            while (spares.Count + marks.Count < WarmMarks)
            {
                GameObject g = GlorifiedBody.Gore.FloorStains.Make(m, Vector3.zero, Quaternion.identity, Vector3.one, "LaserScorch");
                g.SetActive(false);
                spares.Add(g);
            }
        }

        private static Material ScorchMaterial()
        {
            if (scorch != null) return scorch;
            Material puff = Resources.Load<Material>("Effects/Fx/M_Fx_puff"); // a transparent unlit material of the game: its variant is in the build
            if (puff == null) return null;
            if (scorchTex == null) scorchTex = MakeScorch(64);
            scorch = new Material(puff) { name = "M_LaserScorch", renderQueue = 2990 };
            scorch.SetTexture("_BaseMap", scorchTex);
            scorch.SetColor("_BaseColor", new Color(0.05f, 0.04f, 0.035f, 0.9f));
            return scorch;
        }

        private static Material CrackMaterial()
        {
            if (crack != null) return crack;
            Material puff = Resources.Load<Material>("Effects/Fx/M_Fx_puff");
            if (puff == null) return null;
            if (crackTex == null) crackTex = MakeCrack(128);
            crack = new Material(puff) { name = "M_FloorCrack", renderQueue = 2990 };
            crack.SetTexture("_BaseMap", crackTex);
            crack.SetColor("_BaseColor", new Color(0.06f, 0.055f, 0.05f, 0.95f));
            return crack;
        }

        // A soft dark disc with a ragged edge: white in the texture, the material gives the colour.
        private static Texture2D MakeScorch(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "T_LaserScorch" };
            float s = Random.value * 10f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = 0.78f + 0.22f * Mathf.PerlinNoise(Mathf.Atan2(dy, dx) * 2f + s, s);
                    float a = Mathf.Clamp01(1f - Mathf.SmoothStep(edge * 0.45f, edge, r)) * (0.75f + 0.25f * Mathf.PerlinNoise(x * 0.2f + s, y * 0.2f));
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply(false, true);
            return t;
        }

        // Thin dark lines from the centre that fork: the cracks of a floor.
        private static Texture2D MakeCrack(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "T_FloorCrack" };
            var px = new Color[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(1f, 1f, 1f, 0f);
            var rnd = new System.Random(7);
            void Walk(float x, float y, float angle, float length, int depth)
            {
                for (float k = 0f; k < length; k += 0.5f)
                {
                    angle += (float)(rnd.NextDouble() - 0.5) * 0.5f;
                    x += Mathf.Cos(angle) * 0.5f;
                    y += Mathf.Sin(angle) * 0.5f;
                    int ix = Mathf.RoundToInt(x), iy = Mathf.RoundToInt(y);
                    if (ix < 1 || iy < 1 || ix >= n - 1 || iy >= n - 1) return;
                    float a = 1f - k / length * 0.6f;
                    for (int oy = -1; oy <= 1; oy++)
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int j = (iy + oy) * n + ix + ox;
                            float w = ox == 0 && oy == 0 ? a : a * 0.35f;
                            px[j].a = Mathf.Max(px[j].a, w);
                        }
                    if (depth < 2 && rnd.NextDouble() < 0.03) Walk(x, y, angle + (rnd.NextDouble() < 0.5 ? 0.7f : -0.7f), length * 0.5f, depth + 1);
                }
            }
            for (int i = 0; i < 7; i++) Walk(n * 0.5f, n * 0.5f, i * Mathf.PI * 2f / 7f + (float)rnd.NextDouble() * 0.5f, n * 0.45f, 0);
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }
    }

    /// <summary>
    /// A fresh scorch glows: an orange disc over it that cools to nothing (LaserScorch.CoolSeconds). Round 527: one cooler drives
    /// every glow, and the glow quads come from a free list (a component and a quad for each mark before).
    /// </summary>
    public sealed class ScorchCool : MonoBehaviour
    {
        private static Material hot;
        private static ScorchCool runner;
        private static readonly Stack<Renderer> free = new Stack<Renderer>();
        private static readonly List<(Renderer glow, float bornAt)> cooling = new List<(Renderer, float)>();
        private const int WarmGlows = 16;

        private static bool EnsureHot()
        {
            if (hot != null) return true;
            Material dot = Resources.Load<Material>("Effects/Fx/M_Fx_dot");
            if (dot != null) hot = new Material(dot) { name = "M_LaserScorchHot" };
            return hot != null;
        }

        private static ScorchCool Runner()
        {
            if (runner == null) runner = new GameObject("[ScorchCool]").AddComponent<ScorchCool>(); // in the level: it goes with it
            return runner;
        }

        /// <summary>The loading screen: the glow material and spare glows.</summary>
        public static void Warm()
        {
            if (!EnsureHot()) return;
            Runner();
            while (free.Count < WarmGlows) free.Push(MakeGlow());
        }

        private static Renderer MakeGlow()
        {
            GameObject q = GlorifiedBody.Gore.FloorStains.Make(hot, Vector3.zero, Quaternion.identity, Vector3.one, "ScorchHot");
            q.SetActive(false);
            return q.GetComponent<Renderer>();
        }

        /// <summary>The mark glows and cools.</summary>
        public static void Heat(Transform mark)
        {
            if (mark == null || !EnsureHot()) return;
            Runner();
            Renderer glow = null;
            while (glow == null && free.Count > 0) glow = free.Pop();
            if (glow == null) glow = MakeGlow();
            Transform q = glow.transform;
            q.SetParent(mark, false);
            q.localPosition = new Vector3(0f, 0f, -0.002f / Mathf.Max(0.0001f, mark.lossyScale.z));
            q.localRotation = Quaternion.identity;
            q.localScale = new Vector3(0.7f, 0.7f, 0.7f);
            glow.SetPropertyBlock(Block(1f));
            glow.gameObject.SetActive(true);
            cooling.Add((glow, Time.time));
        }

        private static MaterialPropertyBlock block;

        private static MaterialPropertyBlock Block(float k)
        {
            if (block == null) block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(1.6f * k + 0.2f, 0.45f * k, 0.08f * k, k));
            return block;
        }

        private void Update()
        {
            float now = Time.time;
            for (int i = cooling.Count - 1; i >= 0; i--)
            {
                (Renderer glow, float bornAt) = cooling[i];
                if (glow == null) { cooling.RemoveAt(i); continue; } // it went with its mark
                float k = 1f - Mathf.Clamp01((now - bornAt) / LaserScorch.CoolSeconds);
                glow.SetPropertyBlock(Block(k));
                if (k > 0f) continue;
                cooling.RemoveAt(i);
                glow.gameObject.SetActive(false);
                glow.transform.SetParent(transform, false);
                free.Push(glow);
            }
        }

        private void OnDestroy()
        {
            if (runner != this) return;
            runner = null;
            free.Clear();
            cooling.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            hot = null;
            runner = null;
            free.Clear();
            cooling.Clear();
        }
    }
}
