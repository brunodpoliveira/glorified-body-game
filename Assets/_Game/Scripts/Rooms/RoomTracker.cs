using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using GlorifiedBody.Cameras;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Destruction;

namespace GlorifiedBody.Rooms
{
    /// <summary>
    /// Her room in the world scene (2026-11-02): every frame it finds the Room under her feet. A change raises
    /// OnChanged: the map, the music, the story beats of a room, the fate flags and the retry point listen. It keeps the
    /// rooms she was in (Visited, saved) and culls the drawing: the shell and the props of a room show only when the
    /// camera of the moment can see the room (FixedCamera.sees, from RoomSight), or when she is in it (Bruno, 2026-11-07:
    /// "cull rendering to what the player can see; this is easy due to the fixed camera angles"). A camera with no list
    /// shows her room and the rooms next door. A wall or a lintel shows when a room on its line shows. The colliders stay,
    /// so a soldier who chases her through two rooms walks on a floor. On the world root of the demo scene.
    /// Round 399: the lamps of a room that is not drawn are off too (530 live lights, 253 with shadows, were on in the whole level at
    /// all times). A lamp that broke, or that another system put out, stays out.
    /// Round 449: inside the rooms drawn, the baked sight of the camera of the moment (CameraSight) takes away what its frame never shows.
    /// Round 470: the ambient light is the one of her room: its RoomTint (the purple and blue of the hospital), the broken ambient of its
    /// RoomLightMood, or the level's base ambient.
    /// </summary>
    public sealed class RoomTracker : MonoBehaviour
    {
        public static RoomTracker Instance { get; private set; }
        /// <summary>From, to (from is null at the start).</summary>
        public static event Action<Room, Room> OnChanged;

        private static readonly HashSet<string> visited = new HashSet<string>();
        public static IReadOnlyCollection<string> Visited => visited;
        public static bool WasIn(string roomId) => visited.Contains(roomId);

        public static Room Current { get; private set; }
        public static string CurrentId => Current != null ? Current.id : "";
        public static int Changes { get; private set; }

        private Transform her;
        private readonly Dictionary<Room, List<Renderer>> drawn = new Dictionary<Room, List<Renderer>>();
        private readonly HashSet<Renderer> culled = new HashSet<Renderer>();
        private readonly Dictionary<Room, List<(Light light, BreakableLight lamp)>> lit = new Dictionary<Room, List<(Light, BreakableLight)>>();
        private readonly HashSet<Light> darkened = new HashSet<Light>();
        private readonly List<(Renderer renderer, Room[] rooms)> walls = new List<(Renderer, Room[])>();
        private bool wallsFound;
        // Round 477: the incremental cull. A room change or a camera cut touches only the rooms whose drawn state changed (the full pass
        // walked about 5,800 renderers and 573 lamps: 6 to 11 ms in the frame she crossed a door). Sight keeps what it hid and darkened,
        // and the next cull gives each one back the state its room needs.
        private readonly Dictionary<Room, bool> lastDrawn = new Dictionary<Room, bool>();
        private readonly Dictionary<Room, List<int>> wallsOf = new Dictionary<Room, List<int>>();
        private readonly Dictionary<Renderer, int> wallIndex = new Dictionary<Renderer, int>();
        private readonly Dictionary<Renderer, Room> roomOfRenderer = new Dictionary<Renderer, Room>();
        private readonly Dictionary<Light, Room> roomOfLight = new Dictionary<Light, Room>();
        private readonly List<Renderer> sightHid = new List<Renderer>();
        private readonly List<Light> sightDark = new List<Light>();
        private readonly List<Room> changedRooms = new List<Room>();
        private readonly HashSet<int> wallsToDo = new HashSet<int>();
        private bool fullCull = true;
        private FixedCamera viewCamera;
        private static readonly HashSet<string> shown = new HashSet<string>();
        private readonly Dictionary<Renderer, ShadowCastingMode> shadowed = new Dictionary<Renderer, ShadowCastingMode>();
        private readonly Dictionary<Light, LightShadows> unshadowed = new Dictionary<Light, LightShadows>();
        private readonly List<Light> budgetLamps = new List<Light>();
        private CameraSight sightNow;
        private Light herLamp;
        private float herCheck;
        private readonly List<Light> faintOff = new List<Light>();
        private readonly Dictionary<Light, BreakableLight> lampOf = new Dictionary<Light, BreakableLight>();
        private float faintCheck;
        private bool tintBase;
        private AmbientMode baseMode;
        private Color baseLight;
        private SphericalHarmonicsL2 baseProbe;
        private (UnityEngine.Object source, bool broken, float scale) tintNow;

