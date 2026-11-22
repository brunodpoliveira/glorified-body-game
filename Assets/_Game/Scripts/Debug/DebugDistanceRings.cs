using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using GlorifiedBody.Enemy;
using GlorifiedBody.Systems;

namespace GlorifiedBody.DebugTools
{
    /// <summary>
    /// The distance ruler (Bruno, rounds 383 and 384: "Debug rings"). F11 shows and hides two rings flat on the floor around
    /// Lucy: the nearest cover spot (SoldierBrain.MinCoverRange) and the nearest spot of a team (SoldierBrain.MinTeamRange). Since
    /// round 385 both are 3 m, the line between cover and melee: then one ring, "3 m: cover / melee". The radii come from SoldierBrain each frame: when the rules change, the rings follow. Each soldier that holds or
    /// walks to a cover spot gets a small ring on that spot, a thin line from him to it, and a label (low or corner, and the
    /// distance from her). LineRenderers and TextMeshes, unlit, no shadow, no collider: the fixed cameras see them, and they
    /// change no physics, NavMesh or camera rule. Off at start. Only in dev (GameBuild.Dev): a release build makes no ruler.
    /// F-keys are reserved and never rebound.
    /// </summary>
    public sealed class DebugDistanceRings : MonoBehaviour
    {
        public const KeyCode ToggleKey = KeyCode.F11; // F11 left with the look test rooms (2026-11-16)

        private const int RingPoints = 96;
        private const int MarkerPoints = 24;
        private const float Lift = 0.03f;          // m above her feet: on the floor, not in it
        private const float RingWidth = 0.05f;
        private const float MarkerRadius = 0.3f;
        private const float MarkerWidth = 0.04f;
        private const float LinkWidth = 0.02f;
        private const float LabelLift = 0.15f;
        private const float SoldierRefresh = 0.5f; // s between two searches for the soldiers

        private static readonly Color CoverColour = new Color(1f, 0.85f, 0.1f);  // yellow
        private static readonly Color TeamColour = new Color(0.2f, 0.9f, 1f);    // cyan
        private static readonly Color MarkerColour = new Color(1f, 0.25f, 0.85f); // magenta

        public static DebugDistanceRings Instance { get; private set; }

        public bool Visible { get; private set; }
        /// <summary>The cover markers drawn in the last frame.</summary>
        public int MarkerCount { get; private set; }
        public static float CoverRadius => SoldierBrain.MinCoverRange;
        public static float TeamRadius => SoldierBrain.MinTeamRange;
        /// <summary>The two ranges are one line (round 385: 3 m): one ring, "3 m: cover / melee".</summary>
        public static bool OneRing => Mathf.Abs(CoverRadius - TeamRadius) < 0.01f;

        private Transform root;
        private LineRenderer[] rings;
        private TextMesh[] ringLabels;
        private readonly List<Marker> markers = new List<Marker>();
        private readonly List<SoldierBrain> soldiers = new List<SoldierBrain>();
        private float nextRefresh;
        private Transform player;
        private Vector3 centre;
        private Material coverMat, teamMat, markerMat;
        private Font font;

        private sealed class Marker
        {
            public LineRenderer ring, link;
            public TextMesh label;
            public GameObject root;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!GameBuild.Dev || Instance != null) return; // a release build has no debug keys (rank 16)
            var obj = new GameObject("[DebugDistanceRings]");
            DontDestroyOnLoad(obj);
            obj.AddComponent<DebugDistanceRings>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Build();
            SetVisible(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!GameBuild.Dev)
            {
                if (Visible) SetVisible(false);
                return;
            }
            GameManager gm = GameManager.Instance;
            if (gm != null && !gm.IsPlaying) return;
            if (Input.GetKeyDown(ToggleKey)) Toggle();
        }

        /// <summary>F11: the rings on or off. The tests call it.</summary>
        public bool Toggle()
        {
            SetVisible(!Visible);
            string what = OneRing ? CoverRadius.ToString("0.##", CultureInfo.InvariantCulture) + " m cover / melee"
                : CoverRadius.ToString("0.##", CultureInfo.InvariantCulture) + " m cover, " + TeamRadius.ToString("0.##", CultureInfo.InvariantCulture) + " m team";
            Debug.Log($"[DebugDistanceRings] F11: the rings are {(Visible ? "on" : "off")} ({what}).");
            return Visible;
        }

        public void SetVisible(bool on)
        {
            Visible = on && GameBuild.Dev;
            if (root != null) root.gameObject.SetActive(Visible);
            if (Visible)
            {
                nextRefresh = 0f;
                Draw();
            }
        }

        /// <summary>The radius as drawn (0 the cover ring, 1 the team ring): the flat distance from her to the line.</summary>
        public float DrawnRadius(int ring)
        {
            if (rings == null || ring < 0 || ring >= rings.Length) return 0f;
            Vector3 p = rings[ring].GetPosition(0) - centre;
            p.y = 0f;
            return p.magnitude;
        }

        public string RingLabel(int ring) => ringLabels != null && ring >= 0 && ring < ringLabels.Length ? ringLabels[ring].text : "";

        private void LateUpdate()
        {
            if (Visible) Draw();
        }

        private void Build()
        {
            root = new GameObject("Rings").transform;
            root.SetParent(transform, false);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            coverMat = MakeMaterial(CoverColour);
            teamMat = MakeMaterial(TeamColour);
            markerMat = MakeMaterial(MarkerColour);
            rings = new[] { MakeLine("Ring_Cover", RingPoints, true, RingWidth, coverMat, CoverColour), MakeLine("Ring_Team", RingPoints, true, RingWidth, teamMat, TeamColour) };
            ringLabels = new[] { MakeLabel("Label_Cover", CoverColour, 0.045f), MakeLabel("Label_Team", TeamColour, 0.045f) };
        }

