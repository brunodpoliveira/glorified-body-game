#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The zone light of act 1 (rounds 641 to 655, CANON round 655: "YEs, build it"). Each colour room is lit in its own colour: every lamp
    /// of the room takes the hue (the r641 "over the top": the intensity keeps the lamp's brightness, factor 1 to 4, times the gain), the
    /// glowing panel of each lamp takes the hue, the RoomTint (back in Act1.unity, round 649 OPEN 1 closed) gives the ambient of the zone
    /// from two sides, and the room's reflection probe takes a copy of its cubemap in the hue (Reflections). The RE grade stays (round 653).
    /// G18 takes warm 3 (round 654): sauce 2 (gold pin spots and a candle over each table, the cold spot through the honeycomb glass with its
    /// shafts and two-sided frame shadows, a glossy terrazzo, light fog), warm 2 (the hall warm amber between the pools) and the RE grade with
    /// a warmer split toning in a LOCAL volume. The values are the ones of the play-mode test (Automation/ZoneLightTest.cs) and the READMEs of
    /// renders/game/act1_slice/r641_light to r652_warm. No machine or screen lights a room (round 452); live light only (round 280).
    /// World runs in Act1World.BuildAll (the whole level only); Reflections runs after its probes. On the saved scene:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1ZoneLight.Patch (a room that has its [ZoneLight] child is left as it is).
    /// </summary>
    public static class Act1ZoneLight
    {
        public sealed class Zone
        {
            public string name;
            /// <summary>Every lamp takes A, every bEvery-th lamp takes B (0: none).</summary>
            public Color lampA, lampB;
            public int bEvery;
            public float gain = 1.35f;
            /// <summary>The RoomTint: its two sides and its strength.</summary>
            public Color tintA, tintB;
            public float tintStrength = 1.4f;
            /// <summary>The reflection: the share of each texel that takes the hue, and the hue added to all of it.</summary>
            public Color reflectA, reflectB;
            public float reflect = 0.9f, reflectAdd = 0.6f;
            /// <summary>The dial (the r641 dial-down rule): 0 = the zone at full, 1 = the room as it was. The lamps go this part of the way back
            /// to their own colour and brightness, the tint and the reflection lose this part of their strength.</summary>
            public float dial;
            /// <summary>G18 only: warm 3.</summary>
            public bool warmHall;
            /// <summary>The lamps keep their light (the Hold: white, only the ambient and the reflections take the cold blue edge).</summary>
            public bool keepLamps;
            /// <summary>Black with one white lamp (the dead: the donor wall, the brain): the brightest lamp stays white, the others go to a
            /// quarter, no tint.</summary>
            public bool black;
            /// <summary>The brightness of the room's ambient (RoomTint.ambient): below 1 the corners and the gaps go darker, so the colour of
            /// the lamps has a shadow to fall on (round 661).</summary>
            public float ambient = 1f;
            /// <summary>A faint hue on the lamp panels when the lamps stay white (round 661, the ward): the share of panelHue.</summary>
            public Color panelHue;
            public float panelMix;
            /// <summary>A local grade over the room (round 661): a copy of the level's RE grade, GB_Act1Grade_&lt;grade&gt;.asset, changed by
            /// gradeEdit. The RE grade takes 45 % of the saturation, so a slight tint or a deep red needs its own grade to read.</summary>
            public string grade;
            public System.Action<VolumeProfile> gradeEdit;
        }

        // Round 661: the red rooms keep almost all of their saturation, more contrast and less bloom (the milky haze of the white rooms
        // came from the RE grade: saturation -45 and the bloom of the white walls).
        private static void RedGrade(VolumeProfile p)
        {
            if (p.TryGet(out ColorAdjustments c)) { c.saturation.Override(-5f); c.contrast.Override(12f); EditorUtility.SetDirty(c); }
            if (p.TryGet(out Bloom b)) { b.intensity.Override(b.intensity.value * 0.35f); EditorUtility.SetDirty(b); }
        }

        // Round 661: the Hold, a slight blue-teal cast (X2): teal split toning, a little more saturation than the RE grade.
        private static void HoldGrade(VolumeProfile p)
        {
            if (p.TryGet(out ColorAdjustments c)) { c.saturation.Override(-28f); EditorUtility.SetDirty(c); }
            if (p.TryGet(out SplitToning t))
            {
                t.active = true;
                t.shadows.Override(new Color(0.4f, 0.54f, 0.6f));
                t.highlights.Override(new Color(0.46f, 0.53f, 0.56f));
                t.balance.Override(0f);
                EditorUtility.SetDirty(t);
            }
        }

        // G18 warm 3 (round 654; ZoneLightTest.Sauce at level 2, Warm 2, the r651 tuned env values). Above the zone table: the
        // static fields start in the order of the text.
        public static readonly Color WarmGold = new Color(1f, 0.55f, 0.15f);
        public static readonly Color WarmFill = new Color(1f, 0.6f, 0.28f);
        public static readonly Color WarmAmbient = new Color(0.24f, 0.15f, 0.06f);
        public static readonly Color Moon = new Color(0.3f, 0.45f, 1f);
        public static readonly Color BlueHour = new Color(0.04f, 0.14f, 0.9f, 0.7f);
        // The r641 values (ZoneLightTest.Zones): W9 violet, W7 green.
        private static Zone Violet() => new Zone
        {
            name = "violet", lampA = new Color(0.58f, 0.16f, 1f), lampB = new Color(0.18f, 0.38f, 1f), gain = 1.35f,
            tintA = new Color(0.62f, 0.15f, 1f), tintB = new Color(0.3f, 0.22f, 1f), tintStrength = 1.4f,
        };
        private static Zone Green() => new Zone
        {
            name = "green", lampA = new Color(0.18f, 1f, 0.32f), lampB = new Color(0.3f, 1f, 0.5f), gain = 1.35f,
            tintA = new Color(0.2f, 1f, 0.3f), tintB = new Color(0.12f, 0.9f, 0.45f), tintStrength = 1.4f,
        };
        // G18 warm 3: the colour push of round 649 for the lamps, then the warm hall (WarmHall) on top.
        private static Zone Gold() => new Zone
        {
            name = "gold warm 3", lampA = new Color(1f, 0.62f, 0f), lampB = new Color(1f, 0.8f, 0.5f), bEvery = 6, gain = 1.7f,
            tintA = WarmAmbient, tintB = WarmAmbient, tintStrength = 1f,
            reflectA = WarmFill, reflectB = Moon, reflect = 0.9f, reflectAdd = 0.4f, warmHall = true,
        };

        // The other zones of the draft map (renders/game_design/act1_light_zones_draft.png, round 641 item 8; built by round 655), in the
        // same over the top as W9 and W7. The values of red, rose and mixed are new (PROPOSED); gold is the r641 G18 gold. Red and rose
        // light bright white rooms: at the full brightness-keeping gain they wash to a milky pink, so their gain is lower (tune of r655).
        // Round 661, Bruno: "the purple rooms seem a tad too much and too garish; it'd be better if it were just a pinch of eletric blue
        // and purple like it was before (but add an extra pinch)". The round 470 look of Act1_Ward.unity (white lamps, the RoomTint purple
        // and blue at 0.6) with an extra pinch: the tint at 0.85, a pinch in the reflection, a faint violet on the lamp panels.
        private static Zone WardViolet() => new Zone
        {
            name = "a pinch of violet and electric blue", keepLamps = true,
            tintA = new Color(0.62f, 0.22f, 1f), tintB = new Color(0.12f, 0.45f, 1f), tintStrength = 0.85f, reflect = 0.35f, reflectAdd = 0.15f,
            panelHue = new Color(0.7f, 0.45f, 1f), panelMix = 0.3f,
        };
        // Round 661, Bruno: "Deeper red". Red LIGHT, not a pink haze: pure red lamps, a red but lower tint and reflection, and a darker
        // ambient, so the red falls on shadow (the Belly lesson).
        private static Zone Red() => new Zone
        {
            name = "red", lampA = new Color(1f, 0.03f, 0.02f), lampB = new Color(1f, 0.03f, 0.02f), gain = 0.6f,
            tintA = new Color(1f, 0.04f, 0.03f), tintB = new Color(0.75f, 0.02f, 0.1f), tintStrength = 0.8f,
            reflect = 0.6f, reflectAdd = 0.12f, ambient = 0.45f, grade = "Red", gradeEdit = RedGrade,
        };
        private static Zone Rose() => new Zone
        {
            name = "rose", lampA = new Color(1f, 0.22f, 0.55f), lampB = new Color(1f, 0.35f, 0.7f), gain = 0.8f,
            tintA = new Color(1f, 0.2f, 0.55f), tintB = new Color(0.9f, 0.3f, 0.7f), tintStrength = 1f,
            dial = 0.8f, // round 659, Bruno: "Dial W14 down": the four colours of the floor mats read apart, the rose only a tint (0.6 still
                         // turned the green mats yellow and the blue mats violet)
        };
        private static Zone PublicGold() => new Zone
        {
            name = "gold", lampA = new Color(1f, 0.5f, 0.08f), lampB = new Color(1f, 0.76f, 0.42f), bEvery = 3, gain = 1.6f,
            tintA = new Color(1f, 0.55f, 0.12f), tintB = new Color(1f, 0.72f, 0.35f), tintStrength = 1.7f, reflectAdd = 0.8f,
        };
        private static Zone Mixed() => new Zone
        {
            name = "mixed (the staff's Christmas)", lampA = new Color(1f, 0.12f, 0.08f), lampB = new Color(0.12f, 1f, 0.25f), bEvery = 2, gain = 1.35f,
            tintA = new Color(1f, 0.15f, 0.1f), tintB = new Color(0.15f, 1f, 0.3f), tintStrength = 1.2f,
        };
        // Round 661, Bruno: "a slight blue tint to the hold rooms (like in the xmen 2 references)" (reference/act1_raven/hold_xmen2_*.jpg):
        // white plastic and glass under a slight blue-teal cast, the surround a little darker. Slight: not a blue room.
        private static Zone HoldWhite() => new Zone
        {
            name = "white, a slight blue-teal cast", lampA = new Color(0.8f, 0.94f, 1f), lampB = new Color(0.8f, 0.94f, 1f), gain = 1f,
            tintA = new Color(0.6f, 0.88f, 1f), tintB = new Color(0.35f, 0.7f, 0.95f), tintStrength = 0.9f, reflect = 0.45f, reflectAdd = 0.15f,
            ambient = 0.85f, grade = "Hold", gradeEdit = HoldGrade,
        };
        private static Zone BlackZone() => new Zone { name = "black, one white lamp", black = true };

        /// <summary>The zone of each room. A room not in the table keeps its light as it is: W16 (teal, built), the staff and service rooms
        /// (plain white), the chapel G4 (its white shaft: unclear), sector C (bare work light), the outside (rain and street).</summary>
        public static readonly Dictionary<string, Zone> Zones = Table();

        private static Dictionary<string, Zone> Table()
        {
            var t = new Dictionary<string, Zone> { ["W7"] = Green(), ["G18"] = Gold() };
            foreach (string id in new[] { "W2", "W3", "W4", "W5", "W9", "W10", "W11", "W12", "W13", "W17", "W18" }) t[id] = WardViolet();
            foreach (string id in new[] { "H4", "W8", "W8b" }) t[id] = Red();
            t["W14"] = Rose();
            foreach (string id in new[] { "H9", "G1", "G2", "G5", "G7", "G12", "G13", "G13b", "G20", "G22", "G23", "G24" }) t[id] = PublicGold();
            foreach (string id in new[] { "W15", "G10" }) t[id] = Mixed();
            foreach (string id in new[] { "H1", "H2", "H2b", "H3", "H3b", "H5", "H6", "HT", "H7", "H8" }) t[id] = HoldWhite();
            foreach (string id in new[] { "G3", "B1" }) t[id] = BlackZone();
            return t;
        }

        /// <summary>The tables that take a pin spot and a candle: the dining tables, and the two side tables at the back of the hall
        /// that the name match of the test missed (round 655).</summary>
        public static readonly string[] G18BackTables = { };
        public const string Folder = "Assets/_Game/Art/ZoneLight";
        public const string Marker = "[ZoneLight]";

        private static readonly string[] NotLamps = { "screen", "monitor", "tv", "sign", "exit", "led", "button", "laser", "muzzle", "fire", "spark", "beacon" };
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), BaseId = Shader.PropertyToID("_BaseColor"), SmoothId = Shader.PropertyToID("_Smoothness");

        private static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        private static string Path(Transform t, Transform root)
        {
            string p = t.name;
            for (Transform x = t.parent; x != null && x != root; x = x.parent) p = x.name + "/" + p;
            return p;
        }

        private static bool IsLamp(Light l, Room room)
        {
            string n = (l.name + " " + (l.transform.parent != null ? l.transform.parent.name : "")).ToLowerInvariant();
            string path = Path(l.transform, room.transform);
            return l.type != LightType.Directional && !NotLamps.Any(w => n.Contains(w)) && !path.StartsWith("[Figures]") && !path.Contains(Marker);
        }

        /// <summary>On the saved scene: the zone light, then the reflections.</summary>
        public static void Patch()
        {
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            GameObject world = scene.GetRootGameObjects().First(g => g.GetComponentInChildren<Room>(true) != null);
            World(world);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Reflections(Act1World.ScenePath, Act1World.ProbeFolder);
        }

        /// <summary>
        /// Round 658, on the saved Act1.unity: the W14 roof strips as short bars (Act1Art.ShortBars, the same as a rebuild of the day room).
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1ZoneLight.W14Bars
        /// </summary>
        public static void W14Bars()
        {
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room room = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Room>(true)).First(r => r.id == "W14");
            int before = room.GetComponentsInChildren<Light>(true).Length, lamps = 0;
            foreach (GlorifiedBody.Destruction.BreakableLight b in room.GetComponentsInChildren<GlorifiedBody.Destruction.BreakableLight>(true))
            {
                if (!b.name.StartsWith("Strip_Lamp_")) continue;
                Transform panel = b.transform.Find("Intact/Panel");
                if (panel == null || b.transform.Find("Intact/Panel_N") != null) continue;
                Act1Art.ShortBars(b.transform, (panel.localScale.z + 0.05f) * 2f);
                EditorUtility.SetDirty(b.gameObject);
                lamps++;
            }
            int after = room.GetComponentsInChildren<Light>(true).Length;
            Debug.Log($"[ZoneLight] W14 short bars: {lamps} strip lamps split, {lamps * 2} bars; lights in the room {before} -> {after}");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>The zone light on every room of the table (Act1World.BuildAll, after Act1Grade.Add).</summary>
        public static void World(GameObject world)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/Art", "ZoneLight");
            gradesMade.Clear();
            var ids = new HashSet<string>(world.GetComponentsInChildren<Room>(true).Select(r => r.id));
            Debug.Log("[ZoneLight] not in the scene: " + string.Join(", ", Zones.Keys.Where(k => !ids.Contains(k))));
            foreach (Room room in world.GetComponentsInChildren<Room>(true).OrderBy(r => r.id))
            {
                if (!Zones.TryGetValue(room.id, out Zone z)) continue;
                if (room.transform.Find(Marker) != null) { Debug.Log($"[ZoneLight] {room.id}: already lit, left as it is"); continue; }
                var marker = new GameObject(Marker);
                marker.transform.SetParent(room.transform, false);
                if (z.black) { Debug.Log($"[ZoneLight] {room.id} {z.name}: {Black(room)}"); continue; }
                string kept = string.Join(", ", room.GetComponentsInChildren<Light>(true).Where(l => !IsLamp(l, room)).Select(l => $"{l.name} {l.intensity:0.#}"));
                if (kept.Length > 0) Debug.Log($"[ZoneLight] {room.id}: lights kept as they are (not lamps): {kept}");
                int lamps = z.keepLamps ? 0 : Lamps(room, z);
                string extra = z.warmHall ? WarmHall(room, z, marker.transform) : "";
                int panels = z.keepLamps && z.panelMix <= 0f ? 0 : Panels(room, z); // after the warm hall: the panels follow the final hue of their lamps
                RoomTint tint = Tint(room, z);
                if (z.grade != null) extra += ", " + LocalGrade(room, marker.transform, z.grade, z.gradeEdit, 2f);
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[ZoneLight] {0} {1}: {2} lamps, {3} panel materials, tint {4} {5} strength {6:0.00}{7}",
                    room.id, z.name, lamps, panels, tint.purple, tint.blue, tint.strength, extra));
            }
        }

        // ── The lamps, the panels, the tint ──────────────────────────────

        private static int Lamps(Room room, Zone z)
        {
            int n = 0;
            foreach (Light l in room.GetComponentsInChildren<Light>(true).Where(l => IsLamp(l, room)).OrderBy(l => l.transform.position.x).ThenBy(l => l.transform.position.z))
            {
                Color white = l.useColorTemperature ? l.color * Mathf.CorrelatedColorTemperatureToRGB(l.colorTemperature) : l.color;
                Color c = z.bEvery > 0 && n % z.bEvery == z.bEvery - 1 ? z.lampB : z.lampA;
                c = Color.Lerp(c, white, z.dial);
                n++;
                float keep = Mathf.Clamp(Mathf.Pow(Luma(white.linear) / Mathf.Max(0.02f, Luma(c.linear)), 0.8f), 1f, 4f);
                Undo.RecordObject(l, "zone light");
                l.useColorTemperature = false;
                l.color = c;
                l.intensity *= keep * Mathf.Lerp(z.gain, 1f, z.dial);
                EditorUtility.SetDirty(l);
            }
            return n;
        }

        /// <summary>Black with one white lamp: the brightest lamp of the room stays as it is, every other lamp goes to a quarter.</summary>
        private static string Black(Room room)
        {
            List<Light> ls = room.GetComponentsInChildren<Light>(true).Where(l => IsLamp(l, room)).OrderByDescending(l => l.intensity * l.range).ToList();
            for (int i = 1; i < ls.Count; i++) { ls[i].intensity *= 0.25f; EditorUtility.SetDirty(ls[i]); }
            return ls.Count > 0 ? $"{ls[0].name} stays ({Path(ls[0].transform, room.transform)}), {ls.Count - 1} lamps to a quarter" : "no lamps";
        }

        /// <summary>The glow of each lamp's own panel takes its lamp's hue (a copy of the material for the room).</summary>
        private static int Panels(Room room, Zone z)
        {
            var done = new HashSet<Material>();
            foreach (Light l in room.GetComponentsInChildren<Light>(true).Where(l => IsLamp(l, room) && l.type == LightType.Spot && l.transform.parent != null))
            {
                Color hue = l.color / Mathf.Max(0.001f, l.color.maxColorComponent);
                if (z.panelMix > 0f) hue = Color.Lerp(hue, z.panelHue, z.panelMix);
                foreach (Renderer r in l.transform.parent.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        Material m = mats[i];
                        if (m == null || !m.HasProperty(EmissionId) || !m.IsKeywordEnabled("_EMISSION") || m.name.Contains("__zone")) continue;
                        Color e0 = m.GetColor(EmissionId);
                        mats[i] = Copy(m, room.id + "_" + ColorUtility.ToHtmlStringRGB(hue), c => c.SetColor(EmissionId, hue * e0.maxColorComponent));
                        done.Add(mats[i]);
                        changed = true;
                    }
                    if (changed) { r.sharedMaterials = mats; EditorUtility.SetDirty(r); }
                }
            }
            return done.Count;
        }

        /// <summary>A copy of the material for this zone (one asset for each source and key, made again on each build).</summary>
        private static Material Copy(Material src, string key, System.Action<Material> edit)
        {
            string path = $"{Folder}/{src.name}__zone_{key}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(src);
            m.name = $"{src.name}__zone_{key}";
            edit(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static RoomTint Tint(Room room, Zone z)
        {
            if (!room.TryGetComponent(out RoomTint t)) t = room.gameObject.AddComponent<RoomTint>();
            t.purple = z.tintA;
            t.blue = z.tintB;
            t.strength = z.tintStrength * (1f - z.dial);
            t.ambient = z.ambient;
            t.probe = room.GetComponentInChildren<ReflectionProbe>(true);
            EditorUtility.SetDirty(t);
            return t;
        }

        // ── G18 warm 3 ──────────────────────────────

        private static string WarmHall(Room room, Zone z, Transform marker)
        {
            // The tables and the cloth top of each (the highest renderer wider than 0.6 m).
            var tables = room.GetComponentsInChildren<Transform>(true)
                .Where(t => System.Text.RegularExpressions.Regex.IsMatch(t.name, "^Dining_Table_[A-Z]$") || G18BackTables.Contains(t.name)).ToList();
            var tops = new List<Vector3>();
            foreach (Transform t in tables)
            {
                Renderer[] rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) if (!r.name.ToLowerInvariant().Contains("glass")) b.Encapsulate(r.bounds);
                float topY = rs.Where(r => r.bounds.size.x > 0.6f).Select(r => r.bounds.max.y).DefaultIfEmpty(b.max.y).Max();
                tops.Add(new Vector3(b.center.x, topY, b.center.z));
            }
            // The lamps: gold over the tables, the bar and the chandeliers (the chandeliers x1.5); every other lamp amber and down; the skylight
            // fills stay blue and go further down.
            int pools = 0, warmed = 0, sky = 0;
            foreach (Light l in room.GetComponentsInChildren<Light>(true).Where(l => IsLamp(l, room)))
            {
                string path = Path(l.transform, room.transform).ToLowerInvariant();
                bool pool = path.Contains("chandelier") || path.Contains("candle") || path.Contains("bar");
                if (!pool && l.type == LightType.Spot) { Vector3 p = l.transform.position; pool = tops.Any(t => new Vector2(t.x - p.x, t.z - p.z).magnitude < 1.5f); }
                bool fill = path.Contains("fill");
                if (pool) { l.color = WarmGold; if (path.Contains("chandelier")) l.intensity *= 1.5f; pools++; }
                else if (!path.Contains("sky")) { l.color = WarmFill; l.intensity *= fill ? 0.4f : 0.2f; warmed++; }
                else { l.intensity *= fill ? 0.06f : 0.12f; sky++; }
                EditorUtility.SetDirty(l);
            }
            // A pin spot over each table, and a candle on it (a copy of a candle of the hall candelabrum and its flame, with a small glow).
            Transform candle = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Hall_Candelabrum_Candle_0")
                ?? Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Hall_Candelabrum_Candle_0");
            Transform flame = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Hall_Candelabrum_Flame_0");
            int candles = 0;
            for (int i = 0; i < tops.Count; i++)
            {
                var go = new GameObject("Pin_" + i);
                go.transform.SetParent(marker, false);
                go.transform.position = tops[i] + Vector3.up * 2.8f;
                go.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                Light pin = go.AddComponent<Light>();
                pin.type = LightType.Spot; pin.spotAngle = 90f; pin.innerSpotAngle = 40.5f; pin.range = 5.8f;
                pin.color = WarmGold; pin.intensity = 30f; pin.shadows = LightShadows.Hard;
                if (candle == null) continue;
                Renderer cr = candle.GetComponentInChildren<Renderer>();
                float lift = cr != null ? candle.position.y - cr.bounds.min.y : 0f;
                Vector3 at = tops[i] + new Vector3(0.12f, lift, 0.08f);
                GameObject c = Object.Instantiate(candle.gameObject, at, candle.rotation, marker);
                c.name = "Candle_" + i;
                foreach (Collider col in c.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
                if (flame != null)
                {
                    GameObject fl = Object.Instantiate(flame.gameObject, at + (flame.position - candle.position), flame.rotation, marker);
                    fl.name = "Flame_" + i;
                    foreach (Collider col in fl.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
                }
                var glow = new GameObject("CandleGlow_" + i);
                glow.transform.SetParent(marker, false);
                glow.transform.position = at + Vector3.up * 0.35f;
                Light gl = glow.AddComponent<Light>();
                gl.type = LightType.Point; gl.range = 1.8f; gl.intensity = 1.2f; gl.color = WarmGold; gl.shadows = LightShadows.None;
                candles++;
            }
            // The blue hour: the honeycomb glass deep blue, three blue lights outside it, the cold spot through it, the frame's shadows.
            string cold = "no honeycomb glass";
            Renderer glass = room.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.Contains("honeycomb_glass") && !r.name.Contains("Silhouette"));
            foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true).Where(r => { string n = r.name.ToLowerInvariant(); return (n.Contains("window") || n.Contains("honeycomb_glass")) && !n.Contains("silhouette"); }))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null || (m.renderQueue < 2450 && !m.name.ToLowerInvariant().Contains("glass")) || !m.HasProperty(BaseId) || m.name.Contains("__zone")) continue;
                    mats[i] = Copy(m, room.id + "_bluehour", c => c.SetColor(BaseId, BlueHour));
                }
                r.sharedMaterials = mats;
                string ln = r.name.ToLowerInvariant();
                if (ln.Contains("window_wall") || ln.Contains("honeycomb")) r.shadowCastingMode = ln.Contains("glass") ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
                EditorUtility.SetDirty(r);
            }
            foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true).Where(r => { string n = r.name.ToLowerInvariant(); return (n.Contains("window_wall") || n.Contains("honeycomb")) && !n.Contains("glass"); }))
            { r.shadowCastingMode = ShadowCastingMode.TwoSided; EditorUtility.SetDirty(r); }
            if (glass != null)
            {
                Bounds bb = glass.bounds;
                Vector3 outward = bb.center - room.Centre; outward.y = 0f; outward.Normalize();
                Vector3 along = bb.size.x > bb.size.z ? Vector3.right : Vector3.forward;
                float half = Mathf.Max(bb.size.x, bb.size.z) * 0.35f;
                for (int i = -1; i <= 1; i++)
                {
                    var go = new GameObject("BlueHour_" + (i + 1));
                    go.transform.SetParent(marker, false);
                    go.transform.position = bb.center + along * (half * i) + outward * 2f + Vector3.up * 0.5f;
                    Light bl = go.AddComponent<Light>();
                    bl.type = LightType.Point; bl.shadows = LightShadows.None; bl.range = 7f; bl.intensity = 6f;
                    bl.color = new Color(BlueHour.r, BlueHour.g, BlueHour.b);
                }
                Vector3 pos = bb.center + outward * 3f + Vector3.up * (bb.extents.y * 0.9f);
                Vector3 target = bb.center - outward * 6f; target.y = room.BaseY;
                var moonGo = new GameObject("ColdSpot");
                moonGo.transform.SetParent(marker, false);
                moonGo.transform.position = pos;
                moonGo.transform.rotation = Quaternion.LookRotation(target - pos);
                Light moon = moonGo.AddComponent<Light>();
                moon.type = LightType.Spot; moon.spotAngle = 80f; moon.innerSpotAngle = 48f; moon.range = 30f;
                moon.color = Moon; moon.intensity = 300f; moon.shadows = LightShadows.Hard; moon.shadowStrength = 1f;
                cold = $"the cold spot at {pos} to {target}";
            }
            // The glossy terrazzo: a G18 copy of the floor material.
            string floor = "";
            foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true).Where(r => r.name.Contains("Floor") && r.transform.parent != null && r.transform.parent.name == "[Surfaces]"))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null || !m.HasProperty(SmoothId) || m.name.Contains("__zone")) continue;
                    float s0 = m.GetFloat(SmoothId);
                    mats[i] = Copy(m, room.id + "_gloss", c => c.SetFloat(SmoothId, Mathf.Max(s0, 0.85f)));
                    floor += $", floor {r.name} {m.name} {s0:0.00} to {mats[i].GetFloat(SmoothId):0.00}";
                }
                r.sharedMaterials = mats;
                EditorUtility.SetDirty(r);
            }
            // The light fog, warm (RoomFog: exponential squared; 0.055 gives about the haze of the test's exponential 0.03 at 10 m).
            var fogGo = new GameObject("Fog");
            fogGo.transform.SetParent(marker, false);
            var fog = fogGo.AddComponent<GlorifiedBody.Rendering.RoomFog>();
            fog.roomId = room.id; fog.colour = new Color(0.12f, 0.08f, 0.05f); fog.density = 0.055f;
            // The RE grade with a warmer split toning, as a local volume over the room (a copy of the level's grade).
            string grade = LocalGrade(room, marker, "G18Warm", p =>
            {
                if (!p.TryGet(out SplitToning split)) return;
                split.active = true;
                split.shadows.Override(new Color(0.53f, 0.5f, 0.44f));
                split.highlights.Override(new Color(0.6f, 0.5f, 0.38f));
                split.balance.Override(0f);
                EditorUtility.SetDirty(split);
            }, 1f);
            return $", {tables.Count} tables, {pools} pools gold, {warmed} lamps amber, {sky} sky fills down, {candles} candles, {cold}{floor}, {grade}";
        }


        private static readonly HashSet<string> gradesMade = new HashSet<string>();

        /// <summary>A local grade volume over the room, under its [ZoneLight] marker: a box trigger (Default layer) with the profile
        /// GB_Act1Grade_&lt;key&gt;.asset, a copy of the level's grade changed by edit (made once for each key in a build).</summary>
        private static string LocalGrade(Room room, Transform marker, string key, System.Action<VolumeProfile> edit, float priority)
        {
            const string src = "Assets/_Game/Rendering/Grade/GB_Act1Grade.asset";
            string path = $"Assets/_Game/Rendering/Grade/GB_Act1Grade_{key}.asset";
            if (gradesMade.Add(path))
            {
                AssetDatabase.DeleteAsset(path);
                if (!AssetDatabase.CopyAsset(src, path)) return "no grade copy";
                var made = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
                edit?.Invoke(made);
                EditorUtility.SetDirty(made);
            }
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            // Under the room's [ZoneLight] marker: Act1Grade.Add clears its [Grade] root on each run, and a patch skips a marked room.
            Transform parent = marker;
            Transform old = parent.Find("Grade_" + room.id);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("Grade_" + room.id);
            go.transform.SetParent(parent, false);
            go.transform.position = room.transform.position + new Vector3((room.rect.x + room.rect.z) * 0.5f, room.height * 0.5f, (room.rect.y + room.rect.w) * 0.5f);
            go.transform.rotation = Quaternion.identity;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(room.rect.z - room.rect.x, room.height + 1f, room.rect.w - room.rect.y);
            // The Default layer, as Act1LightPass.Box: the cameras read volumes on the Default layer only (volumeLayerMask = 1). Round 661: on
            // Ignore Raycast (r655) the G18 grade did nothing.
            go.layer = 0;
            Volume v = go.AddComponent<Volume>();
            v.isGlobal = false;
            v.priority = priority;
            v.blendDistance = 0f;
            v.sharedProfile = p;
            return $"local grade {path} under {parent.name}";
        }

        // ── The reflections ──────────────────────────────

        /// <summary>Each zone room's probe takes a copy of its baked cubemap in the zone's hue (RP_&lt;room&gt;_zone.exr), as the play test did:
        /// each texel takes the hue at its own brightness, plus a little of the hue. Run after every probe bake (Act1World calls it).</summary>
        public static void Reflections(string scenePath, string probeFolder)
        {
            bool flip = System.Environment.GetEnvironmentVariable("GB_TINT_FLIP") != "0";
            float baseY = Luma(GlorifiedBody.Story.Act1WalkMode.Ambient.linear);
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int n = 0;
            var missing = new List<string>();
            foreach (Room room in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(r => r.id))
            {
                if (!Zones.TryGetValue(room.id, out Zone z) || !room.TryGetComponent(out RoomTint tint)) continue;
                ReflectionProbe probe = room.GetComponentInChildren<ReflectionProbe>(true);
                Texture plain = probe != null ? AssetDatabase.LoadAssetAtPath<Texture>($"{probeFolder}/RP_{room.id}.exr") : null;
                if (plain == null && probe != null) plain = probe.customBakedTexture;
                string srcPath = plain != null ? AssetDatabase.GetAssetPath(plain) : "";
                var cube = plain as Cubemap;
                if (probe == null || cube == null || !srcPath.EndsWith(".exr") || srcPath.EndsWith("_zone.exr")) { missing.Add(room.id); continue; }
                string dst = $"{probeFolder}/RP_{room.id}_zone.exr";
                if (AssetDatabase.LoadAssetAtPath<Texture>(dst) == null && !AssetDatabase.CopyAsset(srcPath, dst)) { missing.Add(room.id + " (copy)"); continue; }
                Color ha = z.reflectA.maxColorComponent > 0f ? z.reflectA : z.tintA, hb = z.reflectB.maxColorComponent > 0f ? z.reflectB : z.tintB;
                Color hueA = ha.linear / Mathf.Max(0.001f, Luma(ha.linear)), hueB = hb.linear / Mathf.Max(0.001f, Luma(hb.linear));
                Color hue = Color.Lerp(hueA, hueB, 0.35f);
                int size = cube.width;
                var strip = new Texture2D(size * 6, size, TextureFormat.RGBAFloat, false, true);
                for (int f = 0; f < 6; f++)
                {
                    Color[] px = cube.GetPixels((CubemapFace)f, 0);
                    for (int i = 0; i < px.Length; i++)
                    {
                        Color c = px[i];
                        Color o = Color.Lerp(c, hue * Luma(c), z.reflect * (1f - z.dial)) + hue * (baseY * z.reflectAdd * (1f - z.dial));
                        o.a = c.a;
                        px[i] = o;
                    }
                    if (flip)
                        for (int j = 0; j < size / 2; j++)
                            for (int i = 0; i < size; i++)
                                (px[j * size + i], px[(size - 1 - j) * size + i]) = (px[(size - 1 - j) * size + i], px[j * size + i]);
                    strip.SetPixels(f * size, 0, size, size, px);
                }
                System.IO.File.WriteAllBytes(dst, strip.EncodeToEXR(Texture2D.EXRFlags.CompressZIP));
                Object.DestroyImmediate(strip);
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
                var made = AssetDatabase.LoadAssetAtPath<Cubemap>(dst);
                if (made == null) { missing.Add(room.id + " (import)"); continue; }
                tint.probe = probe;
                tint.plainReflection = cube;
                tint.tintReflection = made;
                probe.customBakedTexture = made;
                EditorUtility.SetDirty(tint);
                EditorUtility.SetDirty(probe);
                n++;
                Debug.Log($"[ZoneLight] {room.id}: the reflection {dst}");
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[ZoneLight] {scene.name}: {n} zone reflections" + (missing.Count > 0 ? "; none for " + string.Join(", ", missing) : ""));
        }
    }
}
#endif
