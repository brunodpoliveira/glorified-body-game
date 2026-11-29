using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Destruction;

namespace GlorifiedBody.Spectacle
{
    /// <summary>
    /// The skin of the room comes off (CANON round 355: "attached plaster to the columns, walls etc. that will come loose
    /// with damage"; Bruno 2026-11-25: "plaster/chunks coming off walls, columns on impact"). The reference: The Matrix
    /// lobby (reference/generic/other/plaster_column_*): the facing tears off in ragged holes down to the concrete core.
    ///
    /// Every hit on a static wall, column, floor or ceiling leaves a pock that stays (a lit, alpha-clipped quad, a ring
    /// of PockCap). Hits close together (one cell of CellSize metres on that surface) tear the facing: stage 1 at
    /// TearHits[0] hits, stage 2, stage 3 (the core shows over most of the cell). Each new stage drops loose chunks that
    /// fall, settle and stay (DebrisPiece, a ring of ChunkCap). The plaster is the skin only (PROPOSED, DEMO_PLAN §14
    /// item 26): the collider does not change, so a column still stops shots. A tear on a floor or ceiling stays a pock
    /// cluster (no tear): the floors are tile and terrazzo. Numbers PROPOSED.
    /// </summary>
    public static class WallDamage
    {
        public const float CellSize = 0.4f;            // m on the surface
        // Five stages (round 2: "bigger and grow with more hits, up to whole faces stripped"). On a box (a column, a wall
        // panel) a tear larger than the face fills the face: the column is stripped to its core, as in the reference.
        public static readonly int[] TearHits = { 2, 4, 7, 11, 16 };
        public static readonly float[] TearSize = { 0.4f, 0.65f, 1.0f, 1.5f, 2.2f }; // m across
        public static readonly int[] TearChunks = { 2, 4, 7, 9, 12 };
        public const float PockSize = 0.13f;
        public const int PockCap = 500, TearCap = 220, ChunkCap = 260;

        private sealed class Cell
        {
            public int hits, stage;
            public GameObject tear;
            public int tearVersion;
        }

        private static readonly Dictionary<long, Cell> cells = new Dictionary<long, Cell>();
        private static readonly List<GameObject> pocks = new List<GameObject>();
        private static readonly List<GameObject> tears = new List<GameObject>();
        private static readonly List<DebrisPiece> chunks = new List<DebrisPiece>();
        private static int pockNext, tearNext, chunkNext;
        // Round 522 (a Blast's scour took 60 ms for 8 marks: new pocks, tears and chunks in the wave's frame): spare copies made
        // at the load (Warm). While a ring is under its cap, a new mark takes a spare first; past the cap the ring recycles as before.
        private static readonly List<GameObject> sparePocks = new List<GameObject>();
        private static readonly List<GameObject> spareTears = new List<GameObject>();
        private static readonly List<DebrisPiece> spareChunks = new List<DebrisPiece>();
        private const int WarmPocks = 80, WarmTears = 40, WarmChunks = 80;
        private static Scene scene;
        private static Material pockMat, chunkMat;
        private static Material[] tearMats; // the core, the broken facing (TearMesh's two submeshes)
        private static Mesh quad;