        private void Draw()
        {
            if (player == null)
            {
                GameObject p = GameObject.FindWithTag("Player");
                player = p != null ? p.transform : null;
            }
            if (player == null)
            {
                root.gameObject.SetActive(false);
                return;
            }
            root.gameObject.SetActive(true);
            centre = player.position;
            Camera cam = Camera.main;

            float[] radii = { CoverRadius, TeamRadius };
            string[] names = { "cover", "team" };
            // Round 385: one 3 m line for a lone soldier and a team, the line between cover and melee: one ring.
            bool one = OneRing;
            for (int i = 0; i < rings.Length; i++)
            {
                PlaceCircle(rings[i], centre, radii[i]);
                rings[i].enabled = !(one && i == 1);
                ringLabels[i].text = one && i == 1 ? "" : radii[i].ToString("0.##", CultureInfo.InvariantCulture) + " m: " + (one ? "cover / melee" : names[i]); // "2.5", whatever the PC's locale
                PlaceLabel(ringLabels[i].transform, LabelSpot(cam, centre, radii[i]), cam);
            }
            DrawMarkers(cam);
        }

        private void DrawMarkers(Camera cam)
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + SoldierRefresh;
                soldiers.Clear();
                soldiers.AddRange(FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None));
            }
            int used = 0;
            foreach (SoldierBrain soldier in soldiers)
            {
                if (soldier == null || !soldier.isActiveAndEnabled || soldier.IsDeadFigure) continue;
                CoverSpot spot = soldier.HeldCover;
                if (spot == null) continue;
                if (used == markers.Count) markers.Add(MakeMarker(markers.Count));
                Marker m = markers[used++];
                m.root.SetActive(true);
                PlaceCircle(m.ring, spot.Position, MarkerRadius);
                Vector3 from = soldier.transform.position + Vector3.up * Lift;
                m.link.SetPosition(0, from);
                m.link.SetPosition(1, spot.Position + Vector3.up * Lift);
                Vector3 away = spot.Position - centre;
                away.y = 0f;
                m.label.text = (spot.Low ? "low " : "corner ") + away.magnitude.ToString("0.0", CultureInfo.InvariantCulture) + " m";
                PlaceLabel(m.label.transform, spot.Position + Vector3.up * (LabelLift + 0.1f), cam);
            }
            for (int i = used; i < markers.Count; i++) markers[i].root.SetActive(false);
            MarkerCount = used;
        }

        private static void PlaceCircle(LineRenderer line, Vector3 at, float radius)
        {
            int n = line.positionCount;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                line.SetPosition(i, at + new Vector3(Mathf.Cos(a) * radius, Lift, Mathf.Sin(a) * radius));
            }
        }

        /// <summary>The label sits on its ring where the fixed camera sees it: to her right on screen first, then the other sides.</summary>
        private static Vector3 LabelSpot(Camera cam, Vector3 at, float radius)
        {
            Vector3 right = cam != null ? Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized : Vector3.right;
            Vector3 near = cam != null ? Vector3.ProjectOnPlane(at - cam.transform.position, Vector3.up).normalized : Vector3.forward;
            if (right.sqrMagnitude < 0.5f) right = Vector3.right;
            if (near.sqrMagnitude < 0.5f) near = Vector3.forward;
            Vector3[] tries = { right, -right, -near, near, (right - near).normalized, (-right - near).normalized, (right + near).normalized, (-right + near).normalized };
            foreach (Vector3 d in tries)
            {
                Vector3 p = at + d * radius + Vector3.up * LabelLift;
                if (cam == null) return p;
                Vector3 v = cam.WorldToViewportPoint(p);
                if (v.z > 0f && v.x > 0.05f && v.x < 0.9f && v.y > 0.05f && v.y < 0.95f) return p;
            }
            return at + right * radius + Vector3.up * LabelLift;
        }

        private static void PlaceLabel(Transform label, Vector3 at, Camera cam)
        {
            label.position = at;
            if (cam != null) label.rotation = cam.transform.rotation;
        }

        private Marker MakeMarker(int index)
        {
            var m = new Marker { root = new GameObject($"Cover_{index}") };
            m.root.transform.SetParent(root, false);
            m.ring = MakeLine("Spot", MarkerPoints, true, MarkerWidth, markerMat, MarkerColour);
            m.ring.transform.SetParent(m.root.transform, false);
            m.link = MakeLine("Link", 2, false, LinkWidth, markerMat, MarkerColour);
            m.link.transform.SetParent(m.root.transform, false);
            m.label = MakeLabel("Label", MarkerColour, 0.03f);
            m.label.transform.SetParent(m.root.transform, false);
            return m;
        }

        private LineRenderer MakeLine(string name, int points, bool loop, float width, Material material, Color colour)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(root, false);
            var line = obj.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = loop;
            line.positionCount = points;
            line.widthMultiplier = width;
            line.numCapVertices = 0;
            line.alignment = LineAlignment.TransformZ; // the ribbon lies flat on the floor
            obj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            line.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            line.sharedMaterial = material;
            line.startColor = colour;
            line.endColor = colour;
            return line;
        }

        private TextMesh MakeLabel(string name, Color colour, float size)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(root, false);
            var text = obj.AddComponent<TextMesh>();
            text.font = font;
            text.fontSize = 64;
            text.characterSize = size;
            text.anchor = TextAnchor.LowerCenter;
            text.alignment = TextAlignment.Center;
            text.color = colour;
            var renderer = obj.GetComponent<MeshRenderer>();
            if (font != null) renderer.sharedMaterial = font.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return text;
        }

        private static Material MakeMaterial(Color colour)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = "DebugRings", color = colour };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", colour);
            return material;
        }
    }
}