        private void Awake()
        {
            Instance = this;
            if (!TryGetComponent(out GlorifiedBody.Enemy.FigureSleep _)) gameObject.AddComponent<GlorifiedBody.Enemy.FigureSleep>(); // round 473: the figures far from her sleep
            Current = null;
        }

        // Round 474: the cover map of the level builds at the start, not in the frame the soldiers first see her.
        // Round 476: the sound effects load their data at the start too (a first gunshot read a file for 220 ms).
        private void Start()
        {
            GlorifiedBody.Enemy.CoverMap.Warm();
            GlorifiedBody.Audio.Sfx.WarmAll();
            GlorifiedBody.Destruction.PropSleep.Apply(); // round 477: props sleep sooner
            if (!GlorifiedBody.UI.LoadingScreen.Busy) GlorifiedBody.Audio.MusicDirector.Preload(); // the loading screen does it as a step
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (her == null)
            {
                GameObject lucy = GameObject.FindWithTag("Player");
                if (lucy == null) return;
                her = lucy.transform;
            }
            // A cut to another camera shows other rooms.
            FixedCamera cut = FixedCameraDirector.Instance != null ? FixedCameraDirector.Instance.Current : null;
            if (cut != viewCamera && Current != null) Cull();
            HerShadow();
            HerLamps();
            Vector3 p = her.position + Vector3.up * 0.1f;
            if (Current != null && Current.Contains(p)) return; // a doorway belongs to the room she came from until she is through
            Room now = Room.At(p);
            if (now == null || now == Current) return;
            Enter(now);
        }

        private void LateUpdate() => Tint();

        /// <summary>The ambient light of her room (round 470). It writes the render settings only when the source changes.</summary>
        private void Tint()
        {
            if (!tintBase)
            {
                tintBase = true;
                baseMode = RenderSettings.ambientMode;
                baseLight = RenderSettings.ambientLight;
                baseProbe = RenderSettings.ambientProbe;
            }
            RoomLightMood mood = RoomLightMood.Of(Current);
            RoomTint tint = Current != null && Current.TryGetComponent(out RoomTint t) && t.enabled ? t : null;
            (UnityEngine.Object source, bool broken, float scale) want = mood != null && mood.Broken ? (mood, true, 1f) : tint != null ? (tint, false, RoomTint.Scale) : (null, false, 1f);
            if (want.source == tintNow.source && want.broken == tintNow.broken && want.scale == tintNow.scale) return;
            tintNow = want;
            if (want.broken)
            {
                var sh = new SphericalHarmonicsL2();
                sh.AddAmbientLight(mood.brokenAmbient);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = mood.brokenAmbient;
                RenderSettings.ambientProbe = sh;
            }
            else if (tint != null)
            {
                // Custom: with Flat, Unity builds the probe again from the flat colour, and the tint never shows.
                RenderSettings.ambientMode = AmbientMode.Custom;
                RenderSettings.ambientLight = baseLight;
                RenderSettings.ambientProbe = tint.Probe(baseLight);
            }
            else
            {
                RenderSettings.ambientMode = baseMode;
                RenderSettings.ambientLight = baseLight;
                RenderSettings.ambientProbe = baseProbe;
            }
        }