        public static int Pocks => Live(pocks);
        public static int Tears => Live(tears);
        public static int Chunks { get { int n = 0; foreach (DebrisPiece d in chunks) if (d != null && d.gameObject.activeSelf) n++; return n; } }
        public static int MaxStage { get; private set; }
        public static int TearsMade { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Clear();

        private static void Clear()
        {
            cells.Clear();
            pocks.Clear();
            tears.Clear();
            chunks.Clear();
            sparePocks.Clear();
            spareTears.Clear();
            spareChunks.Clear();
            pockNext = tearNext = chunkNext = 0;
            MaxStage = 0;
            TearsMade = 0;
            TearLog.Clear();
            pending.Clear();
            MostQueued = 0;
            MostFrameMs = 0;
        }

        private static int Live(List<GameObject> list)
        {
            int n = 0;
            foreach (GameObject g in list) if (g != null && g.activeSelf) n++;
            return n;
        }

        /// <summary>A static part of the room: no rigidbody, not a breakable, not a person, on the Default layer.</summary>
        public static bool IsRoom(Collider c)
        {
            if (c == null || c.isTrigger || c.attachedRigidbody != null) return false;
            if (c.gameObject.layer != 0) return false;
            if (c.GetComponentInParent<Breakable>() != null) return false;
            if (c.GetComponentInParent<GlorifiedBody.Core.Health>() != null) return false;
            if (c.GetComponentInParent<GlorifiedBody.Combat.LockOnTargetable>() != null) return false;
            // A prop of a room (a fridge, a cork board with its notes): not the room's skin (round 2: a tear lay on a cork board).
            for (Transform t = c.transform.parent; t != null; t = t.parent) if (t.name == "[Props]") return false;
            return true;
        }

        private static void Ensure()
        {
            Scene active = SceneManager.GetActiveScene();
            if (scene != active)
            {
                Clear();
                scene = active;
            }
            if (quad == null) quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (pockMat == null) pockMat = Clipped("Spec_Pock", SpectacleRig.Tex("T_Spec_Pock"), Color.white);
            if (tearMats == null || tearMats[0] == null)
            {
                tearMats = new[] { Opaque("Spec_Core", SpectacleRig.Tex("T_Spec_Core"), Color.white), Opaque("Spec_Facing", null, new Color(0.88f, 0.87f, 0.84f)) };
                // The core reads lighter than a dark facing at the game camera (round 2 check): a faint light of its own.
                if (tearMats[0] != null)
                {
                    tearMats[0].EnableKeyword("_EMISSION");
                    tearMats[0].SetColor("_EmissionColor", new Color(0.13f, 0.13f, 0.125f));
                    tearMats[0].globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
            }
            if (chunkMat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                chunkMat = lit != null ? new Material(lit) { name = "Spec_Chunk" } : null;
                if (chunkMat != null)
                {
                    chunkMat.SetColor("_BaseColor", new Color(0.8f, 0.78f, 0.74f));
                    chunkMat.SetFloat("_Smoothness", 0.08f);
                }
            }
        }

        /// <summary>A lit opaque material (the tear's core and its broken facing).</summary>
        private static Material Opaque(string name, Texture2D texture, Color tint)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return null;
            var m = new Material(lit) { name = name };
            if (texture != null) m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", 0.04f);
            return m;
        }

        /// <summary>A lit, opaque, alpha-clipped material: it takes the room's light and shadows like the wall.</summary>
        private static Material Clipped(string name, Texture2D texture, Color tint)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null || texture == null) return null;
            var m = new Material(lit) { name = name };
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Smoothness", 0.05f);
            m.SetFloat("_Cull", 2f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            return m;
        }

        /// <summary>
        /// A hit on the room at the point. Weight 1 is a bullet; an explosion or the wave gives more (more hits on the cell at
        /// once). Returns the stage of the cell after it (0: a pock only). Does nothing on a part that is not static room.
        /// </summary>
        /// <summary>The tests (round 519): the time of the pocks, the chunks and the tears so far.</summary>
        public static double PockMs, ChunkMs, TearMs;

