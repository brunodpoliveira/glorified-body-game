using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Characters;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The street walk and the draw of a men in black agent (CANON rounds 431, 443): on the street every agent carries a long flat
    /// florist box of roses (round 431: as the T-800 carries the shotgun in Terminator 2), in the carry of P2 (round 433): across the
    /// front at the belt, in both hands. The fight starts with the draw: he
    /// stops, brings the box round, it bursts open, the roses fly as debris, the weapon comes out. The draw is the telegraph of the
    /// fight start (rounds 431 item 3, 443 item 4): no aim starts before it ends (DummyShooter.Sheathed).
    /// - Street: unaware, he walks between his street points (or back and forth along his facing) at a walk.
    /// - Drawing: from his first alert (sight, a hurt, a call) for DrawSeconds: he stands, the box opens at OpenAt.
    /// - Drawn: the fight (SoldierBrain moves him, DummyShooter and AgentPower attack).
    /// The box: the T69 model at Resources/Agents/PF_rose_box (BoxResource, AgentStreetAssets.BuildRoseBox). Its root is the carry
    /// point (the long side along +z, the lid up); the child "Lid" flies off at the draw; the children whose names start with "Rose"
    /// fly out as debris. Without that prefab a grey placeholder box stands in. AgentLook changes the street look to the battle look
    /// in the frame the box opens.
    /// The Warspite gauntlets travel in the box (round 431): hideWeaponUntilDraw hides the mesh named "*_prop_0" until the box opens.
    /// Numbers PROPOSED.
    /// </summary>
    [RequireComponent(typeof(DummyShooter))]
    public sealed class AgentDraw : MonoBehaviour
    {
        public enum Phase { Street, Drawing, Drawn }

        public const string BoxResource = "Agents/PF_rose_box";
        public const float DrawSeconds = 1.0f;   // from his alert to the weapon out, PROPOSED
        public const float OpenAt = 0.35f;       // s into the draw: the box bursts
        public const int Roses = 12;
        public const float RoseSpeed = 4.5f;      // m/s, PROPOSED
        public const float StreetLeg = 4f;        // m each way of his street walk when no points are set
        public const float StreetPause = 1.5f;    // s at each end
        public static readonly Vector3 BoxSize = new Vector3(0.28f, 0.11f, 0.95f); // the placeholder: a long flat florist box
        // The carry of P2 (CANON round 433, renders/selected/act2/characters/warspite_street_carry_P2.png): across the front at the belt,
        // the near end out to his right and forward, the far end at his left hip. His hands hold it (AgentLook).
        public static readonly Vector3 CarryAt = new Vector3(0.08f, 1.10f, 0.30f); // the middle of the box from his feet, in his frame, metres
        public static readonly Quaternion CarryTurn = Quaternion.LookRotation(new Vector3(0.966f, 0f, 0.259f)); // the long side (+z) to his right, 15 degrees forward

        [Tooltip("The Warspite gauntlets travel in the box (round 431): hidden until the draw.")]
        public bool hideWeaponUntilDraw;
        [Tooltip("The street walk: the points he walks between, unaware. Empty: back and forth along his facing.")]
        public Vector3[] streetPoints = new Vector3[0];
        [Tooltip("Off: he stands on the street (a test, a script).")]
        public bool walkTheStreet = true;

        public Phase Current { get; private set; } = Phase.Street;
        public float DrawStartedAt { get; private set; } = -1f;
        public float DrawnAt { get; private set; } = -1f;
        public float OpenedAt { get; private set; } = -1f;
        public int RosesThrown { get; private set; }
        public bool BoxIsPlaceholder { get; private set; }
        public GameObject Box { get; private set; }
        public float StreetDistance { get; private set; }
        public bool WeaponShown => weapon.Count == 0 || weapon[0].enabled;
        public string DrawReason { get; private set; } = "";

        private DummyShooter gun;
        private SoldierBrain brain;
        private IEnemyBody body;
        private Health health;
        private readonly List<Renderer> weapon = new List<Renderer>();
        private readonly List<Transform> roses = new List<Transform>();
        private Transform lid;
        private int leg;
        private Vector3 home;
        private float nextLeg;
        private Vector3 lastPos;

        private void Awake()
        {
            gun = GetComponent<DummyShooter>();
            brain = GetComponent<SoldierBrain>();
            body = GetComponent<IEnemyBody>();
            health = GetComponent<Health>();
            gun.Sheathed = true;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                if (r.name.EndsWith("_prop_0")) weapon.Add(r);
            if (hideWeaponUntilDraw) foreach (Renderer r in weapon) r.enabled = false;
        }

        private void Start()
        {
            home = transform.position;
            lastPos = transform.position;
            nextLeg = Time.time + 0.5f;
            MakeBox();
        }

        private void Update()
        {
            if (health != null && health.IsDead)
            {
                if (Current != Phase.Drawn) DropBox(open: false);
                return;
            }
            switch (Current)
            {
                case Phase.Street:
                    gun.Sheathed = true;
                    if (brain != null && brain.Alerted) { BeginDraw(brain.AlertReason); break; }
                    if (health != null && health.CurrentHealth < health.MaxHealth) { BeginDraw("hurt"); break; }
                    Walk();
                    break;
                case Phase.Drawing:
                    gun.Sheathed = true;
                    float t = Time.time - DrawStartedAt;
                    FaceHer();
                    if (Box != null && OpenedAt < 0f) BringRound(Mathf.Clamp01(t / OpenAt));
                    if (t >= OpenAt && OpenedAt < 0f) Open();
                    if (t >= DrawSeconds)
                    {
                        Current = Phase.Drawn;
                        DrawnAt = Time.time;
                        gun.Sheathed = false;
                        RunTelemetry.Event("agent_drawn", name);
                    }
                    break;
                case Phase.Drawn:
                    gun.Sheathed = false;
                    break;
            }
        }

        /// <summary>The fight starts: he stops and draws. A second call does nothing.</summary>
        public void BeginDraw(string reason)
        {
            if (Current != Phase.Street) return;
            Current = Phase.Drawing;
            DrawStartedAt = Time.time;
            DrawReason = reason ?? "";
            gun.Sheathed = true;
            if (brain != null && brain.enabled) brain.Hold(DrawSeconds); // he stands while he draws
            if (brain == null || brain.enabled) body?.Stop();
            RunTelemetry.Event("agent_draw", $"{name}:{DrawReason}");
        }

        // ── The street walk ──────────────────────────────────────────

        private void Walk()
        {
            float step = Vector3.Distance(lastPos, transform.position);
            if (step < 1f) StreetDistance += step; // a teleport is no walk
            lastPos = transform.position;
            if (!walkTheStreet || body == null || (brain != null && brain.ScriptHeld)) return;
            if (Time.time < nextLeg) return;
            Vector3 goal = streetPoints != null && streetPoints.Length > 0 ? streetPoints[leg % streetPoints.Length] : home + LegOffset();
            body.MoveTo(goal, MoveSpeed.Walk);
            leg++;
            // The next leg after the walk and a pause (the walk speed of the vendor set is about 1.2 m/s).
            nextLeg = Time.time + Vector3.Distance(transform.position, goal) / 1.2f + StreetPause;
        }

        private Vector3 startForward;
        private bool forwardSet;
        private Vector3 LegOffset()
        {
            if (!forwardSet) { startForward = transform.forward; forwardSet = true; }
            return startForward * (leg % 2 == 0 ? StreetLeg : 0f);
        }

        private void FaceHer()
        {
            Transform her = gun.Hunted;
            if (her == null || body == null) return;
            Vector3 to = her.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) body.Face(to.normalized);
        }

        // ── The box ──────────────────────────────────────────────────

        private Transform chest;
        private Vector3 carryLocal;
        private Quaternion carryRot;

        private void MakeBox()
        {
            Animator animator = GetComponentInChildren<Animator>();
            chest = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Chest) : null;
            if (chest == null && animator != null && animator.isHuman) chest = animator.GetBoneTransform(HumanBodyBones.Spine);
            GameObject model = Resources.Load<GameObject>(BoxResource);
            BoxIsPlaceholder = model == null;
            Box = model != null ? Instantiate(model) : Placeholder();
            Box.name = "RoseBox";
            Transform parent = chest != null ? chest : transform;
            Vector3 at = transform.position + transform.rotation * CarryAt; // then it rides on his chest bone
            Box.transform.SetPositionAndRotation(at, transform.rotation * CarryTurn);
            Box.transform.SetParent(parent, true);
            carryLocal = Box.transform.localPosition;
            carryRot = Box.transform.localRotation;
            int layer = gameObject.layer;
            foreach (Transform t in Box.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            foreach (Collider c in Box.GetComponentsInChildren<Collider>(true)) c.enabled = false; // carried: no collision with him or her
            lid = Box.transform.Find("Lid");
            foreach (Transform t in Box.GetComponentsInChildren<Transform>(true)) if (t != Box.transform && t.name.StartsWith("Rose")) roses.Add(t);
        }

        /// <summary>The grey box of the placeholder: a long flat box, a lid, and Roses roses inside (a red head on a green stem).</summary>
        private static GameObject Placeholder()
        {
            var root = new GameObject("RoseBox");
            Material white = Mat(new Color(0.86f, 0.85f, 0.82f)), ribbon = Mat(new Color(0.55f, 0.05f, 0.08f));
            Material red = Mat(new Color(0.62f, 0.03f, 0.06f)), green = Mat(new Color(0.12f, 0.3f, 0.12f));
            Part(root.transform, "Base", PrimitiveType.Cube, new Vector3(0f, -BoxSize.y * 0.25f, 0f), new Vector3(BoxSize.x, BoxSize.y * 0.5f, BoxSize.z), white);
            GameObject lid = Part(root.transform, "Lid", PrimitiveType.Cube, new Vector3(0f, BoxSize.y * 0.25f, 0f), new Vector3(BoxSize.x + 0.01f, BoxSize.y * 0.5f, BoxSize.z + 0.01f), white);
            Part(lid.transform, "Ribbon", PrimitiveType.Cube, Vector3.zero, new Vector3(1.02f, 1.05f, 0.06f), ribbon, local: true);
            for (int i = 0; i < Roses; i++)
            {
                float z = Mathf.Lerp(-BoxSize.z * 0.35f, BoxSize.z * 0.35f, (i % 6) / 5f);
                float x = (i < 6 ? -1f : 1f) * BoxSize.x * 0.2f;
                var rose = new GameObject("Rose_" + i);
                rose.transform.SetParent(root.transform, false);
                rose.transform.localPosition = new Vector3(x, 0f, z);
                Part(rose.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 0f, 0.13f), new Vector3(0.055f, 0.055f, 0.07f), red);
                Part(rose.transform, "Stem", PrimitiveType.Cylinder, new Vector3(0f, 0f, -0.04f), new Vector3(0.008f, 0.16f, 0.008f), green, rotX: 90f);
            }
            return root;
        }

        private static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 at, Vector3 size, Material m, bool local = false, float rotX = 0f)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.transform.localRotation = Quaternion.Euler(rotX, 0f, 0f);
            g.transform.localScale = size;
            Renderer r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return g;
        }

        private static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
        private static Material Mat(Color c)
        {
            if (mats.TryGetValue(c, out Material m) && m != null) return m;
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(s) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            mats[c] = m;
            return m;
        }

        /// <summary>The box comes round from under his arm to the front of his chest, across, ready to open.</summary>
        private void BringRound(float k)
        {
            if (Box == null || Box.transform.parent == null) return;
            Transform p = Box.transform.parent;
            Vector3 front = transform.position + Vector3.up * (Body.ChestHeight - 0.15f) + transform.forward * 0.45f;
            Vector3 carried = p.TransformPoint(carryLocal);
            float e = k * k * (3f - 2f * k);
            Box.transform.position = Vector3.Lerp(carried, front, e);
            Box.transform.rotation = Quaternion.Slerp(p.rotation * carryRot, transform.rotation * Quaternion.Euler(0f, 90f, 0f), e);
        }

        /// <summary>The box bursts: the lid flies, the roses fly out as debris, the box falls, the weapon is out.</summary>
        private void Open()
        {
            OpenedAt = Time.time;
            foreach (Renderer r in weapon) r.enabled = true;
            if (Box == null) return;
            Vector3 up = Vector3.up, fwd = transform.forward;
            if (lid != null) Fly(lid, up * 3.5f + fwd * 1.5f + Random.insideUnitSphere, 0.25f);
            foreach (Transform rose in roses)
            {
                Vector3 v = (up * Random.Range(0.6f, 1.2f) + Random.insideUnitSphere * 0.9f + fwd * 0.3f).normalized * RoseSpeed * Random.Range(0.6f, 1.2f);
                Fly(rose, v, 0.03f);
                RosesThrown++;
            }
            DropBox(open: true);
            try { GlorifiedBody.Audio.Sfx.Play(GlorifiedBody.Audio.Sfx.Throw, transform.position + Vector3.up, 0.8f); } catch (System.Exception) { }
            RunTelemetry.Event("agent_box_open", $"{name}:{RosesThrown} roses");
        }

        private void DropBox(bool open)
        {
            if (Box == null || Box.transform.parent == null) return;
            Box.transform.SetParent(null, true);
            if (!open)
            {
                Fly(Box.transform, Vector3.down * 0.5f, 0.6f);
                return;
            }
            Fly(Box.transform, transform.forward * 1.2f + Vector3.up * 0.8f, 0.5f);
        }

        /// <summary>A piece of the box or a rose as debris: free, a body, a collider, on the debris layer, thrown.</summary>
        private static void Fly(Transform piece, Vector3 velocity, float mass)
        {
            piece.SetParent(null, true);
            int debris = GlorifiedBody.Destruction.Breakables.DebrisLayer;
            foreach (Transform t in piece.GetComponentsInChildren<Transform>(true)) if (debris >= 0) t.gameObject.layer = debris;
            bool any = false;
            foreach (Collider c in piece.GetComponentsInChildren<Collider>(true)) { c.enabled = true; any = true; }
            if (!any) piece.gameObject.AddComponent<BoxCollider>();
            // Only the root of the piece keeps a collider body: the primitives' own colliders stay as its compound.
            Rigidbody body = piece.TryGetComponent(out Rigidbody had) ? had : piece.gameObject.AddComponent<Rigidbody>();
            body.mass = mass;
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.linearVelocity = velocity;
            body.angularVelocity = Random.insideUnitSphere * 8f;
        }
    }
}