        private void OnDisable()
        {
            if (!tintBase || tintNow.source == null) return;
            RenderSettings.ambientMode = baseMode;
            RenderSettings.ambientLight = baseLight;
            RenderSettings.ambientProbe = baseProbe;
            tintNow = default;
        }

        /// <summary>Makes the room hers now (a load puts her in a room; the tests). Raises OnChanged.</summary>
        public void Enter(Room room)
        {
            Room from = Current;
            Current = room;
            visited.Add(room.id);
            Changes++;
            Cull();
            RunTelemetry.Event("room", (from != null ? from.id : "-") + " -> " + room.id);
            OnChanged?.Invoke(from, room);
        }

        /// <summary>Puts the visited rooms of a save back (the map shows them).</summary>
        public static void SetVisited(IEnumerable<string> rooms)
        {
            visited.Clear();
            if (rooms != null) foreach (string r in rooms) if (!string.IsNullOrEmpty(r)) visited.Add(r);
        }

        /// <summary>The room is drawn now: the camera sees it, or she is in it.</summary>
        public static bool IsDrawn(Room room) => Current == null || shown.Contains(room.id);

        /// <summary>The ids of the rooms drawn now (the tests).</summary>
        public static IReadOnlyCollection<string> Shown => shown;

        private void Cull()
        {
            viewCamera = FixedCameraDirector.Instance != null ? FixedCameraDirector.Instance.Current : null;
            shown.Clear();
            shown.Add(Current.id);
            if (viewCamera != null && viewCamera.sees != null && viewCamera.sees.Length > 0) foreach (string id in viewCamera.sees) shown.Add(id);
            else foreach (string id in Current.neighbours) shown.Add(id);
            if (!wallsFound) FindWalls();
            bool full = fullCull || lastDrawn.Count == 0;
            fullCull = false;
            // What the last camera's sight hid and darkened takes the state its room needs now.
            foreach (Renderer r in sightHid) if (r != null) Show(r, RendererDrawn(r));
            sightHid.Clear();
            foreach (Light l in sightDark) if (l != null) Lamp(l, LampOfLight(l), !roomOfLight.TryGetValue(l, out Room lr) || IsDrawn(lr));
            sightDark.Clear();
            changedRooms.Clear();
            foreach (Room room in Room.All)
            {
                if (!drawn.TryGetValue(room, out List<Renderer> list))
                {
                    list = new List<Renderer>();
                    foreach (string part in new[] { "[Room]", "[Props]", "[Lights]" })
                    {
                        Transform t = room.transform.Find(part);
                        if (t == null) continue;
                        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                            if (!IsWall(r) && !Travels(r)) { list.Add(r); roomOfRenderer[r] = room; }
                    }
                    drawn[room] = list;
                }
                bool show = IsDrawn(room);
                if (!full && lastDrawn.TryGetValue(room, out bool was) && was == show) continue;
                lastDrawn[room] = show;
                changedRooms.Add(room);
                foreach (Renderer r in list) Show(r, show);
                foreach ((Light light, BreakableLight lamp) in LampsOf(room)) Lamp(light, lamp, show);
            }
            if (full)
            {
                for (int i = 0; i < walls.Count; i++) ShowWall(i);
            }
            else
            {
                wallsToDo.Clear();
                foreach (Room room in changedRooms)
                    if (wallsOf.TryGetValue(room, out List<int> ws)) foreach (int w in ws) wallsToDo.Add(w);
                foreach (int w in wallsToDo) ShowWall(w);
            }
            Sight(viewCamera);
        }

        private void ShowWall(int i)
        {
            (Renderer r, Room[] rooms) = walls[i];
            Show(r, WallDrawn(rooms));
        }

        private static bool WallDrawn(Room[] rooms)
        {
            bool show = rooms.Length == 0;
            foreach (Room room in rooms) show |= IsDrawn(room);
            return show;
        }