        public static int Hit(Collider struck, Vector3 point, Vector3 normal, int weight = 1, bool pock = true)
        {
            if (!SpectacleFx.Enabled || !IsRoom(struck)) return -1;
            Ensure();
            normal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
            bool wall = Mathf.Abs(normal.y) < 0.5f;
            GlorifiedBody.Combat.SurfaceKind kind = GlorifiedBody.Combat.Surfaces.Of(struck);
            if (MaterialName(struck).Contains("painted")) kind = GlorifiedBody.Combat.SurfaceKind.Concrete; // a paint chip off a painted wall
            System.Diagnostics.Stopwatch watch = WaveSides.TimeParts ? System.Diagnostics.Stopwatch.StartNew() : null;
            if (pock) Pock(struck, point, normal, wall ? 1f : 0.8f, kind);
            if (watch != null) { PockMs += watch.Elapsed.TotalMilliseconds; watch.Restart(); }
            // Round 2 check: a tear only on plaster and concrete (the material says so), not on a board, glass or metal.
            if (!Tearable(struck)) return 0;

            long key = Key(struck, point);
            if (!cells.TryGetValue(key, out Cell cell))
            {
                cell = new Cell();
                cells[key] = cell;
            }
            cell.hits += Mathf.Max(1, weight);
            if (!wall) return 0;
            int stage = 0;
            for (int i = 0; i < TearHits.Length; i++) if (cell.hits >= TearHits[i]) stage = i + 1;
            if (stage <= cell.stage) return cell.stage;
            watch?.Restart();
            for (int s = cell.stage + 1; s <= stage; s++) DropChunks(point, normal, TearChunks[s - 1]);
            if (watch != null) { ChunkMs += watch.Elapsed.TotalMilliseconds; watch.Restart(); }
            cell.stage = stage;
            MaxStage = Mathf.Max(MaxStage, stage);
            Tear(struck, cell, point, normal);
            if (watch != null) TearMs += watch.Elapsed.TotalMilliseconds;
            SpectacleFx.Debris(point, normal, SurfaceDust, 6 + stage * 4, 1f + stage * 0.35f);
            return stage;
        }

        // Round 547 (a Blast down the H7 corridor: 39 marks in one frame, 22 ms: chunks 11.6, tears 8.2): the marks of a wave or an
        // explosion share a budget of FrameBudgetMs a frame. The first marks land at once; the rest wait in order (the near end of
        // the line first) and land in the next frames, a few a frame, so the scour runs out along the wall behind the wave.
        public const float FrameBudgetMs = 3f;

        private struct Pending
        {
            public Collider struck;
            public Vector3 point, normal;
            public int weight;
            public System.Action<int> done;
        }

        private static readonly Queue<Pending> pending = new Queue<Pending>();
        private static readonly System.Diagnostics.Stopwatch budgetWatch = new System.Diagnostics.Stopwatch();
        private static int budgetFrame = -1;
        private static double spentMs;

        /// <summary>The marks that wait for a later frame (the tests).</summary>
        public static int Queued => pending.Count;
        /// <summary>The most marks that waited at one time, and the most milliseconds of marks in one frame (the tests and the bot).</summary>
        public static int MostQueued { get; private set; }
        public static double MostFrameMs { get; private set; }

        /// <summary>
        /// A hit as Hit, but under the frame's budget: at once when the budget has room and nothing waits, else in a later frame.
        /// Done gets the stage (as Hit returns it) when the mark lands.
        /// </summary>
        public static void HitSoon(Collider struck, Vector3 point, Vector3 normal, int weight, System.Action<int> done = null)
        {
            if (!SpectacleFx.Enabled || !IsRoom(struck)) { done?.Invoke(-1); return; }
            if (pending.Count == 0 && Spent() < FrameBudgetMs) { Timed(struck, point, normal, weight, done); return; }
            pending.Enqueue(new Pending { struck = struck, point = point, normal = normal, weight = weight, done = done });
            MostQueued = Mathf.Max(MostQueued, pending.Count);
            SpectacleRig.Get(); // its Update lands the waiting marks
        }

        /// <summary>The rig's Update: lands the waiting marks while the frame's budget has room (one at the least).</summary>
        public static void Drain()
        {
            bool first = true;
            while (pending.Count > 0 && (first || Spent() < FrameBudgetMs))
            {
                first = false;
                Pending p = pending.Dequeue();
                if (p.struck == null) { p.done?.Invoke(-1); continue; } // its scene went
                Timed(p.struck, p.point, p.normal, p.weight, p.done);
            }
        }

