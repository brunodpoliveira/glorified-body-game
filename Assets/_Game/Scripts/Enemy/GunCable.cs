using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The power cable of the Guard laser rifle (T66, round 447: "the cable should be a physics object"). A chain of the
    /// 6 cm link model from the rifle's "cable" point (the plug on the butt) to the socket of the battery pack on the
    /// holder's back. The chain is a verlet rope: each joint has inertia and gravity, each link keeps its length, the
    /// floor and a capsule round the holder's torso push the joints out. A rope of rigid bodies and joints between two
    /// animated ends shakes and breaks loose (the gun moves by code each frame), so the rope is solved here, after the
    /// gun takes its pose (EnemyGun runs at 30). The links are drawn at the joints in world space.
    /// When the two ends are farther apart than the cable reaches (the gun falls from his hands, he dies), the plug pops
    /// out of the rifle and the cable hangs from the pack (PROPOSED). Numbers PROPOSED.
    /// The holder is the T70 Guard soldier (round 468): the socket is on the port of his own battery pack (the guard_pack mesh,
    /// InvectorEnemyFactory.ModelPort). A holder with no pack mesh gets a PLACEHOLDER pack on his back.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public sealed class GunCable : MonoBehaviour
    {
        [Tooltip("The rifle's cable point: the plug on the butt (the gun's child \"cable\").")]
        [SerializeField] private Transform plug;
        [Tooltip("The socket of the battery pack on the holder's back. Without one the cable hangs from the plug.")]
        [SerializeField] private Transform socket;
        [Tooltip("The holder's torso for the push-out: the hips and the upper chest (or none).")]
        [SerializeField] private Transform torsoLow, torsoHigh;
        [SerializeField] private float torsoRadius = 0.17f;
        [SerializeField] private Mesh linkMesh;
        [SerializeField] private Material linkMaterial;
        [Tooltip("The length of one link in metres (the model: 6 cm, its origin at its back end, its length along +z).")]
        [SerializeField] private float linkLength = 0.06f;
        [SerializeField] private int links = 25;
        [SerializeField] private float linkRadius = 0.0118f;
        [SerializeField, Range(0.8f, 1f)] private float damping = 0.93f;
        [SerializeField] private int iterations = 20;

        private Vector3[] now, before;
        private Transform[] drawn;
        private Transform holder;
        private bool released;
        private float floorY = float.NegativeInfinity, floorAt = -1f;
        private int floorMask;
        private static readonly Vector3 Gravity = new Vector3(0f, -9.81f, 0f);

        /// <summary>The plug popped out of the rifle (the ends were too far apart).</summary>
        public bool Released => released;
        public int Links => links;
        public float LinkLength => linkLength;
        public Transform Plug => plug;
        public Transform Socket => socket;
        public Transform TorsoLow => torsoLow;
        public Transform TorsoHigh => torsoHigh;
        public float TorsoRadius => torsoRadius;
        /// <summary>The joints in world space: 0 at the plug, Links at the socket.</summary>
        public Vector3[] Joints => now;

        /// <summary>The factory's setup (InvectorEnemyFactory, editor) or a test's.</summary>
        public void Bind(Transform plugPoint, Transform socketPoint, Transform low, Transform high, Mesh mesh, Material material, int count, float length)
        {
            plug = plugPoint;
            socket = socketPoint;
            torsoLow = low;
            torsoHigh = high;
            linkMesh = mesh;
            linkMaterial = material;
            links = Mathf.Max(2, count);
            linkLength = length;
        }

        /// <summary>The mesh and the material only (StockWeapons: the weapon prefab carries them for the factory).</summary>
        public Mesh LinkMesh => linkMesh;
        public Material LinkMaterial => linkMaterial;
        public void SetLook(Mesh mesh, Material material, int count, float length)
        {
            linkMesh = mesh;
            linkMaterial = material;
            links = Mathf.Max(2, count);
            linkLength = length;
        }

        private void Start()
        {
            if (plug == null) { enabled = false; return; }
            now = new Vector3[links + 1];
            before = new Vector3[links + 1];
            Lay();
            lastPlug = plug.position;
            lastSocket = socket != null ? socket.position : now[links];
            // The links live under the pack (they leave with the holder), drawn in world space.
            holder = new GameObject("Cable").transform;
            holder.SetParent(socket != null ? socket : transform, false);
            drawn = new Transform[links];
            if (linkMesh != null && linkMesh.isReadable) MakeOneMesh();
            else if (linkMesh != null)
                for (int i = 0; i < links; i++)
                {
                    var link = new GameObject($"link_{i:00}");
                    link.layer = gameObject.layer;
                    link.transform.SetParent(holder, false);
                    link.AddComponent<MeshFilter>().sharedMesh = linkMesh;
                    link.AddComponent<MeshRenderer>().sharedMaterial = linkMaterial;
                    drawn[i] = link.transform;
                }
            Draw();
        }

        private Vector3 lastPlug, lastSocket;
        // The move of the two ends in the last step, and its time: the speed a joint had against the holder.
        private Vector3 lastMove0, lastMoveEnd;
        private float lastStep = -1f;

        private void LateUpdate()
        {
            if (now == null) return;
            // A jump of an end (a teleport, a load): the cable lies down again from the new ends, with no swing.
            Vector3 s = socket != null ? socket.position : now[links];
            if (!released && ((plug.position - lastPlug).sqrMagnitude > 0.36f || (s - lastSocket).sqrMagnitude > 0.36f)) { Lay(); lastPlug = plug.position; lastSocket = s; }
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            // Small steps: a fast turn of the holder (the aim) must not throw the cable into a loop (2026-11-26, the first bot run).
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 4);
            if (dt > 0f) for (int k = 0; k < steps; k++) Step(dt / steps, (k + 1f) / steps);
            lastPlug = plug.position;
            lastSocket = s;
            Draw();
        }

        /// <summary>The first shape: a sag under the straight line, as long as the cable.</summary>
        private void Lay()
        {
            Vector3 a = plug.position, b = socket != null ? socket.position : a + Vector3.down * links * linkLength;
            float straight = Vector3.Distance(a, b), length = links * linkLength;
            float sag = straight < length ? Mathf.Sqrt(Mathf.Max(0f, length * length - straight * straight)) * 0.5f : 0f;
            for (int i = 0; i <= links; i++)
            {
                float t = (float)i / links;
                now[i] = before[i] = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
            }
            lastMove0 = lastMoveEnd = Vector3.zero;
            lastStep = -1f;
            // The curve has links of unequal length (33 % in the offline model): the sweeps settle it before the first frame.
            for (int k = 0; k < 120; k++) Sweep(socket != null);
            for (int i = 0; i <= links; i++) before[i] = now[i];
        }

        /// <summary>One step of the rope. The ends move from their last places to the new ones over the steps of a frame (t 0 to 1).</summary>
        private void Step(float dt, float t)
        {
            int last = links;
            bool pinnedEnd = socket != null;
            Vector3 was0 = now[0], wasLast = now[last];
            if (pinnedEnd) now[last] = Vector3.Lerp(lastSocket, socket.position, t);
            if (!released && pinnedEnd && Vector3.Distance(plug.position, now[last]) > links * linkLength * 1.3f)
            {
                released = true; // the plug pops out of the rifle: from now on the free end falls
                RunTelemetryEvent();
            }
            if (!released) now[0] = Vector3.Lerp(lastPlug, plug.position, t);
            Floor();
            Vector3 g = Gravity * dt * dt;
            int first = released ? 0 : 1, end = pinnedEnd ? last - 1 : last;
            // The damping takes only the swing against the holder's own motion (the speed of the two ends along the cable).
            // A damping against the world made the cable trail behind a running man like a flag (2026-11-26, the bot's walk).
            Vector3 v0 = released ? Vector3.zero : now[0] - was0, vLast = pinnedEnd ? now[last] - wasLast : Vector3.zero;
            if (released) v0 = vLast;
            if (!pinnedEnd) vLast = v0;
            // The swing of a joint is its last move less the move the ends gave it in that same step, scaled to this
            // step's time. The ends' move of THIS step went in its place before (2026-11-26): after a long frame (a shot
            // of the bot, 0.1 to 0.3 s, the holder 0.5 m on) the whole carry of that frame stayed in the joints as their
            // own speed and the cable flew out at the height of the pack (the walk checks, 0.6 to 26 % of stretch).
            float ratio = lastStep > 0f ? dt / lastStep : 1f;
            float keep = Mathf.Pow(damping, dt * 120f); // the damping is for a step of 1/120 s, at any frame rate
            for (int i = first; i <= end; i++)
            {
                float along = (float)i / last;
                Vector3 p = now[i], carried = Vector3.Lerp(v0, vLast, along), carriedBefore = Vector3.Lerp(lastMove0, lastMoveEnd, along);
                now[i] += carried + (p - before[i] - carriedBefore) * (keep * ratio) + g;
                before[i] = p;
            }
            lastMove0 = v0;
            lastMoveEnd = vLast;
            lastStep = dt;
            if (!released) before[0] = now[0];
            if (pinnedEnd) before[last] = now[last];
            for (int k = 0; k < iterations; k++)
            {
                Collide(first, end); // the push-out first, the lengths last: the links keep their length
                Sweep(pinnedEnd);
            }
        }

        /// <summary>One sweep: each link to its length, one after the other. The plug (until it pops out) and the socket stay.</summary>
        private void Sweep(bool pinnedEnd)
        {
            int last = links;
            for (int i = 0; i < last; i++)
            {
                Vector3 d = now[i + 1] - now[i];
                float len = d.magnitude;
                if (len < 1e-6f) continue;
                Vector3 fix = d * ((len - linkLength) / len);
                bool lockA = i == 0 && !released, lockB = i + 1 == last && pinnedEnd;
                if (lockA && lockB) continue;
                if (lockA) now[i + 1] -= fix;
                else if (lockB) now[i] += fix;
                else { now[i] += fix * 0.5f; now[i + 1] -= fix * 0.5f; }
            }
        }

        /// <summary>The floor under the middle of the cable, read four times a second.</summary>
        private void Floor()
        {
            if (Time.time - floorAt < 0.25f) return;
            floorAt = Time.time;
            Vector3 mid = now[links / 2];
            if (floorMask == 0)
            {
                floorMask = Physics.DefaultRaycastLayers;
                foreach (string layer in new[] { "Enemy", "Player", "BodyPart", "Debris" })
                    if (LayerMask.NameToLayer(layer) is int n && n >= 0) floorMask &= ~(1 << n);
            }
            floorY = Physics.Raycast(mid + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4f, floorMask, QueryTriggerInteraction.Ignore)
                ? hit.point.y : float.NegativeInfinity;
        }

        private void Collide(int first, int end)
        {
            bool torso = torsoLow != null && torsoHigh != null;
            Vector3 a = torso ? torsoLow.position : Vector3.zero, b = torso ? torsoHigh.position : Vector3.zero;
            Vector3 ab = b - a;
            float abLen2 = Mathf.Max(1e-6f, ab.sqrMagnitude), r = torsoRadius + linkRadius;
            for (int i = first; i <= end; i++)
            {
                Vector3 p = now[i];
                if (p.y < floorY + linkRadius) p.y = floorY + linkRadius;
                if (torso)
                {
                    Vector3 c = a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / abLen2);
                    Vector3 off = p - c;
                    float d = off.magnitude;
                    if (d < r) p = c + (d > 1e-5f ? off / d : Vector3.up) * r;
                }
                now[i] = p;
            }
        }

        // Round 475: the 25 links were 25 objects, each drawn in the depth pass, the colour pass and every shadow map that reached it
        // (over 100 draws for each laser soldier). Now one mesh holds every link, rebuilt in the holder's space each frame: one draw a pass.
        private Mesh joined;
        private Vector3[] linkVerts, linkNormals, outVerts, outNormals;
        private Vector4[] linkTangents, outTangents;

        private void MakeOneMesh()
        {
            linkVerts = linkMesh.vertices;
            linkNormals = linkMesh.normals;
            linkTangents = linkMesh.tangents;
            Vector2[] uv = linkMesh.uv;
            int[] tris = linkMesh.triangles;
            int nv = linkVerts.Length;
            outVerts = new Vector3[nv * links];
            outNormals = linkNormals.Length == nv ? new Vector3[nv * links] : null;
            outTangents = linkTangents.Length == nv ? new Vector4[nv * links] : null;
            var allUv = uv.Length == nv ? new Vector2[nv * links] : null;
            var allTris = new int[tris.Length * links];
            for (int i = 0; i < links; i++)
            {
                if (allUv != null) System.Array.Copy(uv, 0, allUv, i * nv, nv);
                for (int k = 0; k < tris.Length; k++) allTris[i * tris.Length + k] = tris[k] + i * nv;
            }
            joined = new Mesh { name = "cable_links" };
            joined.indexFormat = nv * links > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            joined.MarkDynamic();
            joined.vertices = outVerts;
            if (allUv != null) joined.uv = allUv;
            joined.triangles = allTris;
            var go = new GameObject("links");
            go.layer = gameObject.layer;
            go.transform.SetParent(holder, false);
            go.AddComponent<MeshFilter>().sharedMesh = joined;
            go.AddComponent<MeshRenderer>().sharedMaterial = linkMaterial;
            Debug.Log($"[GunCable] {name}: one mesh of {links} links, {nv * links} vertices");
        }

        private void DrawOneMesh()
        {
            Vector3 up = socket != null ? socket.up : Vector3.up;
            Quaternion turn = Quaternion.identity;
            Matrix4x4 toHolder = holder.worldToLocalMatrix;
            int nv = linkVerts.Length;
            for (int i = 0; i < links; i++)
            {
                Vector3 dir = now[i + 1] - now[i];
                if (dir.sqrMagnitude < 1e-10f) dir = Vector3.down;
                turn = i == 0 ? Quaternion.LookRotation(dir, Mathf.Abs(Vector3.Dot(dir.normalized, up)) > 0.95f ? Vector3.forward : up)
                              : Quaternion.FromToRotation(turn * Vector3.forward, dir) * turn;
                Matrix4x4 m = toHolder * Matrix4x4.TRS(now[i], turn, Vector3.one);
                int o = i * nv;
                for (int k = 0; k < nv; k++)
                {
                    outVerts[o + k] = m.MultiplyPoint3x4(linkVerts[k]);
                    if (outNormals != null) outNormals[o + k] = m.MultiplyVector(linkNormals[k]).normalized;
                    if (outTangents != null)
                    {
                        Vector4 tg = linkTangents[k];
                        Vector3 d = m.MultiplyVector(new Vector3(tg.x, tg.y, tg.z)).normalized;
                        outTangents[o + k] = new Vector4(d.x, d.y, d.z, tg.w);
                    }
                }
            }
            joined.vertices = outVerts;
            if (outNormals != null) joined.normals = outNormals;
            if (outTangents != null) joined.tangents = outTangents;
            joined.RecalculateBounds();
        }

        private void Draw()
        {
            if (joined != null) { DrawOneMesh(); return; }
            if (drawn == null) return;
            Vector3 up = socket != null ? socket.up : Vector3.up;
            Quaternion turn = Quaternion.identity;
            bool first = true;
            for (int i = 0; i < links; i++)
            {
                if (drawn[i] == null) continue;
                Vector3 dir = now[i + 1] - now[i];
                if (dir.sqrMagnitude < 1e-10f) dir = Vector3.down;
                // Each link turns from the one before it: no flips of the ribs along the cable.
                turn = first ? Quaternion.LookRotation(dir, Mathf.Abs(Vector3.Dot(dir.normalized, up)) > 0.95f ? Vector3.forward : up)
                             : Quaternion.FromToRotation(turn * Vector3.forward, dir) * turn;
                first = false;
                drawn[i].SetPositionAndRotation(now[i], turn);
                Vector3 s = holder.lossyScale;
                drawn[i].localScale = new Vector3(1f / Mathf.Max(1e-4f, s.x), 1f / Mathf.Max(1e-4f, s.y), 1f / Mathf.Max(1e-4f, s.z));
            }
        }

        private void RunTelemetryEvent() => GlorifiedBody.DebugTools.RunTelemetry.Event("cable_released", name);
    }
}