        /// <summary>The state the cull gives a renderer now: its room's, a wall's rooms', or on.</summary>
        private bool RendererDrawn(Renderer r)
        {
            if (roomOfRenderer.TryGetValue(r, out Room room)) return IsDrawn(room);
            if (wallIndex.TryGetValue(r, out int w)) return WallDrawn(walls[w].rooms);
            return true;
        }

        private BreakableLight LampOfLight(Light l)
        {
            if (!lampOf.TryGetValue(l, out BreakableLight lamp)) { lamp = l.GetComponentInParent<BreakableLight>(true); lampOf[l] = lamp; }
            return lamp;
        }

        /// <summary>A renderer made in play (the merged debris of a prop, DebrisMerge) joins its room's cull and takes the room's state now.</summary>
        public void Adopt(Renderer r)
        {
            if (r == null) return;
            Room room = r.GetComponentInParent<Room>(true);
            if (room == null) return;
            if (drawn.TryGetValue(room, out List<Renderer> list) && !list.Contains(r)) list.Add(r);
            roomOfRenderer[r] = room;
            if (Current != null) Show(r, IsDrawn(room));
        }

        /// <summary>
        /// The check of the incremental cull (round 477, the fight bot): the state of every renderer and lamp of the cull now, against the
        /// state a full pass gives. Returns how many differ (0: the same). It leaves the full pass in place.
        /// </summary>
        public int CheckCull() => CheckCull(out _);

        /// <summary>The check, with the names of what differs (up to eight: "Light name on->off").</summary>
        public int CheckCull(out string detail)
        {
            detail = "";
            if (Current == null) return 0;
            var before = new Dictionary<UnityEngine.Object, bool>();
            // A renderer under a blinking alarm (Blink switches it) and a faint lamp near her (HerLamps keeps it on) are left out: other code owns them.
            foreach (List<Renderer> list in drawn.Values) foreach (Renderer r in list) if (r != null && r.GetComponentInParent<GlorifiedBody.Rendering.Blink>(true) == null) before[r] = r.enabled;
            foreach ((Renderer r, Room[] _) in walls) if (r != null) before[r] = r.enabled;
            foreach (List<(Light light, BreakableLight lamp)> list in lit.Values) foreach ((Light l, BreakableLight _) in list) if (l != null) before[l] = l.enabled;
            Recull();
            int differ = 0;
            var names = new List<string>();
            foreach (KeyValuePair<UnityEngine.Object, bool> p in before)
            {
                if (p.Key == null) continue;
                bool now = p.Key is Renderer r ? r.enabled : ((Light)p.Key).enabled;
                if (now == p.Value || (p.Key is Light fl && faintOff.Contains(fl))) continue;
                differ++;
                if (names.Count < 8) names.Add($"{(p.Key is Light ? "Light" : "Renderer")} {p.Key.name} {(p.Value ? "on" : "off")}->{(now ? "on" : "off")}{(p.Key is Light lg && faintOff.Contains(lg) ? " (faint)" : "")}");
            }
            detail = string.Join("; ", names);
            return differ;
        }

        /// <summary>Culls again now (CameraSight.Enabled changed: the perf bot).</summary>
        public void Recull()
        {
            if (Current == null) return;
            fullCull = true;
            Cull();
        }