        private static double Spent()
        {
            if (budgetFrame != Time.frameCount) { budgetFrame = Time.frameCount; spentMs = 0; }
            return spentMs;
        }

        private static void Timed(Collider struck, Vector3 point, Vector3 normal, int weight, System.Action<int> done)
        {
            Spent();
            budgetWatch.Restart();
            int stage = Hit(struck, point, normal, weight);
            spentMs += budgetWatch.Elapsed.TotalMilliseconds;
            MostFrameMs = System.Math.Max(MostFrameMs, spentMs);
            done?.Invoke(stage);
        }

        private static readonly Color SurfaceDust = new Color(0.95f, 0.93f, 0.88f, 0.85f);

        // The cell: the collider and the point on a CellSize grid in the world (a surface point is on its plane, so the grid is
        // fine on any face).
        private static long Key(Collider c, Vector3 p)
        {
            long x = Mathf.FloorToInt(p.x / CellSize) & 0xFFFF, y = Mathf.FloorToInt(p.y / CellSize) & 0xFFF, z = Mathf.FloorToInt(p.z / CellSize) & 0xFFFF;
            long id = c.GetInstanceID() & 0x7FFF;
            return (id << 44) | (x << 28) | (y << 16) | z;
        }

        // Round 2 (Bruno: "every wall and column, why the fuck not"): every wall and column tears, but not a surface that is
        // not plaster under its paint: glass, chrome, wood, a cork or pin board, cloth, a screen, a sign, a door, a grille.
        // The level's walls are painted panels and plaster, tile, concrete and granite: they tear.
        private static readonly string[] NoTearWords = { "glass", "mirror", "chrome", "wood", "plywood", "laminate", "veneer", "cork", "pin", "fabric", "cloth",
            "curtain", "drape", "carpet", "felt", "foam", "screen", "monitor", "sign", "banner", "poster", "paper", "brass", "fixture", "door", "grille", "vent", "gear", "frame", "chrome", "metal" };

        private static string MaterialName(Collider c)
        {
            Renderer r = c.GetComponent<Renderer>() ?? c.GetComponentInParent<Renderer>();
            return r != null && r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : c.name.ToLowerInvariant();
        }

        /// <summary>True when the struck surface can tear (a wall's plaster or concrete under its paint).</summary>
        public static bool Tearable(Collider c)
        {
            string name = MaterialName(c);
            foreach (string w in NoTearWords) if (name.Contains(w)) return false;
            return true;
        }

        private static Material PockFor(GlorifiedBody.Combat.SurfaceKind kind)
        {
            if (pockTints == null) pockTints = new Dictionary<GlorifiedBody.Combat.SurfaceKind, Material>();
            if (pockTints.TryGetValue(kind, out Material m) && m != null) return m;
            Color tint = kind == GlorifiedBody.Combat.SurfaceKind.Metal ? new Color(0.35f, 0.35f, 0.38f) // a dent
                       : kind == GlorifiedBody.Combat.SurfaceKind.Glass ? new Color(0.85f, 0.92f, 1f)  // a crack
                       : kind == GlorifiedBody.Combat.SurfaceKind.Wood ? new Color(0.62f, 0.48f, 0.34f)
                       : Color.white;
            m = Clipped("Spec_Pock_" + kind, SpectacleRig.Tex("T_Spec_Pock"), tint);
            pockTints[kind] = m;
            return m;
        }
        private static Dictionary<GlorifiedBody.Combat.SurfaceKind, Material> pockTints;

