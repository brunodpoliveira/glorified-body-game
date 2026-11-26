using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Rendering
{
    /// <summary>
    /// The electricity of the game (round 399, Bruno: "the eletricity effects (yeelow balls) that surround her during short must be
    /// redone to final"). A bolt is a fractal line (midpoint displacement): a white core in a wide blue halo, with forks. It takes a new
    /// shape about 30 times a second while it lives. The lines come from a pool, the two materials are shared
    /// (Resources/Effects/Fx, tools/fx/flame_flipbook.py makes the textures).
    /// </summary>
    public sealed class Lightning : MonoBehaviour
    {
        private const int Points = 17;
        private const float Reshape = 0.033f;

        private static readonly Color Core = new Color(0.93f, 0.97f, 1f, 1f);
        private static readonly Color Halo = new Color(0.28f, 0.5f, 1f, 0.75f);
        private static Material coreMaterial, haloMaterial;
        private static readonly Stack<Lightning> pool = new Stack<Lightning>();

        /// <summary>The bolts that live now (the tests).</summary>
        public static int Alive { get; private set; }

        private LineRenderer core, halo;
        private readonly Vector3[] line = new Vector3[Points];
        private Transform a, b;
        private Vector3 from, to, bend;
        private float endAt, bornAt, next, jag, width;
        private bool busy;

        /// <summary>A bolt between two points. Width is the core in metres, jag is the side step as a share of the length.</summary>
        public static Lightning Strike(Vector3 from, Vector3 to, float seconds, float width = 0.03f, float jag = 0.16f, int forks = 0, Vector3 bend = default)
        {
            Lightning bolt = Take();
            bolt.a = bolt.b = null;
            bolt.from = from; bolt.to = to; bolt.bend = bend;
            bolt.width = width; bolt.jag = jag;
            bolt.bornAt = Time.time;
            bolt.endAt = Time.time + seconds;
            bolt.next = 0f;
            bolt.busy = true;
            bolt.gameObject.SetActive(true);
            Alive++;
            bolt.Shape();
            for (int i = 0; i < forks; i++)
            {
                Vector3 root = bolt.line[Random.Range(Points / 4, Points * 3 / 4)];
                Vector3 way = (to - root) * 0.5f + Random.insideUnitSphere * (to - from).magnitude * 0.3f;
                Strike(root, root + way, seconds * 0.8f, width * 0.55f, jag, 0);
            }
            return bolt;
        }

        /// <summary>The ends follow two transforms (a bolt that crawls over her body).</summary>
        public Lightning Follow(Transform start, Transform end)
        {
            a = start; b = end;
            return this;
        }

        private static Lightning Take()
        {
            while (pool.Count > 0)
            {
                Lightning free = pool.Pop();
                if (free != null) return free;
            }
            var go = new GameObject("Lightning");
            var bolt = go.AddComponent<Lightning>();
            if (coreMaterial == null) coreMaterial = Resources.Load<Material>("Effects/Fx/M_Fx_arc_core");
            if (haloMaterial == null) haloMaterial = Resources.Load<Material>("Effects/Fx/M_Fx_arc_halo");
            bolt.halo = Line(go, "Halo", haloMaterial, Halo);
            bolt.core = Line(go, "Core", coreMaterial, Core);
            return bolt;
        }

        private static LineRenderer Line(GameObject parent, string name, Material material, Color colour)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            LineRenderer l = go.AddComponent<LineRenderer>();
            l.positionCount = Points;
            l.useWorldSpace = true;
            l.alignment = LineAlignment.View;
            l.textureMode = LineTextureMode.Stretch;
            l.numCapVertices = 1;
            l.numCornerVertices = 1;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.receiveShadows = false;
            l.sharedMaterial = material;
            l.startColor = l.endColor = colour;
            // Thin at both ends.
            l.widthCurve = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.2f, 1f), new Keyframe(0.8f, 0.85f), new Keyframe(1f, 0.25f));
            return l;
        }

        private void Update()
        {
            if (Time.time >= endAt) { Free(); return; }
            if (Time.time < next) return;
            Shape();
        }

        private void Shape()
        {
            next = Time.time + Reshape;
            Vector3 s = a != null ? a.position + from : from, e = b != null ? b.position + to : to;
            float length = (e - s).magnitude;
            line[0] = s; line[Points - 1] = e;
            for (int step = Points - 1; step > 1; step /= 2)
            {
                float side = length * jag * step / (Points - 1);
                for (int i = step / 2; i < Points - 1; i += step)
                    line[i] = (line[i - step / 2] + line[i + step / 2]) * 0.5f + Random.insideUnitSphere * side;
            }
            if (bend != Vector3.zero)
                for (int i = 1; i < Points - 1; i++) line[i] += bend * Mathf.Sin(Mathf.PI * i / (Points - 1));
            // A flash, then it dies; the strength jumps on each shape, as an arc does.
            float life = Mathf.Clamp01((endAt - Time.time) / Mathf.Max(0.01f, endAt - bornAt));
            float flick = Random.Range(0.55f, 1f) * Mathf.Sqrt(life);
            core.SetPositions(line);
            halo.SetPositions(line);
            core.widthMultiplier = width * Mathf.Lerp(0.5f, 1f, flick);
            halo.widthMultiplier = width * 6f * Mathf.Lerp(0.6f, 1f, flick);
            Color c = Core, h = Halo;
            c.a *= flick; h.a *= flick;
            core.startColor = core.endColor = c;
            halo.startColor = halo.endColor = h;
        }

        private void Free()
        {
            if (!busy) return;
            busy = false;
            Alive--;
            gameObject.SetActive(false);
            pool.Push(this);
        }

        private void OnDestroy()
        {
            if (busy) Alive--;
            busy = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            pool.Clear();
            Alive = 0;
            coreMaterial = haloMaterial = null;
        }
    }

    /// <summary>
    /// The discharge over a body: bolts that crawl from bone to bone a few centimetres off the skin, bolts that jump from the hands and
    /// the head to the floor and to a wall near by, glints where they land, and one blue light that flickers. The short (ShortController)
    /// and the bolt of mk_sargon call Burst on each shock.
    /// </summary>
    public sealed class BodyDischarge : MonoBehaviour
    {
        private static readonly HumanBodyBones[] Bones =
        {
            HumanBodyBones.Head, HumanBodyBones.Chest, HumanBodyBones.Hips, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg,
            HumanBodyBones.LeftFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
        };

        private readonly List<Transform> bones = new List<Transform>();
        private Light glow;
        private float glowUntil;

        public int Bursts { get; private set; }

        public static BodyDischarge On(GameObject body) => body.GetComponent<BodyDischarge>() ?? body.AddComponent<BodyDischarge>();

        /// <summary>One discharge. Crawl is the number of bolts on the skin, leaps the number that jump off her.</summary>
        public void Burst(int crawl, int leaps, float reach)
        {
            Bursts++;
            Find();
            for (int i = 0; i < crawl; i++)
            {
                if (bones.Count > 2)
                {
                    Transform p = bones[Random.Range(0, bones.Count)], q = Near(p);
                    Vector3 off = Out(p), off2 = Out(q);
                    Lightning.Strike(off, off2, Random.Range(0.1f, 0.28f), 0.013f, 0.2f, 0, (off + off2) * 0.35f).Follow(p, q);
                }
                else
                {
                    Vector3 c = transform.position + Vector3.up * Random.Range(0.3f, 1.6f);
                    Vector3 r = Random.insideUnitSphere * 0.3f;
                    Lightning.Strike(c + r, c - r + Vector3.up * 0.3f, 0.2f, 0.013f, 0.2f);
                }
            }
            for (int i = 0; i < leaps; i++)
            {
                Vector3 start = bones.Count > 0 ? bones[Random.Range(0, bones.Count)].position : transform.position + Vector3.up;
                Vector3 way = Random.insideUnitSphere; way.y = -Mathf.Abs(way.y) * 0.8f; way.Normalize();
                Vector3 end = start + way * reach * Random.Range(0.6f, 1f);
                bool hit = Physics.Raycast(start, way, out RaycastHit wall, reach * 1.3f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore);
                if (hit) end = wall.point;
                Lightning.Strike(start, end, Random.Range(0.1f, 0.2f), 0.02f, 0.17f, Random.value < 0.6f ? 1 : 0);
                if (hit) GlorifiedBody.Destruction.DestructionFx.Glints(end, 6);
            }
            if (glow == null)
            {
                var go = new GameObject("Discharge_Glow");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.up * 1.1f;
                glow = go.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = new Color(0.55f, 0.72f, 1f);
                glow.range = 4.5f;
                glow.shadows = LightShadows.None;
            }
            glow.enabled = true;
            glowUntil = Time.time + 0.26f;
        }

        private void Update()
        {
            if (glow == null || !glow.enabled) return;
            if (Time.time >= glowUntil) { glow.enabled = false; return; }
            glow.intensity = Random.Range(1.2f, 5f) * Mathf.Clamp01((glowUntil - Time.time) / 0.2f);
        }

        private void Find()
        {
            bones.RemoveAll(t => t == null);
            if (bones.Count > 0) return;
            Animator body = GetComponentInChildren<Animator>();
            if (body == null || !body.isHuman) return;
            foreach (HumanBodyBones b in Bones)
            {
                Transform t = body.GetBoneTransform(b);
                if (t != null) bones.Add(t);
            }
        }

        /// <summary>A bone within 0.65 m: a bolt crawls along a limb, it does not cross the whole body.</summary>
        private Transform Near(Transform p)
        {
            for (int tries = 0; tries < 8; tries++)
            {
                Transform q = bones[Random.Range(0, bones.Count)];
                if (q != p && (q.position - p.position).sqrMagnitude < 0.42f) return q;
            }
            return bones[(bones.IndexOf(p) + 1) % bones.Count];
        }

        /// <summary>6 to 11 cm off the bone, to the outside.</summary>
        private static Vector3 Out(Transform bone)
        {
            Vector2 r = Random.insideUnitCircle.normalized * Random.Range(0.06f, 0.11f);
            return new Vector3(r.x, Random.Range(-0.04f, 0.06f), r.y);
        }
    }
}