        /// <summary>
        /// The baked sight of the camera (round 449): its hidden renderers off, its shadow casters out of the frame shadow only, its dark lamps off.
        /// The room pass before it put back what the last camera took away; the shadow modes come back here.
        /// </summary>
        private void Sight(FixedCamera cam)
        {
            foreach (KeyValuePair<Renderer, ShadowCastingMode> p in shadowed) if (p.Key != null) p.Key.shadowCastingMode = p.Value;
            shadowed.Clear();
            foreach (KeyValuePair<Light, LightShadows> p in unshadowed) if (p.Key != null) p.Key.shadows = p.Value;
            unshadowed.Clear();
            sightNow = null;
            herLamp = null;
            herCheck = 0f;
            faintOff.Clear();
            faintCheck = 0f;
            if (!CameraSight.Enabled || cam == null) return;
            CameraSight sight = cam.GetComponent<CameraSight>();
            if (sight == null) return;
            sightNow = sight;
            foreach (Renderer r in sight.hidden) if (r != null) { Show(r, false); sightHid.Add(r); }
            // The dark lamps, and the faint lamps of the lamp budget (round 469), go off before the shadow budget counts the lamps that are on.
            foreach (Light l in sight.dark) if (l != null) { Lamp(l, null, false); sightDark.Add(l); }
            if (CameraSight.LampBudget && sight.faint != null)
                foreach (Light l in sight.faint)
                    if (l != null && l.enabled) { Lamp(l, null, false); faintOff.Add(l); sightDark.Add(l); }
            // The shadow budget (round 463): the first lamps of the rank that are on keep their shadows (CameraSight.ShadowBudget, Floor,
            // KeepScore), the others lose them.
            bool budget = CameraSight.ShadowBudget >= 0 && sight.shadowRank != null && sight.shadowRank.Length > 0;
            budgetLamps.Clear();
            if (budget)
                for (int i = 0; i < sight.shadowRank.Length; i++)
                {
                    Light l = sight.shadowRank[i];
                    if (l == null || l.shadows == LightShadows.None || !l.enabled || !l.gameObject.activeInHierarchy) continue;
                    float score = sight.shadowScore != null && i < sight.shadowScore.Length ? sight.shadowScore[i] : 1f;
                    bool keep = budgetLamps.Count < CameraSight.ShadowBudget && score >= CameraSight.ShadowMinScore
                        && (budgetLamps.Count < CameraSight.ShadowFloor || score >= CameraSight.ShadowKeepScore);
                    if (keep) { budgetLamps.Add(l); continue; }
                    unshadowed[l] = l.shadows;
                    l.shadows = LightShadows.None;
                }
            foreach (Renderer r in sight.shadowOnly)
            {
                if (r == null || !r.enabled || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                // Out of the frame, and no lamp that keeps its shadow reaches it: nothing of it shows, so it goes off.
                if (budget && !sight.sun && !Reached(r.bounds)) { Show(r, false); sightHid.Add(r); continue; }
                shadowed[r] = r.shadowCastingMode;
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        /// <summary>
        /// Her shadow (round 463): she moves, so the bake cannot rank her. Four times a second, the lamp of the rank that lights her most
        /// keeps its shadow, when the budget took it away and its light is at least a quarter of the light on her. A new lamp takes the
        /// place only when it gives 30 % more light than the lamp before it (no flicker at the edge between two lamps).
        /// </summary>
        private void HerShadow()
        {
            if (sightNow == null || her == null || unshadowed.Count == 0 || Time.unscaledTime < herCheck) return;
            herCheck = Time.unscaledTime + 0.25f;
            Vector3 at = her.position + Vector3.up * 1f;
            Light best = null;
            float bestLight = 0f, all = 0f, kept = 0f;
            foreach (Light l in sightNow.shadowRank)
            {
                if (l == null || !l.enabled || !l.gameObject.activeInHierarchy) continue;
                float c = LightAt(l, at);
                if (c <= 0f) continue;
                all += c;
                if (!unshadowed.ContainsKey(l) || l == herLamp) { kept = Mathf.Max(kept, c); if (l == herLamp) continue; }
                else if (c > bestLight) { bestLight = c; best = l; }
            }
            float now = herLamp != null && herLamp.enabled ? LightAt(herLamp, at) : 0f;
            // The lamp that lights her most keeps its shadow already, or no lamp stands out: her lamp goes back to no shadow.
            bool want = best != null && bestLight >= 0.25f * all && bestLight > kept;
            if (!want && herLamp != null && now < 0.25f * all) Swap(null);
            else if (want && (herLamp == null || bestLight > 1.3f * now)) Swap(best);
        }

        /// <summary>
        /// Her lamps (round 469): a faint lamp of the lamp budget changes the frame little, but she can walk into its light. Four times a
        /// second, each faint lamp whose light reaches her comes back on (no shadow: the shadow budget is full), and goes off again when
        /// she leaves it. A broken lamp stays dark.
        /// </summary>
        private void HerLamps()
        {
            if (faintOff.Count == 0 || her == null || Time.unscaledTime < faintCheck) return;
            faintCheck = Time.unscaledTime + 0.25f;
            Vector3 at = her.position + Vector3.up * 1f;
            foreach (Light l in faintOff)
            {
                if (l == null) continue;
                bool near = Reaches(l, at);
                if (near && !l.enabled)
                {
                    if (!lampOf.TryGetValue(l, out BreakableLight lamp)) { lamp = l.GetComponentInParent<BreakableLight>(true); lampOf[l] = lamp; }
                    Lamp(l, lamp, true);
                    if (l.enabled && l.shadows != LightShadows.None && !unshadowed.ContainsKey(l)) { unshadowed[l] = l.shadows; l.shadows = LightShadows.None; }
                }
                else if (!near && l.enabled) Lamp(l, null, false);
            }
        }

        /// <summary>The lamp's light reaches the point: in 75 % of its range, and in its cone for a spot.</summary>
        private static bool Reaches(Light l, Vector3 p)
        {
            Vector3 d = p - l.transform.position;
            float m = d.magnitude;
            if (m > l.range * 0.75f) return false;
            return l.type != LightType.Spot || m < 0.3f || Vector3.Angle(l.transform.forward, d) <= l.spotAngle * 0.5f + 10f;
        }

        private void Swap(Light next)
        {
            if (herLamp != null && unshadowed.ContainsKey(herLamp)) herLamp.shadows = LightShadows.None;
            herLamp = next;
            if (next != null) next.shadows = unshadowed[next];
        }

        /// <summary>The light of a lamp at a point, as URP draws it with no shadow: the intensity, 1/d2 with the range end, the cone.</summary>
        private static float LightAt(Light l, Vector3 p)
        {
            Vector3 d = l.transform.position - p;
            float d2 = d.sqrMagnitude, r2 = l.range * l.range;
            if (d2 >= r2) return 0f;
            float fade = 1f - (d2 / r2) * (d2 / r2);
            float att = fade * fade / Mathf.Max(d2, 0.01f);
            if (l.type == LightType.Spot)
            {
                float cosOuter = Mathf.Cos(l.spotAngle * 0.5f * Mathf.Deg2Rad), cosInner = Mathf.Cos(Mathf.Min(l.innerSpotAngle, l.spotAngle - 0.1f) * 0.5f * Mathf.Deg2Rad);
                float spot = Mathf.Clamp01((Vector3.Dot(-d.normalized, l.transform.forward) - cosOuter) / Mathf.Max(0.0001f, cosInner - cosOuter));
                att *= spot * spot;
            }
            return l.intensity * att;
        }

        /// <summary>The lamp that keeps its shadow for her now (the tests); null: none.</summary>
        public Light HerLamp => herLamp;

        private bool Reached(Bounds b)
        {
            foreach (Light l in budgetLamps)
            {
                float range = l.range + 0.5f;
                if (b.SqrDistance(l.transform.position) <= range * range) return true;
            }
            return false;
        }

        /// <summary>Lamps whose shadows the budget takes away now (the tests).</summary>
        public int UnshadowedCount => unshadowed.Count;

        /// <summary>Renderers the camera's sight makes shadow only now (the tests).</summary>
        public int ShadowOnlyCount => shadowed.Count;

        private void Show(Renderer r, bool show)
        {
            if (r == null) return;
            if (show)
            {
                // Only what the cull turned off comes back: a renderer another system hid stays hidden.
                if (culled.Remove(r)) r.enabled = true;
            }
            else if (r.enabled)
            {
                r.enabled = false;
                culled.Add(r);
            }
        }

        /// <summary>The lights under the room that only the cull turns on and off: not a blinking alarm (Blink writes them each frame), not a thing she rides.</summary>
        private List<(Light light, BreakableLight lamp)> LampsOf(Room room)
        {
            if (lit.TryGetValue(room, out List<(Light light, BreakableLight lamp)> list)) return list;
            list = new List<(Light, BreakableLight)>();
            foreach (Light l in room.GetComponentsInChildren<Light>(true))
            {
                if (l.type == LightType.Directional || l.GetComponentInParent<GlorifiedBody.Rendering.Blink>(true) != null) continue;
                if (l.GetComponentInParent<GlorifiedBody.Interaction.Rideable>(true) != null || l.GetComponentInParent<Animator>(true) != null) continue;
                list.Add((l, l.GetComponentInParent<BreakableLight>(true)));
                roomOfLight[l] = room;
            }
            lit[room] = list;
            return list;
        }

        private void Lamp(Light l, BreakableLight lamp, bool show)
        {
            if (l == null) return;
            if (show)
            {
                if (darkened.Remove(l) && (lamp == null || !lamp.IsDark)) l.enabled = true;
            }
            else if (l.enabled)
            {
                l.enabled = false;
                darkened.Add(l);
            }
        }

        /// <summary>Lights the cull keeps off now (the tests).</summary>
        public int DarkenedCount => darkened.Count;

        private static bool IsWall(Renderer r) => r.name.StartsWith("Wall_") || r.name.StartsWith("Lintel_");

        /// <summary>
        /// A thing she rides goes from room to room (the gurney of the Hold, 2026-11-15: it stood in the theater's list, and
        /// over the gap the cull hid it under her). It is always drawn.
        /// </summary>
        private static bool Travels(Renderer r) => r.GetComponentInParent<GlorifiedBody.Interaction.Rideable>(true) != null;

        /// <summary>
        /// Two rooms share a wall line and one of them builds the piece (WallLedger, 2026-11-05: culled with its builder only,
        /// the piece left a hole in the other room). So a piece belongs to every room whose line it stands on.
        /// </summary>
        private void FindWalls()
        {
            wallsFound = true;
            const float margin = 0.25f;
            foreach (Room builder in Room.All)
            {
                Transform shell = builder.transform.Find("[Room]");
                if (shell == null) continue;
                foreach (Renderer r in shell.GetComponentsInChildren<Renderer>(true))
                {
                    if (!IsWall(r)) continue;
                    Bounds b = r.bounds;
                    var owners = new List<Room>();
                    foreach (Room room in Room.All)
                    {
                        Vector3 local = b.center - room.transform.position;
                        bool plan = local.x >= room.rect.x - margin && local.x <= room.rect.z + margin && local.z >= room.rect.y - margin && local.z <= room.rect.w + margin;
                        bool height = b.max.y > room.BaseY - room.below && b.min.y < room.BaseY + room.height + 0.5f;
                        if (plan && height) owners.Add(room);
                    }
                    if (!owners.Contains(builder)) owners.Add(builder);
                    wallIndex[r] = walls.Count;
                    foreach (Room o in owners)
                    {
                        if (!wallsOf.TryGetValue(o, out List<int> ws)) wallsOf[o] = ws = new List<int>();
                        ws.Add(walls.Count);
                    }
                    walls.Add((r, owners.ToArray()));
                }
            }
        }

        /// <summary>Renderers the cull turns off now (the tests).</summary>
        public int CulledCount => culled.Count;

        /// <summary>True when the cull turned this renderer off (the tests, round 549): a renderer off for another reason, such as a greybox
        /// floor that an art model replaces (Act1Rooms399), is not the cull's.</summary>
        public bool Culls(Renderer r) => r != null && culled.Contains(r);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            OnChanged = null;
            visited.Clear();
            shown.Clear();
            Current = null;
            Changes = 0;
        }
    }
}