        private static void Pock(Collider struck, Vector3 point, Vector3 normal, float scale, GlorifiedBody.Combat.SurfaceKind kind = GlorifiedBody.Combat.SurfaceKind.Concrete)
        {
            Material mat = PockFor(kind);
            if (mat == null) return;
            float size = PockSize * scale * Random.Range(0.8f, 1.25f);
            GameObject g = Slot(pocks, sparePocks, ref pockNext, PockCap, "Spec_Pock", mat);
            Place(g, struck, point, normal, size, 0.006f + 0.0004f * (pockNext % 6));
        }

        private static void Tear(Collider struck, Cell cell, Vector3 point, Vector3 normal)
        {
            if (tearMats == null || tearMats[0] == null || tearMats[1] == null) return;
            if (cell.tear == null || !cell.tear.activeSelf || cell.tear.GetInstanceID() != cell.tearVersion)
            {
                cell.tear = Slot(tears, spareTears, ref tearNext, TearCap, "Spec_Tear", tearMats[0]);
                cell.tearVersion = cell.tear.GetInstanceID();
                TearsMade++;
            }
            cell.tear.GetComponent<MeshFilter>().sharedMesh = TearMesh.Get(TearsMade);
            var r = cell.tear.GetComponent<MeshRenderer>();
            r.sharedMaterials = tearMats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; // the broken lip casts a hard shadow into the hole
            float size = TearSize[cell.stage - 1] * Random.Range(0.9f, 1.1f);
            if (!PlaceTear(cell.tear, struck, point, normal, size)) { cell.tear.SetActive(false); TearsBlocked++; return; }
            // A sign, a frame, a board or a note on the wall: the tear does not cut through it (round 2 check). It shrinks,
            // and where it cannot clear the thing it goes (the pocks stay).
            for (int tries = 0; tries < 4 && Attachments.Overlaps(TearBox(cell.tear, normal), struck.gameObject); tries++)
                cell.tear.transform.localScale = new Vector3(cell.tear.transform.localScale.x * 0.72f, cell.tear.transform.localScale.y * 0.72f, 1f);
            if (Attachments.Overlaps(TearBox(cell.tear, normal), struck.gameObject)) { cell.tear.SetActive(false); TearsBlocked++; }
            else if (TearLog.Count < 60) TearLog.Add($"{struck.name} ({MaterialName(struck)})");
        }

        public static int TearsBlocked { get; private set; }
        /// <summary>The surfaces that took a tear (the collider and its material): the bot prints them.</summary>
        public static readonly List<string> TearLog = new List<string>();

        // The world box of a tear: its face, and 0.12 m out from the wall.
        private static Bounds TearBox(GameObject tear, Vector3 normal)
        {
            Transform t = tear.transform;
            Vector3 half = t.right * t.localScale.x * 0.45f + t.up * t.localScale.y * 0.45f;
            var b = new Bounds(t.position, Vector3.zero);
            b.Encapsulate(t.position + half);
            b.Encapsulate(t.position - half);
            b.Encapsulate(t.position + Vector3.Reflect(half, t.right.normalized));
            b.Encapsulate(t.position - Vector3.Reflect(half, t.right.normalized));
            b.Encapsulate(t.position + normal * 0.12f);
            return b;
        }

        /// <summary>
        /// Lays a tear on the face. On a box collider the tear stays inside the face (its centre moves in) and a tear larger
        /// than the face fills it, 94 % of its width and up to 90 % of its height: a stripped column. Else the corners shrink it.
        /// </summary>
        /// <summary>The narrowest face that tears: a door jamb or a wall's end (round 2 check, G11: a tear seen edge-on in a doorway).</summary>
        public const float NarrowestFace = 0.35f;

