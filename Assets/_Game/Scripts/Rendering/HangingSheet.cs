using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Rendering
{
    /// <summary>
    /// A hanging plastic sheet (round 399, Bruno: "plastic tarps should be physic objects not solid"): a small cloth of points and
    /// links, held along its top. Bodies and moving things push it aside and it swings back; it stops nobody and it stops no shot. It
    /// sleeps until something comes near, and it only runs while the camera can see it. Round 476: it looks for bodies only while Lucy
    /// or a figure stands within Watch metres (the search took every collider near it, twelve times a second, even asleep), and the
    /// links take four passes, not five. The builder sets the size; the top edge of the sheet is
    /// this object's place, the sheet hangs down, its width along local x.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class HangingSheet : MonoBehaviour
    {
        public float width = 2f, height = 3.4f;
        [Range(4, 24)] public int columns = 11;
        [Range(4, 30)] public int rows = 15;
        [Tooltip("How much wider the sheet is than its rail: the folds.")]
        [Range(1f, 1.5f)] public float gather = 1.12f;
        [Tooltip("The split up the middle (two flaps to walk through).")]
        public bool split;

        private const float Step = 1f / 60f, Near = 2.4f, SleepSpeed = 0.03f, Watch = 6f;
        private static Transform player;
        private static readonly Collider[] found = new Collider[32];

        private Vector3[] now, before, rest;
        private Mesh mesh;
        private float owed, awakeUntil, nextLook;
        private readonly List<(Vector3 foot, float radius, float height)> bodies = new List<(Vector3, float, float)>();
        private Renderer shown;

        /// <summary>Points that a body pushed in the last step (the tests).</summary>
        public int Pushed { get; private set; }
        public bool Awake_ => Time.time < awakeUntil;

        private void Awake()
        {
            shown = GetComponent<Renderer>();
            Build();
        }

        private int At(int c, int r) => r * columns + c;

        /// <summary>The cloth at rest: folds along the rail, straight down. The editor calls it too, for the picture of the room.</summary>
        public void Build()
        {
            int n = columns * rows;
            rest = new Vector3[n];
            float depth = width * Mathf.Sqrt(Mathf.Max(0f, gather * gather - 1f)) / 18f; // the folds hold the extra width
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    float u = c / (float)(columns - 1), v = r / (float)(rows - 1);
                    float fold = Mathf.Sin(u * Mathf.PI * 2f * 5f + 0.6f * Mathf.Sin(v * 3f)) * depth * (0.6f + 0.4f * v);
                    rest[At(c, r)] = new Vector3((u - 0.5f) * width, -v * height, fold);
                }
            now = (Vector3[])rest.Clone();
            before = (Vector3[])rest.Clone();
            if (mesh == null) { mesh = new Mesh { name = "HangingSheet" }; mesh.MarkDynamic(); }
            mesh.Clear();
            var uv = new Vector2[n];
            var tris = new List<int>();
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    uv[At(c, r)] = new Vector2(c / (float)(columns - 1), 1f - r / (float)(rows - 1));
                    if (r == rows - 1 || c == columns - 1) continue;
                    if (split && c == columns / 2 && r > 1) continue;
                    int a = At(c, r), b = At(c + 1, r), d = At(c, r + 1), e = At(c + 1, r + 1);
                    tris.AddRange(new[] { a, b, d, b, e, d });
                }
            mesh.vertices = now;
            mesh.uv = uv;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(new Vector3(0f, -height * 0.5f, 0f), new Vector3(width + 0.6f, height + 0.3f, 1f)); // it swings about 0.5 m: a deeper box reached the lenses (Act1FrameRuleTests)
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private void Update()
        {
            if (!shown.enabled || !shown.isVisible) { owed = 0f; return; }
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 0.08f;
                if (SomeoneNear()) Look();
                else bodies.Clear();
            }
            if (Time.time >= awakeUntil) return;
            owed = Mathf.Min(owed + Time.deltaTime, Step * 3f);
            bool moved = false;
            while (owed >= Step)
            {
                owed -= Step;
                Simulate();
                moved = true;
            }
            if (!moved) return;
            mesh.vertices = now;
            mesh.RecalculateNormals();
        }

        /// <summary>Lucy or a figure within Watch metres of the sheet (a cheap test before the search).</summary>
        private bool SomeoneNear()
        {
            Vector3 centre = transform.TransformPoint(new Vector3(0f, -height * 0.5f, 0f));
            float reach = Watch + width * 0.5f;
            if (player == null)
            {
                GameObject lucy = GameObject.FindGameObjectWithTag("Player");
                player = lucy != null ? lucy.transform : null;
            }
            if (player != null && (player.position - centre).sqrMagnitude < reach * reach) return true;
            foreach (GlorifiedBody.Enemy.HitReactions f in GlorifiedBody.Enemy.HitReactions.All)
                if (f != null && (f.transform.position - centre).sqrMagnitude < reach * reach) return true;
            return false;
        }

        /// <summary>The bodies and the moving things near the sheet.</summary>
        private void Look()
        {
            bodies.Clear();
            Vector3 centre = transform.TransformPoint(new Vector3(0f, -height * 0.5f, 0f));
            int n = Physics.OverlapBoxNonAlloc(centre, new Vector3(width * 0.5f + 0.6f, height * 0.5f, Near * 0.5f), found, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = found[i];
                Rigidbody rb = c.attachedRigidbody;
                bool body = c is CharacterController || c is CapsuleCollider && c.GetComponentInParent<GlorifiedBody.Core.Health>() != null;
                if (!body && (rb == null || rb.isKinematic && rb.GetComponentInParent<GlorifiedBody.Core.Health>() == null)) continue;
                Bounds b = c.bounds;
                bodies.Add((new Vector3(b.center.x, b.min.y, b.center.z), Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z), 0.12f, 0.6f) + 0.05f, b.size.y));
            }
            if (bodies.Count > 0) awakeUntil = Time.time + 2.5f;
        }

        private void Simulate()
        {
            Vector3 down = transform.InverseTransformDirection(Vector3.down) * 9.81f * Step * Step * 0.55f; // light plastic, the air holds it
            float most = 0f;
            for (int i = columns; i < now.Length; i++)
            {
                Vector3 v = (now[i] - before[i]) * 0.965f;
                before[i] = now[i];
                now[i] += v + down + (rest[i] - now[i]) * 0.0035f;
                most = Mathf.Max(most, v.sqrMagnitude);
            }
            float dx = width / (columns - 1) * gather, dy = height / (rows - 1);
            for (int pass = 0; pass < 4; pass++)
            {
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < columns; c++)
                    {
                        int i = At(c, r);
                        if (c + 1 < columns && !(split && c == columns / 2 && r > 1)) Link(i, i + 1, dx, r == 0, r == 0, true);
                        if (r + 1 < rows) Link(i, i + columns, dy, r == 0, false, false);
                    }
            }
            Pushed = 0;
            foreach ((Vector3 foot, float radius, float tall) in bodies)
            {
                Vector3 f = transform.InverseTransformPoint(foot);
                for (int i = columns; i < now.Length; i++)
                {
                    Vector3 p = now[i];
                    if (p.y < f.y - 0.05f || p.y > f.y + tall + 0.05f) continue;
                    Vector2 d = new Vector2(p.x - f.x, p.z - f.z);
                    float m = d.magnitude;
                    if (m >= radius) continue;
                    d = m < 0.001f ? new Vector2(0f, 1f) : d / m;
                    now[i] = new Vector3(f.x + d.x * radius, p.y, f.z + d.y * radius);
                    Pushed++;
                }
            }
            if (bodies.Count > 0 || most > SleepSpeed * SleepSpeed * Step) awakeUntil = Mathf.Max(awakeUntil, Time.time + 0.5f);
        }

        /// <summary>The link keeps two points this far apart at most (a sheet folds, it does not stretch).</summary>
        private void Link(int a, int b, float length, bool pinA, bool pinB, bool slack)
        {
            Vector3 d = now[b] - now[a];
            float m = d.magnitude;
            if (m < 0.0001f || slack && m <= length) return;
            Vector3 fix = d * ((m - length) / m);
            if (pinA && pinB) return;
            if (pinA) now[b] -= fix;
            else if (pinB) now[a] += fix;
            else { now[a] += fix * 0.5f; now[b] -= fix * 0.5f; }
        }

        private void OnDestroy()
        {
            if (mesh != null && Application.isPlaying) Destroy(mesh);
        }
    }
}
