using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Rendering
{
    /// <summary>
    /// A ground that takes prints (round 541, Bruno: "deformation of mesh on the sand (like what i think virtua fighter 4 did with snow and
    /// sega beach spikers) to add that oomph to it"; "this mesh deformation will then be used for the ground snow in act 2"). A flat grid
    /// mesh over a rectangle of the floor. Feet (GroundPrints on a figure), bodies and thrown things (their contacts with this collider)
    /// press it: each print sinks the cells under it and raises a soft rim round it, the pushed sand (or snow). A print only deepens a
    /// cell, never fills it, so prints add up into trails. The mesh moves on the CPU: the cells a print touched, then their normals, then
    /// one upload a frame. The collider stays flat (prints are a few centimetres). For a big field (the Act 2 snow) lay several, side by
    /// side: a print presses every ground it touches.
    /// Settings: sand (round 541): 3 cm prints, a strong rim. Snow: deeper prints (8 to 15 cm), a soft rim, and Refill for new snow.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class DeformableGround : MonoBehaviour
    {
        [Header("The grid (local x and z, the ground at local y 0)")]
        public Vector2 size = new Vector2(14f, 10f);
        [Tooltip("Metres between two vertices. 5 cm draws a heel and a toe.")] public float cell = 0.05f;
        [Tooltip("Metres of world space for one repeat of the material's texture (the same tiling as the floor around it).")]
        public float uvMetres = 4f;

        [Header("The lumps (Beach Spikers: the whole sand is uneven before anyone steps on it)")]
        [Tooltip("The height of the lumps over and under flat, in metres. 0: a flat ground.")] public float lumps = 0f;
        [Tooltip("The size of a lump, in metres.")] public float lumpSize = 0.9f;
        [Tooltip("The lumps fade to flat this far from the edges, so the ground meets the floor round it.")] public float edgeFade = 1f;
        public int seed = 7;

        [Header("The prints")]
        [Tooltip("The depth of a full print, in metres.")] public float printDepth = 0.03f;
        [Tooltip("The rim round a print, as a share of its depth.")] [Range(0f, 1f)] public float rim = 0.45f;
        [Tooltip("The rim's reach past the print's edge, as a share of the print's size.")] public float rimReach = 0.45f;
        [Tooltip("Metres a second that the ground rises back to flat (new snow). 0: the prints stay.")] public float refill = 0f;
        [Tooltip("Smoothing passes over the cells a print touched: they round the pit's edge and the pile (round 544: the edges looked sharp).")]
        [Range(0, 4)] public int soften = 1;
        [Tooltip("How far each smoothing pass moves a cell toward the mean round it (1: all the way). A foot print is only a few cells across, so a full blur flattens it.")]
        [Range(0f, 1f)] public float softenBlend = 0.6f;
        [Tooltip("The shade in a full print (packed sand is darker; for snow, a blue shade). Needs a material that multiplies the vertex colour.")]
        public Color printShade = new Color(0.55f, 0.55f, 0.57f);
        [Tooltip("The shade on the top of a rim (the loose, dry grains).")] public Color rimShade = new Color(1.1f, 1.1f, 1.1f);

        /// <summary>Every ground in play (prints go to all those they touch).</summary>
        public static readonly List<DeformableGround> All = new List<DeformableGround>();
        /// <summary>Prints made since the start (the tests).</summary>
        public static int Prints { get; private set; }

        private int nx, nz;
        private float[] height;   // the press, metres below the lumps (negative) or the rim above them
        private float[] lumpsAt;  // the lumps: the ground's shape before any print
        private Vector3[] verts;
        private Vector3[] normals;
        private Color[] colours;
        private Mesh mesh;
        private int dx0 = int.MaxValue, dz0 = int.MaxValue, dx1 = -1, dz1 = -1; // the dirty rectangle, in cells

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            Prints = 0;
            Uploads = 0;
        }

        private void Awake() { if (Application.isPlaying) Build(); }
        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() => All.Remove(this);

        /// <summary>The flat grid, centred on the object (play builds its own; the scene builder saves one, so the editor draws it too).</summary>
        public Mesh Build()
        {
            nx = Mathf.Max(2, Mathf.RoundToInt(size.x / cell) + 1);
            nz = Mathf.Max(2, Mathf.RoundToInt(size.y / cell) + 1);
            height = new float[nx * nz];
            lumpsAt = new float[nx * nz];
            verts = new Vector3[nx * nz];
            normals = new Vector3[nx * nz];
            colours = new Color[nx * nz];
            var uv = new Vector2[nx * nz];
            Vector3 origin = transform.position;
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    int i = z * nx + x;
                    float lx = -size.x * 0.5f + x * cell, lz = -size.y * 0.5f + z * cell;
                    lumpsAt[i] = Lump(lx, lz);
                    verts[i] = new Vector3(lx, lumpsAt[i], lz);
                    normals[i] = Vector3.up;
                    colours[i] = Color.white;
                    Vector3 w = origin + verts[i]; // world-space UVs: the texture lines up with the floor around
                    uv[i] = new Vector2(w.x / uvMetres, w.z / uvMetres);
                }
            var tris = new int[(nx - 1) * (nz - 1) * 6];
            int t = 0;
            for (int z = 0; z < nz - 1; z++)
                for (int x = 0; x < nx - 1; x++)
                {
                    int a = z * nx + x, b = a + 1, c = a + nx, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++) normals[z * nx + x] = NormalAt(x, z);
            mesh = new Mesh { name = "DeformableGround", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.colors = colours;
            mesh.uv = uv;
            mesh.triangles = tris;
            var tangents = new Vector4[nx * nz];
            for (int i = 0; i < tangents.Length; i++) tangents[i] = new Vector4(1f, 0f, 0f, -1f); // for the normal map
            mesh.tangents = tangents;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(size.x, 2f, size.y));
            GetComponent<MeshFilter>().sharedMesh = mesh;
            return mesh;
        }

        /// <summary>
        /// A print on every ground it touches: an oval of length by width metres, its long side along yaw (degrees, world), at the share
        /// strength of the full depth (0 to 1). Returns true when a ground took it.
        /// </summary>
        public static bool Press(Vector3 at, float length, float width, float yaw, float strength)
        {
            bool any = false;
            foreach (DeformableGround g in All) any |= g.PressHere(at, length, width, yaw, strength);
            if (any) Prints++;
            return any;
        }

        private bool PressHere(Vector3 world, float length, float width, float yaw, float strength)
        {
            if (mesh == null) return false;
            Vector3 p = transform.InverseTransformPoint(world);
            float reach = Mathf.Max(length, width) * 0.5f * (1f + rimReach) + cell;
            float fx = (p.x + size.x * 0.5f) / cell, fz = (p.z + size.y * 0.5f) / cell;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(fx - reach / cell)), x1 = Mathf.Min(nx - 1, Mathf.CeilToInt(fx + reach / cell));
            int z0 = Mathf.Max(0, Mathf.FloorToInt(fz - reach / cell)), z1 = Mathf.Min(nz - 1, Mathf.CeilToInt(fz + reach / cell));
            if (x0 > x1 || z0 > z1) return false;
            float rad = (yaw - transform.eulerAngles.y) * Mathf.Deg2Rad;
            float cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
            float a = Mathf.Max(0.01f, length * 0.5f), b = Mathf.Max(0.01f, width * 0.5f);
            float depth = printDepth * Mathf.Clamp01(strength);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float lx = -size.x * 0.5f + x * cell - p.x, lz = -size.y * 0.5f + z * cell - p.z;
                    // In the print's frame: u along its long side (yaw 0 = world +z), v across.
                    float u = lx * sn + lz * cs, v = lx * cs - lz * sn;
                    float r = Mathf.Sqrt((u / a) * (u / a) + (v / b) * (v / b)); // 1 at the oval's edge
                    int i = z * nx + x;
                    if (r < 1f)
                    {
                        float press = -depth * Mathf.SmoothStep(1f, 0f, r * r); // a soft bowl, deepest in the middle
                        if (press < height[i]) height[i] = press;
                    }
                    else if (r < 1f + rimReach)
                    {
                        float k = (r - 1f) / rimReach; // 0 at the edge, 1 at the rim's reach
                        float lift = depth * rim * Mathf.Sin(k * Mathf.PI) * (1f - k * 0.5f);
                        if (height[i] >= 0f && lift > height[i]) height[i] = lift; // the pushed sand; a print stays a print
                    }
                    else continue;
                }
            Smooth(x0, x1, z0, z1);
            dx0 = Mathf.Min(dx0, x0); dz0 = Mathf.Min(dz0, z0); dx1 = Mathf.Max(dx1, x1); dz1 = Mathf.Max(dz1, z1);
            return true;
        }

        private float[] smoothBuffer;

        /// <summary>Soften passes of a 3 by 3 blur over the press (not the lumps) in a rectangle of cells: round edges, soft piles.</summary>
        private void Smooth(int x0, int x1, int z0, int z1)
        {
            if (soften <= 0) return;
            if (smoothBuffer == null || smoothBuffer.Length != height.Length) smoothBuffer = new float[height.Length];
            for (int pass = 0; pass < soften; pass++)
            {
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float sum = 0f;
                        int n = 0;
                        for (int dz = -1; dz <= 1; dz++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx, zz = z + dz;
                                if (xx < 0 || zz < 0 || xx >= nx || zz >= nz) continue;
                                sum += height[zz * nx + xx];
                                n++;
                            }
                        float h0 = height[z * nx + x];
                        smoothBuffer[z * nx + x] = h0 + (sum / n - h0) * softenBlend;
                    }
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++) height[z * nx + x] = smoothBuffer[z * nx + x];
            }
        }

        private void LateUpdate()
        {
            if (refill > 0f) Refill(refill * Time.deltaTime);
            if (dx1 < 0) return;
            int x0 = Mathf.Max(0, dx0 - 1), x1 = Mathf.Min(nx - 1, dx1 + 1), z0 = Mathf.Max(0, dz0 - 1), z1 = Mathf.Min(nz - 1, dz1 + 1);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    int i = z * nx + x;
                    float h = height[i];
                    verts[i].y = lumpsAt[i] + h;
                    colours[i] = h < 0f ? Color.Lerp(Color.white, printShade, Mathf.Clamp01(-h / Mathf.Max(0.001f, printDepth)))
                                        : Color.Lerp(Color.white, rimShade, Mathf.Clamp01(h / Mathf.Max(0.001f, printDepth * rim)));
                }
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++) normals[z * nx + x] = NormalAt(x, z);
            Uploads++;
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.colors = colours;
            dx0 = dz0 = int.MaxValue;
            dx1 = dz1 = -1;
        }

        /// <summary>The surface height of a cell: the lumps and the prints.</summary>
        private float Surface(int x, int z)
        {
            int i = Mathf.Clamp(z, 0, nz - 1) * nx + Mathf.Clamp(x, 0, nx - 1);
            return lumpsAt[i] + height[i];
        }

        private Vector3 NormalAt(int x, int z) =>
            new Vector3(Surface(x - 1, z) - Surface(x + 1, z), 2f * cell, Surface(x, z - 1) - Surface(x, z + 1)).normalized;

        /// <summary>The lumps at a local point: three sizes of smooth noise, flat near the edges.</summary>
        private float Lump(float lx, float lz)
        {
            if (lumps <= 0f) return 0f;
            float s = Mathf.Max(0.05f, lumpSize), o = seed * 13.7f;
            float n = (Mathf.PerlinNoise(lx / s + o, lz / s + o) - 0.5f) * 1.0f
                    + (Mathf.PerlinNoise(lx / (s * 0.45f) + o * 2f, lz / (s * 0.45f) - o) - 0.5f) * 0.3f
                    + (Mathf.PerlinNoise(lx / (s * 2.4f) - o, lz / (s * 2.4f) + o * 3f) - 0.5f) * 0.8f;
            float edge = Mathf.Min(size.x * 0.5f - Mathf.Abs(lx), size.y * 0.5f - Mathf.Abs(lz));
            return lumps * 2f * n * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / Mathf.Max(0.01f, edgeFade)));
        }

        /// <summary>Mesh uploads since the start (the tests).</summary>
        public static int Uploads { get; private set; }

        /// <summary>New snow: every cell rises (or settles) toward flat by step metres.</summary>
        private void Refill(float step)
        {
            bool moved = false;
            for (int i = 0; i < height.Length; i++)
            {
                float h = height[i];
                if (h == 0f) continue;
                height[i] = h < 0f ? Mathf.Min(0f, h + step) : Mathf.Max(0f, h - step);
                moved = true;
            }
            if (moved) { dx0 = 0; dz0 = 0; dx1 = nx - 1; dz1 = nz - 1; }
        }

        /// <summary>A print ground lies under this world point (the figures sink their models there, GroundPrints).</summary>
        public static bool Under(Vector3 world)
        {
            foreach (DeformableGround g in All)
            {
                Vector3 p = g.transform.InverseTransformPoint(world);
                if (Mathf.Abs(p.x) <= g.size.x * 0.5f && Mathf.Abs(p.z) <= g.size.y * 0.5f && Mathf.Abs(p.y) < 1f) return true;
            }
            return false;
        }

        /// <summary>The press at a world point, in metres (negative in a print; the tests).</summary>
        public float HeightAt(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world);
            int x = Mathf.Clamp(Mathf.RoundToInt((p.x + size.x * 0.5f) / cell), 0, nx - 1);
            int z = Mathf.Clamp(Mathf.RoundToInt((p.z + size.y * 0.5f) / cell), 0, nz - 1);
            return height != null ? height[z * nx + x] : 0f;
        }

        // Bodies and thrown things: their contacts with this ground's collider press it, by their size and how hard they land.
        private void OnCollisionEnter(Collision c) => FromContact(c, true);
        private void OnCollisionStay(Collision c) => FromContact(c, false);

        private void FromContact(Collision c, bool landing)
        {
            if (c.rigidbody == null || c.contactCount == 0) return;
            Bounds b = c.collider.bounds;
            float across = Mathf.Clamp(Mathf.Min(b.size.x, b.size.z), 0.08f, 0.5f);
            float along = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z), across, 0.7f);
            Vector3 fwd = Vector3.ProjectOnPlane(c.collider.transform.forward, Vector3.up);
            float yaw = fwd.sqrMagnitude > 0.001f ? Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg : 0f;
            // A landing presses by its speed; resting presses by the weight, a little at a time.
            float strength = landing ? Mathf.Clamp01(c.relativeVelocity.magnitude / 4f) : Mathf.Clamp01(c.rigidbody.mass / 40f) * 0.6f;
            if (strength < 0.05f) return;
            Press(c.GetContact(0).point, along, across, yaw, strength);
        }
    }
}