        private static bool PlaceTear(GameObject g, Collider struck, Vector3 point, Vector3 normal, float size)
        {
            Vector3 u = Vector3.Cross(Vector3.up, normal);
            if (u.sqrMagnitude < 0.01f) u = Vector3.Cross(Vector3.forward, normal);
            u.Normalize();
            Vector3 v = Vector3.Cross(normal, u);
            float sx = size, sy = size * Random.Range(1f, 1.3f);
            Vector3 centre = point;
            if (struck is BoxCollider)
            {
                Bounds b = struck.bounds;
                float halfU = Mathf.Abs(u.x) * b.extents.x + Mathf.Abs(u.y) * b.extents.y + Mathf.Abs(u.z) * b.extents.z;
                float halfV = Mathf.Abs(v.x) * b.extents.x + Mathf.Abs(v.y) * b.extents.y + Mathf.Abs(v.z) * b.extents.z;
                float cu = Vector3.Dot(b.center, u), cv = Vector3.Dot(b.center, v), pu = Vector3.Dot(point, u), pv = Vector3.Dot(point, v);
                if (halfU * 2f < NarrowestFace || halfV * 2f < NarrowestFace) return false;
                sx = Mathf.Min(sx, halfU * 2f * 0.94f);
                sy = Mathf.Min(sy * (sx < size ? 1.4f : 1f), halfV * 2f * 0.9f);
                float nu = Mathf.Clamp(pu, cu - halfU + sx * 0.5f, cu + halfU - sx * 0.5f);
                float nv = Mathf.Clamp(pv, cv - halfV + sy * 0.5f, cv + halfV - sy * 0.5f);
                centre = point + u * (nu - pu) + v * (nv - pv);
            }
            else
            {
                for (int tries = 0; tries < 4 && !CornersOn(struck, point, normal, u, v, sx * 0.42f); tries++) { sx *= 0.72f; sy *= 0.72f; }
            }
            g.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(-normal, v));
            g.transform.localScale = new Vector3(sx, sy, 1f);
            return true;
        }

        private static GameObject Slot(List<GameObject> ring, List<GameObject> spare, ref int next, int cap, string name, Material m)
        {
            GameObject g;
            if (ring.Count < cap)
            {
                g = null;
                while (spare.Count > 0 && g == null) { g = spare[spare.Count - 1]; spare.RemoveAt(spare.Count - 1); }
                if (g == null) g = MakeQuad(name);
                ring.Add(g);
            }
            else
            {
                g = ring[next];
                next = (next + 1) % cap;
                if (g == null)
                {
                    g = new GameObject(name);
                    g.AddComponent<MeshFilter>().sharedMesh = quad;
                    g.AddComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    ring[(next + cap - 1) % cap] = g;
                }
            }
            g.SetActive(true);
            g.GetComponent<MeshRenderer>().sharedMaterial = m;
            return g;
        }

        private static GameObject MakeQuad(string name)
        {
            var g = new GameObject(name);
            g.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = g.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            return g;
        }

        private static DebrisPiece MakeChunk(int layer, int variant)
        {
            var g = new GameObject("Spec_Chunk");
            g.layer = layer;
            g.AddComponent<MeshFilter>().sharedMesh = ChunkMeshes.Rock(variant % 4);
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = chunkMat;
            g.AddComponent<BoxCollider>();
            var body = g.AddComponent<Rigidbody>();
            body.mass = 0.4f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            return g.AddComponent<DebrisPiece>();
        }

        /// <summary>
        /// The loading screen (round 522): the spare pocks, tears and chunks of the level and the four tear meshes, made before the
        /// first wave or shot. They wait inactive. Returns the copies made.
        /// </summary>
        public static int Warm()
        {
            if (!SpectacleFx.Enabled) return 0;
            Ensure();
            for (int v = 0; v < TearMesh.Variants; v++) TearMesh.Get(v);
            int made = 0;
            while (sparePocks.Count + pocks.Count < WarmPocks) { GameObject g = MakeQuad("Spec_Pock"); g.SetActive(false); sparePocks.Add(g); made++; }
            while (spareTears.Count + tears.Count < WarmTears) { GameObject g = MakeQuad("Spec_Tear"); g.SetActive(false); spareTears.Add(g); made++; }
            if (chunkMat != null)
            {
                int layer = Breakables.DebrisLayer >= 0 ? Breakables.DebrisLayer : 0;
                while (spareChunks.Count + chunks.Count < WarmChunks)
                {
                    DebrisPiece piece = MakeChunk(layer, spareChunks.Count + chunks.Count);
                    piece.gameObject.SetActive(false);
                    spareChunks.Add(piece);
                    made++;
                }
            }
            WarmPath();
            return made;
        }

        /// <summary>The first mark of a load went down the path once at the load (WarmPath).</summary>
        public static bool PathWarm { get; private set; }

        // Round 548 (Bruno: "fix the first tear cost too"): after the load's warm-up, the first tear of a scene still cost 10 to 28 ms
        // in the editor (the pock 7.8, the overlap check 5.7, the dust 2.6, the chunks 3.3; the second tear 0.6 in all). What it paid
        // for once: the pock material of the surface, the first dust of the rig, the first chunk launched, the first overlap search,
        // and the code that CodeWarm cannot compile ahead (the generic tables). The load makes one whole mark (a pock, a tear of
        // stage 2 and its chunks, the dust) on a probe wall far under the level, then puts every object back: the cell, the pock,
        // the tear and the chunks go back to the spares, and the counts are as before.
        private static void WarmPath()
        {
            PathWarm = false;
            if (!SpectacleFx.Enabled || tearMats == null || chunkMat == null) return;
            foreach (GlorifiedBody.Combat.SurfaceKind kind in System.Enum.GetValues(typeof(GlorifiedBody.Combat.SurfaceKind))) PockFor(kind);
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            probe.name = "Spec_WarmProbe";
            probe.transform.SetPositionAndRotation(new Vector3(0f, -5000f, 0f), Quaternion.identity);
            probe.transform.localScale = new Vector3(4f, 4f, 0.5f);
            Physics.SyncTransforms();
            Collider c = probe.GetComponent<Collider>();
            int pocks0 = pocks.Count, tears0 = tears.Count, chunks0 = chunks.Count, log0 = TearLog.Count;
            int made0 = TearsMade, blocked0 = TearsBlocked, stage0 = MaxStage, pockNext0 = pockNext, tearNext0 = tearNext, chunkNext0 = chunkNext;
            Vector3 point = probe.transform.position + Vector3.back * 0.25f;
            try
            {
                if (IsRoom(c) && Tearable(c)) Hit(c, point, Vector3.back, 4);
            }
            finally
            {
                cells.Remove(Key(c, point));
                Return(pocks, sparePocks, pocks0);
                Return(tears, spareTears, tears0);
                for (int i = chunks.Count - 1; i >= chunks0; i--)
                {
                    DebrisPiece piece = chunks[i];
                    chunks.RemoveAt(i);
                    if (piece == null) continue;
                    piece.gameObject.SetActive(false);
                    spareChunks.Add(piece);
                }
                if (TearLog.Count > log0) TearLog.RemoveRange(log0, TearLog.Count - log0);
                TearsMade = made0;
                TearsBlocked = blocked0;
                MaxStage = stage0;
                pockNext = pockNext0;
                tearNext = tearNext0;
                chunkNext = chunkNext0;
                Object.Destroy(probe);
                PathWarm = true;
            }
        }

        private static void Return(List<GameObject> ring, List<GameObject> spare, int keep)
        {
            for (int i = ring.Count - 1; i >= keep; i--)
            {
                GameObject g = ring[i];
                ring.RemoveAt(i);
                if (g == null) continue;
                g.SetActive(false);
                spare.Add(g);
            }
        }

        /// <summary>
        /// Lays the quad on the face. A corner off the face (the edge of a column, a door frame) shrinks the quad, at most
        /// four times, so a tear does not hang in the air past an edge.
        /// </summary>
        private static void Place(GameObject g, Collider struck, Vector3 point, Vector3 normal, float size, float lift)
        {
            Vector3 u = Vector3.Cross(Vector3.up, normal);
            if (u.sqrMagnitude < 0.01f) u = Vector3.Cross(Vector3.forward, normal);
            u.Normalize();
            Vector3 v = Vector3.Cross(normal, u);
            float s = size;
            for (int tries = 0; tries < 4; tries++)
            {
                if (CornersOn(struck, point, normal, u, v, s * 0.42f)) break;
                s *= 0.72f;
            }
            g.transform.SetPositionAndRotation(point + normal * lift, Quaternion.LookRotation(-normal, v) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            g.transform.localScale = new Vector3(s, s, 1f);
        }

        private static bool CornersOn(Collider struck, Vector3 point, Vector3 normal, Vector3 u, Vector3 v, float half)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = point + u * ((i & 1) == 0 ? -half : half) + v * ((i & 2) == 0 ? -half : half);
                var ray = new Ray(corner + normal * 0.08f, -normal);
                if (!struck.Raycast(ray, out RaycastHit hit, 0.2f)) return false;
                if (Vector3.Dot(hit.normal, normal) < 0.9f) return false;
            }
            return true;
        }

        /// <summary>Loose pieces of the facing: they fall from the wall, settle and stay (the oldest goes past ChunkCap).</summary>
        public static void DropChunks(Vector3 point, Vector3 normal, int count)
        {
            Ensure();
            if (chunkMat == null) return;
            int layer = Breakables.DebrisLayer >= 0 ? Breakables.DebrisLayer : 0;
            for (int i = 0; i < count; i++)
            {
                DebrisPiece piece;
                if (chunks.Count < ChunkCap)
                {
                    piece = null;
                    while (spareChunks.Count > 0 && piece == null) { piece = spareChunks[spareChunks.Count - 1]; spareChunks.RemoveAt(spareChunks.Count - 1); }
                    if (piece == null) piece = MakeChunk(layer, chunks.Count);
                    chunks.Add(piece);
                }
                else
                {
                    piece = chunks[chunkNext];
                    chunkNext = (chunkNext + 1) % ChunkCap;
                    if (piece == null) continue;
                }
                float size = Random.Range(0.06f, 0.15f);
                piece.gameObject.SetActive(true);
                piece.transform.localScale = new Vector3(size * Random.Range(0.8f, 1.4f), size * Random.Range(0.4f, 0.8f), size);
                Vector3 at = point + normal * 0.08f + Random.insideUnitSphere * 0.08f;
                piece.transform.SetPositionAndRotation(at, Random.rotation);
                Vector3 velocity = normal * Random.Range(0.8f, 2.4f) + Random.insideUnitSphere * 0.8f + Vector3.up * 0.4f;
                piece.Launch(velocity, Random.insideUnitSphere * 10f);
            }
        }

        /// <summary>
        /// An explosion or a pressure wave scours the walls near it: rays from the centre in a ring and down at a slant; each
        /// static surface they reach in the radius takes a hit of the weight (a tear, at once or in the next frames: HitSoon).
        /// Returns the room surfaces hit.
        /// </summary>
        public static int Blast(Vector3 centre, float radius, int weight, int rays = 16)
        {
            if (!SpectacleFx.Enabled) return 0;
            int hit = 0;
            for (int i = 0; i < rays; i++)
            {
                float a = i * Mathf.PI * 2f / rays + Random.Range(-0.1f, 0.1f);
                float down = (i % 3) * 0.25f;
                var dir = new Vector3(Mathf.Cos(a), -down + 0.1f, Mathf.Sin(a)).normalized;
                if (!Physics.Raycast(centre, dir, out RaycastHit h, radius, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) continue;
                if (!IsRoom(h.collider)) continue;
                int w = Mathf.Max(1, Mathf.RoundToInt(weight * (1f - h.distance / radius * 0.6f)));
                HitSoon(h.collider, h.point, h.normal, w);
                hit++;
            }
            return hit;
        }
    }
}
