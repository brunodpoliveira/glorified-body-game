using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using GlorifiedBody.Rooms;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The light test of round 641 (a TEST for Bruno, 2026-12-08: "Yes, run the test"; not the game). One colour for each room, as in
    /// the Belly frames: the lamps of the room, its RoomTint ambient and its reflection probe take the colour; the materials keep theirs.
    /// PerfPlaythrough calls it with GB_PERF_ZONE=1 (GB_PERF_ROOMS=W9,W7,G18). Set(room, k): k 0 is the light of today, 1 the over-the-top
    /// values below, 0.6 the dial-down (each value 60 % of the way from today to the over-the-top). Grade(false) takes the colour loss
    /// of the grade away (saturation 0 in place of -45). Restore puts everything back. Nothing is saved in the scene or in an asset.
    /// </summary>
    public static class ZoneLightTest
    {
        public sealed class Zone
        {
            public string room;
            /// <summary>The lamp colours: every lamp takes A, every bEvery-th lamp takes B (0: none).</summary>
            public Color lampA, lampB;
            public int bEvery;
            /// <summary>The intensity of each lamp at the full colour, on top of the factor that keeps its brightness.</summary>
            public float lampGain;
            /// <summary>The RoomTint: the two sides of the ambient and its strength.</summary>
            public Color tintA, tintB;
            public float tintStrength;
            /// <summary>The share of each reflection that takes the colour, and the colour added to all of it.</summary>
            public float reflect, reflectAdd;
            /// <summary>The windows (G18: the blue hour). A clear colour: none.</summary>
            public Color window;
            public float windowLight;
        }

        public static readonly Zone[] Zones =
        {
            new Zone { room = "W9", lampA = new Color(0.58f, 0.16f, 1f), lampB = new Color(0.18f, 0.38f, 1f), bEvery = 0, lampGain = 1.35f,
                tintA = new Color(0.62f, 0.15f, 1f), tintB = new Color(0.3f, 0.22f, 1f), tintStrength = 1.4f, reflect = 0.9f, reflectAdd = 0.6f },
            new Zone { room = "W7", lampA = new Color(0.18f, 1f, 0.32f), lampB = new Color(0.3f, 1f, 0.5f), bEvery = 0, lampGain = 1.35f,
                tintA = new Color(0.2f, 1f, 0.3f), tintB = new Color(0.12f, 0.9f, 0.45f), tintStrength = 1.4f, reflect = 0.9f, reflectAdd = 0.6f },
            new Zone { room = "G18", lampA = new Color(1f, 0.5f, 0.08f), lampB = new Color(1f, 0.76f, 0.42f), bEvery = 3, lampGain = 1.6f,
                tintA = new Color(1f, 0.55f, 0.12f), tintB = new Color(1f, 0.72f, 0.35f), tintStrength = 1.7f, reflect = 0.9f, reflectAdd = 0.8f,
                window = new Color(0.08f, 0.2f, 0.85f, 0.6f), windowLight = 5f },
        };

        /// <summary>The colour push of round 649 (the "Belly push"): purer, deeper lamp colours with no white in the mix, a stronger
        /// RoomTint, fewer warm-white lamps in G18. Push true makes Of() give these.</summary>
        public static readonly Zone[] PushZones =
        {
            new Zone { room = "W9", lampA = new Color(0.45f, 0.05f, 1f), lampB = new Color(0.45f, 0.05f, 1f), bEvery = 0, lampGain = 1.5f,
                tintA = new Color(0.5f, 0.05f, 1f), tintB = new Color(0.3f, 0.08f, 1f), tintStrength = 2.2f, reflect = 1f, reflectAdd = 1f },
            new Zone { room = "W7", lampA = new Color(0.05f, 1f, 0.15f), lampB = new Color(0.05f, 1f, 0.15f), bEvery = 0, lampGain = 1.5f,
                tintA = new Color(0.08f, 1f, 0.15f), tintB = new Color(0.04f, 0.85f, 0.3f), tintStrength = 2.2f, reflect = 1f, reflectAdd = 1f },
            new Zone { room = "G18", lampA = new Color(1f, 0.62f, 0f), lampB = new Color(1f, 0.8f, 0.5f), bEvery = 6, lampGain = 1.7f,
                tintA = new Color(1f, 0.6f, 0f), tintB = new Color(1f, 0.68f, 0.12f), tintStrength = 2.2f, reflect = 1f, reflectAdd = 1f,
                window = new Color(0.04f, 0.14f, 0.9f, 0.7f), windowLight = 6f },
        };

        public static bool Push;

        public static Zone Of(string room) => (Push ? PushZones : Zones).FirstOrDefault(z => z.room == room);

        /// <summary>The words that keep a light out of the colour: a screen, a sign, a button is not a lamp of the room.</summary>
        private static readonly string[] NotLamps = { "screen", "monitor", "tv", "sign", "exit", "led", "button", "laser", "muzzle", "fire", "spark" };

        private static readonly Dictionary<Light, (Color c, float i, bool useTemp)> lights = new Dictionary<Light, (Color, float, bool)>();
        private static readonly Dictionary<Renderer, Material[]> renderers = new Dictionary<Renderer, Material[]>();
        private static readonly List<GameObject> made = new List<GameObject>();
        private static readonly List<Material> instances = new List<Material>();
        private static readonly Dictionary<Material, (Color baseC, Color emis, bool hasEmis)> matOrig = new Dictionary<Material, (Color, Color, bool)>();
        private static RoomTint tint, addedTint;
        private static (Color a, Color b, float s, Texture probeTex) tintOrig;
        private static Cubemap cube;
        private static Room current;
        private static float bump;
        private static readonly Dictionary<Volume, VolumeProfile> volumes = new Dictionary<Volume, VolumeProfile>();

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), BaseId = Shader.PropertyToID("_BaseColor");

        private static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        private static bool IsLamp(Light l)
        {
            string n = (l.name + " " + (l.transform.parent != null ? l.transform.parent.name : "")).ToLowerInvariant();
            return l.type != LightType.Directional && !NotLamps.Any(w => n.Contains(w));
        }

        /// <summary>Logs the lights, the emissive renderers and the windows of the room (the first look at a room).</summary>
        public static void Report(Room room)
        {
            foreach (Light l in room.GetComponentsInChildren<Light>(true))
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[Zone] {0} light {1} ({2}) {3} colour {4} i {5:0.00} range {6:0.0} temp {7} shadows {8} lamp {9} flicker {10} on {11}",
                    room.id, Path(l.transform, room.transform), l.type, l.enabled, l.color, l.intensity, l.range, l.useColorTemperature ? l.colorTemperature.ToString("0") : "off", l.shadows, IsLamp(l), l.GetComponent<GlorifiedBody.Rendering.LightFlicker>() != null, l.isActiveAndEnabled));
            foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    bool emis = m.IsKeywordEnabled("_EMISSION") && m.HasProperty(EmissionId) && m.GetColor(EmissionId).maxColorComponent > 0.05f;
                    bool window = r.name.ToLowerInvariant().Contains("window") || r.name.ToLowerInvariant().Contains("glass");
                    if (emis || window)
                        Debug.Log($"[Zone] {room.id} renderer {Path(r.transform, room.transform)} mat {m.name} shader {m.shader.name} queue {m.renderQueue} base {(m.HasProperty(BaseId) ? m.GetColor(BaseId).ToString() : "-")} emission {(m.HasProperty(EmissionId) ? m.GetColor(EmissionId).ToString() : "-")} on {emis} bounds {r.bounds.center} {r.bounds.size}");
                }
            }
            if (room.TryGetComponent(out RoomTint t))
                Debug.Log($"[Zone] {room.id} tint {t.purple} {t.blue} {t.strength} probe {(t.probe != null ? t.probe.name : "none")} plain {(t.plainReflection != null ? t.plainReflection.name + " " + t.plainReflection.width + " " + (t.plainReflection as Cubemap)?.format + " mips " + t.plainReflection.mipmapCount + " readable " + t.plainReflection.isReadable : "none")}");
        }

        private static string Path(Transform t, Transform root)
        {
            string p = t.name;
            for (Transform x = t.parent; x != null && x != root; x = x.parent) p = x.name + "/" + p;
            return p;
        }

        /// <summary>The room at k (0: today, 1: over the top). The values of today are kept the first time.</summary>
        public static void Set(Room room, float k)
        {
            if (current != room) { Restore(); current = room; }
            Zone z = Of(room.id);
            if (z == null) return;
            // The lamps: the colour, and the intensity that keeps the brightness of the lamp (a violet light at the same intensity is a third as bright).
            int n = 0;
            foreach (Light l in room.GetComponentsInChildren<Light>(true).OrderBy(l => l.transform.position.x).ThenBy(l => l.transform.position.z))
            {
                if (!IsLamp(l)) continue;
                if (!lights.ContainsKey(l)) lights[l] = (l.color, l.intensity, l.useColorTemperature);
                (Color c0, float i0, bool temp0) = lights[l];
                Color white = temp0 ? c0 * Mathf.CorrelatedColorTemperatureToRGB(l.colorTemperature) : c0;
                Color want = z.bEvery > 0 && n % z.bEvery == z.bEvery - 1 ? z.lampB : z.lampA;
                n++;
                if (k <= 0f) { l.color = c0; l.intensity = i0; l.useColorTemperature = temp0; Flicker(l, i0); continue; }
                Color c = Color.Lerp(white, want, k);
                float keep = Mathf.Clamp(Mathf.Pow(Luma(white.linear) / Mathf.Max(0.02f, Luma(c.linear)), Env("GB_ZONE_KEEPPOW", 0.8f)), 1f, Env("GB_ZONE_KEEPMAX", 4f));
                l.useColorTemperature = false;
                l.color = c;
                l.intensity = i0 * keep * (1f + (z.lampGain * Env("GB_ZONE_GAIN_" + room.id, 1f) - 1f) * k);
                Flicker(l, l.intensity);
            }
            // The glow of each lamp's own panel follows its lamp (the panel is small; no machine lights the room).
            foreach (Light l in lights.Keys.Where(x => x != null && x.type == LightType.Spot && x.transform.parent != null && x.GetComponentInParent<Room>() == room))
            {
                foreach (Renderer r in l.transform.parent.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.sharedMaterials.Any(m => m != null && m.HasProperty(EmissionId) && m.IsKeywordEnabled("_EMISSION"))) continue;
                    foreach (Material m in Instances(r))
                    {
                        (Color b0, Color e0, bool has) = matOrig[m];
                        if (!has) continue;
                        Color hue = l.color / Mathf.Max(0.001f, l.color.maxColorComponent);
                        m.SetColor(EmissionId, Color.Lerp(e0, hue * e0.maxColorComponent, k));
                    }
                }
            }
            // The ambient (RoomTint): the room's colour from both sides, stronger. RoomTracker sets it again when the scale changes.
            if (!room.TryGetComponent(out RoomTint t) && addedTint == null)
            {
                // Today the room has no tint: the test adds one at strength 0 (the light of today), so k 0 is the level as it is.
                t = addedTint = room.gameObject.AddComponent<RoomTint>();
                t.probe = room.GetComponentInChildren<ReflectionProbe>(true);
                t.plainReflection = t.probe != null ? t.probe.customBakedTexture : null;
                tint = t;
                tintOrig = (z.tintA, z.tintB, 0f, t.plainReflection);
                Debug.Log($"[Zone] {room.id}: no RoomTint today; a test tint added, probe {(t.probe != null ? t.probe.name : "none")}, cubemap {(t.plainReflection != null ? t.plainReflection.name : "none")}");
            }
            else if (addedTint != null) t = addedTint;
            if (t != null)
            {
                if (tint != t) { tint = t; tintOrig = (t.purple, t.blue, t.strength, t.probe != null ? t.probe.customBakedTexture : null); }
                t.purple = Color.Lerp(tintOrig.a, z.tintA, k);
                t.blue = Color.Lerp(tintOrig.b, z.tintB, k);
                t.strength = Mathf.Lerp(tintOrig.s, z.tintStrength, k);
                bump += 1e-4f;
                RoomTint.Scale = 1f + bump; // RoomTracker builds the probe again on a new scale; the scale also resets the probes' cubemaps
                if (t.probe != null)
                {
                    if (k <= 0f) t.probe.customBakedTexture = tintOrig.probeTex;
                    else
                    {
                        try
                        {
                            Cubemap c = Reflection(t, z, k);
                            if (c != null) t.probe.customBakedTexture = c;
                        }
                        catch (System.Exception e) { Debug.LogWarning("[Zone] the reflection of " + room.id + " failed: " + e.Message); }
                    }
                }
            }
            // The blue hour in the windows (G18): the glass takes a deep blue (its alpha up to the window colour's), and three soft blue
            // lights stand 2 m outside the glass, so the blue comes in through the windows.
            if (z.window.a > 0f)
            {
                foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true).Where(r => { string n = r.name.ToLowerInvariant(); return (n.Contains("window") || n.Contains("honeycomb_glass")) && !n.Contains("silhouette"); }))
                {
                    foreach (Material m in Instances(r))
                    {
                        (Color b0, Color e0, bool has) = matOrig[m];
                        if (m.renderQueue < 2450 && !m.name.ToLowerInvariant().Contains("glass")) continue;
                        if (m.HasProperty(BaseId)) m.SetColor(BaseId, Color.Lerp(b0, z.window, k));
                    }
                    if (!r.name.ToLowerInvariant().Contains("honeycomb_glass") || made.Count > 0) continue;
                    Bounds bb = r.bounds;
                    Vector3 outward = bb.center - room.Centre; outward.y = 0f;
                    Vector3 along = bb.size.x > bb.size.z ? Vector3.right : Vector3.forward;
                    float half = Mathf.Max(bb.size.x, bb.size.z) * 0.35f;
                    for (int i = -1; i <= 1; i++)
                    {
                        var go = new GameObject("ZoneTest_BlueHour_" + i);
                        go.transform.position = bb.center + along * (half * i) + outward.normalized * 2f + Vector3.up * 0.5f;
                        Light bl = go.AddComponent<Light>();
                        bl.type = LightType.Point;
                        bl.shadows = LightShadows.None;
                        bl.range = 7f;
                        bl.color = new Color(z.window.r, z.window.g, z.window.b);
                        made.Add(go);
                    }
                }
                foreach (GameObject go in made) { Light bl = go.GetComponent<Light>(); bl.color = new Color(z.window.r, z.window.g, z.window.b); bl.intensity = z.windowLight * k; bl.enabled = k > 0f; }
            }
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[Zone] {0} at {1:0.00}: {2} lamps coloured, tint {3} {4} strength {5:0.00}, {6} blue-hour lights",
                room.id, k, n, tint != null ? tint.purple.ToString() : "-", tint != null ? tint.blue.ToString() : "-", tint != null ? tint.strength : 0f, made.Count));
        }

        /// <summary>A number from the environment (the tuning between runs, no compile), or the default.</summary>
        private static float Env(string name, float fallback) =>
            float.TryParse(System.Environment.GetEnvironmentVariable(name), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : fallback;

        private static void Flicker(Light l, float i)
        {
            var f = l.GetComponent<GlorifiedBody.Rendering.LightFlicker>();
            if (f == null) return;
            typeof(GlorifiedBody.Rendering.LightFlicker).GetField("baseIntensity", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(f, i);
        }

        private static IEnumerable<Material> Instances(Renderer r)
        {
            if (!renderers.ContainsKey(r))
            {
                renderers[r] = r.sharedMaterials;
                Material[] copies = r.sharedMaterials.Select(m => m != null ? new Material(m) : null).ToArray();
                foreach (Material m in copies.Where(m => m != null))
                {
                    instances.Add(m);
                    bool has = m.HasProperty(EmissionId) && m.IsKeywordEnabled("_EMISSION");
                    matOrig[m] = (m.HasProperty(BaseId) ? m.GetColor(BaseId) : Color.white, m.HasProperty(EmissionId) ? m.GetColor(EmissionId) : Color.black, has);
                }
                r.sharedMaterials = copies;
            }
            return r.sharedMaterials.Where(m => m != null);
        }

        /// <summary>The probe's cubemap of today with the room's colour: each texel takes the hue at its own brightness, plus a little of the colour.</summary>
        private static Cubemap Reflection(RoomTint t, Zone z, float k)
        {
            var plain = (t.plainReflection != null ? t.plainReflection : tintOrig.probeTex) as Cubemap;
            if (plain == null || !plain.isReadable) { Debug.LogWarning("[Zone] no readable cubemap for " + t.name); return null; }
            int size = plain.width, mips = plain.mipmapCount;
            if (cube == null || cube.width != size || cube.mipmapCount != mips)
            {
                if (cube != null) Object.Destroy(cube);
                cube = new Cubemap(size, TextureFormat.RGBAHalf, mips) { name = "ZoneTest_" + t.name };
            }
            Color hueA = z.tintA.linear / Mathf.Max(0.001f, Luma(z.tintA.linear));
            Color hueB = z.tintB.linear / Mathf.Max(0.001f, Luma(z.tintB.linear));
            float baseY = Luma(GlorifiedBody.Story.Act1WalkMode.Ambient.linear);
            Color hue = Color.Lerp(hueA, hueB, 0.35f);
            for (int f = 0; f < 6; f++)
                for (int m = 0; m < mips; m++)
                {
                    Color[] px = plain.GetPixels((CubemapFace)f, m);
                    for (int i = 0; i < px.Length; i++)
                    {
                        Color c = px[i];
                        float y = Luma(c);
                        Color col = hue * y;
                        Color o = Color.Lerp(c, col, z.reflect * k) + hue * (baseY * z.reflectAdd * k);
                        o.a = c.a;
                        px[i] = o;
                    }
                    cube.SetPixels(px, (CubemapFace)f, m);
                }
            cube.Apply(false);
            return cube;
        }

        /// <summary>The grade: false takes its colour loss away (saturation 0); true gives the grade back.</summary>
        public static void Grade(bool colourLoss) => Grade(colourLoss ? "milky" : "flat");

        /// <summary>
        /// The grade of the room, a run-time switch on the level's global volume (a copy of its profile; the asset is not touched).
        /// milky: the grade of today (round 411/423). flat: saturation 0. none (round 651): every effect off but the Neutral tonemapping. belly (round 649): the black lift off (0),
        /// saturation +20, contrast +25, no warm split toning, less haze. belly_soft (the guard of round 404): the same with the shadows
        /// lifted a little (lift 0.012, gamma 0.02) and contrast +18.
        /// </summary>
        public static void Grade(string mode)
        {
            foreach (KeyValuePair<Volume, VolumeProfile> p in volumes) if (p.Key != null) { p.Key.profile = null; p.Key.sharedProfile = p.Value; }
            volumes.Clear();
            if (mode == "milky") return;
            foreach (Volume v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (v.sharedProfile == null || !v.sharedProfile.Has<ColorAdjustments>() || !v.isGlobal) continue;
                volumes[v] = v.sharedProfile;
                // Volume.profile makes a deep copy of the shared profile (Object.Instantiate would keep its components, and so change the asset in memory).
                v.profile = null;
                VolumeProfile copy = v.profile;
                copy.TryGet(out ColorAdjustments ca);
                bool soft = mode == "belly_soft";
                if (mode == "none")
                {
                    // No RE grade: every effect of the grade off, only its Neutral tonemapping kept (the HDR frame still needs a curve).
                    foreach (VolumeComponent c in copy.components) c.active = c is Tonemapping;
                }
                else if (mode == "flat") ca.saturation.value = 0f;
                else if (mode == "milky_warm")
                {
                    // Round 652: the RE grade with only its split toning warmer (shadows and highlights toward amber); the rest unchanged.
                    if (copy.TryGet(out SplitToning warmSplit))
                    {
                        warmSplit.shadows.value = new Color(0.53f, 0.5f, 0.44f); warmSplit.highlights.value = new Color(0.6f, 0.5f, 0.38f); warmSplit.balance.value = 0f;
                    }
                }
                else
                {
                    ca.saturation.value = 20f;
                    ca.contrast.value = soft ? 18f : 25f;
                    if (copy.TryGet(out LiftGammaGain lgg))
                    {
                        lgg.lift.value = new Vector4(1f, 1f, 1f, soft ? 0.012f : 0f);
                        lgg.gamma.value = new Vector4(1f, 1f, 1f, soft ? 0.02f : 0f);
                    }
                    if (copy.TryGet(out SplitToning split)) split.active = false;
                    if (copy.TryGet(out Bloom bloom)) bloom.intensity.value = 0.5f;
                    if (copy.TryGet(out Vignette vig)) vig.intensity.value = soft ? 0.2f : 0.3f;
                }
                Debug.Log($"[Zone] the grade {v.name} ({v.sharedProfile.name}): {mode}, a deep copy {(copy.components.Count > 0 && !v.sharedProfile.components.Contains(copy.components[0]))}");
            }
        }

        // ---- Round 651: the sauce of the Dining Hall (a TEST; Bruno: the Belly push "lacks sauce ... maybe more shadows, contrast") ----

        private static readonly List<GameObject> sauceMade = new List<GameObject>();
        private static readonly Dictionary<Renderer, ShadowCastingMode> shadowOrig = new Dictionary<Renderer, ShadowCastingMode>();
        private static readonly Dictionary<Material, float> glossOrig = new Dictionary<Material, float>();
        private static (bool fog, FogMode mode, float density, Color colour)? fogOrig;
        private static readonly int SmoothId = Shader.PropertyToID("_Smoothness");
        public static readonly Color SauceGold = new Color(1f, 0.62f, 0f);
        public static readonly Color SauceShadow = new Color(0.05f, 0.08f, 0.2f);
        public static readonly Color SauceMoon = new Color(0.3f, 0.45f, 1f);

        // Round 652 (Bruno: sauce 2 under the RE grade "needs more warm overall lighting"): Warm 1 and 2 warm the hall between the pools.
        // 0: the r651 sauce. 1: a low warm amber ambient, the fills back up part way in amber, a deeper orange gold (the RE grade washes
        // gold toward white). 2: more warm fill, a warmer ambient, wider pins, brighter and warmer chandeliers. The windows, the blue-hour
        // lights outside the glass, the skylight fills and the cold spot stay blue. (Grade "milky_warm" is the warm-split option.)
        public static int Warm;
        public static Color WarmGold => new Color(1f, Env("GB_SAUCE_GOLDG", 0.55f), Env("GB_SAUCE_GOLDB", 0.15f));
        public static readonly Color WarmFill = new Color(1f, 0.6f, 0.28f);
        public static readonly Color[] WarmAmbient = { new Color(0.05f, 0.08f, 0.2f), new Color(0.16f, 0.10f, 0.04f), new Color(0.24f, 0.15f, 0.06f) };

        private static void SauceReset()
        {
            foreach (GameObject go in sauceMade) if (go != null) Object.Destroy(go);
            sauceMade.Clear();
            if (fogOrig.HasValue) { var f = fogOrig.Value; RenderSettings.fog = f.fog; RenderSettings.fogMode = f.mode; RenderSettings.fogDensity = f.density; RenderSettings.fogColor = f.colour; fogOrig = null; }
            foreach (KeyValuePair<Renderer, ShadowCastingMode> p in shadowOrig) if (p.Key != null) p.Key.shadowCastingMode = p.Value;
            shadowOrig.Clear();
            foreach (KeyValuePair<Material, float> p in glossOrig) if (p.Key != null) p.Key.SetFloat(SmoothId, p.Value);
            glossOrig.Clear();
        }

        /// <summary>
        /// The sauce (call after Set; level 0 takes it off). 1, "pools": the gold light only over the tables (a pin spot over each, a candle
        /// cloned from the hall candelabrum on each), the chandeliers and the bar; every other lamp, fill and wash of the room way down; the
        /// shadows in a low blue-hour ambient and blue reflections. 2, "pools + pattern": 1 plus a cold spot outside the honeycomb glass
        /// that throws the honeycomb shadow onto the floor, a blue haze (fog), and a glossier floor.
        /// </summary>
        public static void Sauce(Room room, int level)
        {
            SauceReset();
            if (level <= 0 || room == null) return;
            Zone z = Of(room.id);
            var tables = room.GetComponentsInChildren<Transform>(true).Where(t => System.Text.RegularExpressions.Regex.IsMatch(t.name, "^Dining_Table_[A-Z]$")).ToList();
            var tops = new List<Vector3>();
            foreach (Transform t in tables)
            {
                Renderer[] rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) if (!r.name.ToLowerInvariant().Contains("glass")) b.Encapsulate(r.bounds);
                // the cloth top: the highest renderer that is wider than 0.6 m
                float topY = rs.Where(r => r.bounds.size.x > 0.6f).Select(r => r.bounds.max.y).DefaultIfEmpty(b.max.y).Max();
                tops.Add(new Vector3(b.center.x, topY, b.center.z));
            }
            int pools = 0, down = 0, warmed = 0;
            foreach (Light l in lights.Keys.Where(x => x != null && x.GetComponentInParent<Room>() == room).ToList())
            {
                string path = Path(l.transform, room.transform).ToLowerInvariant();
                bool pool = path.Contains("chandelier") || path.Contains("candle") || path.Contains("bar");
                if (!pool && l.type == LightType.Spot) { Vector3 p = l.transform.position; pool = tops.Any(t => new Vector2(t.x - p.x, t.z - p.z).magnitude < 1.5f); }
                if (pool) { l.color = Warm > 0 ? WarmGold : SauceGold; if (Warm >= 2 && path.Contains("chandelier")) l.intensity *= 1.5f; pools++; }
                else if (Warm > 0 && !path.Contains("sky"))
                {
                    l.color = WarmFill;
                    l.intensity *= path.Contains("fill") ? (Warm >= 2 ? 0.4f : 0.25f) : (Warm >= 2 ? 0.2f : 0.15f);
                    down++; warmed++;
                }
                else { l.intensity *= path.Contains("fill") ? Env("GB_SAUCE_FILL", 0.06f) : Env("GB_SAUCE_REST", 0.12f); down++; }
            }
            // A pin spot over each table, and a candle on it (a copy of a candle of the hall candelabrum and its flame).
            Transform candle = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Hall_Candelabrum_Candle_0");
            Transform flame = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Hall_Candelabrum_Flame_0");
            int candles = 0;
            for (int i = 0; i < tops.Count; i++)
            {
                var go = new GameObject("SauceTest_Pin_" + i);
                float pinH = Env("GB_SAUCE_PINH", 2.4f), pinA = Env("GB_SAUCE_PINANGLE", 50f) + (Warm >= 2 ? 15f : 0f);
                go.transform.position = tops[i] + Vector3.up * pinH;
                go.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                Light pin = go.AddComponent<Light>();
                pin.type = LightType.Spot; pin.spotAngle = pinA; pin.innerSpotAngle = pinA * 0.45f; pin.range = pinH + 3f;
                pin.color = Warm > 0 ? WarmGold : SauceGold; pin.intensity = Env("GB_SAUCE_PIN", 22f); pin.shadows = LightShadows.Hard;
                sauceMade.Add(go);
                if (candle != null)
                {
                    Renderer cr = candle.GetComponentInChildren<Renderer>();
                    float lift = cr != null ? candle.position.y - cr.bounds.min.y : 0f;
                    Vector3 at = tops[i] + new Vector3(0.12f, lift, 0.08f);
                    GameObject c = Object.Instantiate(candle.gameObject, at, candle.rotation);
                    c.name = "SauceTest_Candle_" + i;
                    sauceMade.Add(c);
                    if (flame != null) { GameObject fl = Object.Instantiate(flame.gameObject, at + (flame.position - candle.position), flame.rotation); fl.name = "SauceTest_Flame_" + i; sauceMade.Add(fl); }
                    var glow = new GameObject("SauceTest_CandleGlow_" + i);
                    glow.transform.position = at + Vector3.up * 0.35f;
                    Light gl = glow.AddComponent<Light>();
                    gl.type = LightType.Point; gl.range = 1.8f; gl.intensity = 1.2f; gl.color = new Color(1f, 0.55f, 0.15f); gl.shadows = LightShadows.None;
                    sauceMade.Add(glow);
                    candles++;
                }
            }
            // The shadows: a low blue-hour ambient (not grey), and blue reflections.
            Color amb = WarmAmbient[Mathf.Clamp(Warm, 0, 2)] * Env("GB_SAUCE_AMB", 1f);
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(amb);
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientProbe = sh;
            if (tint != null && tint.probe != null)
            {
                var blue = new Zone { room = room.id, tintA = Warm > 0 ? WarmFill : z.window.a > 0f ? new Color(z.window.r, z.window.g, z.window.b) : SauceMoon, tintB = SauceMoon, reflect = 0.9f, reflectAdd = 0.4f };
                try { Cubemap c = Reflection(tint, blue, 1f); if (c != null) tint.probe.customBakedTexture = c; } catch (System.Exception e) { Debug.LogWarning("[Zone] sauce reflection: " + e.Message); }
            }
            string extra = "";
            if (level >= 2)
            {
                Renderer glass = room.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.Contains("honeycomb_glass") && !r.name.Contains("Silhouette"));
                foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true).Where(r => r.name.ToLowerInvariant().Contains("window_wall") || r.name.ToLowerInvariant().Contains("honeycomb")))
                {
                    shadowOrig[r] = r.shadowCastingMode;
                    r.shadowCastingMode = r.name.Contains("glass") ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided; // two sided: the light is behind the frame
                }
                if (glass != null)
                {
                    Bounds bb = glass.bounds;
                    Vector3 outward = bb.center - room.Centre; outward.y = 0f; outward.Normalize();
                    Vector3 pos = bb.center + outward * Env("GB_SAUCE_OUT", 1.5f) + Vector3.up * (bb.extents.y * 0.9f);
                    Vector3 target = bb.center - outward * 6f; target.y = room.BaseY;
                    var go = new GameObject("SauceTest_Moon");
                    go.transform.position = pos;
                    go.transform.rotation = Quaternion.LookRotation(target - pos);
                    Light moon = go.AddComponent<Light>();
                    float moonA = Env("GB_SAUCE_MOONANGLE", 100f); moon.type = LightType.Spot; moon.spotAngle = moonA; moon.innerSpotAngle = moonA * 0.6f; moon.range = 30f;
                    moon.color = SauceMoon; moon.intensity = Env("GB_SAUCE_MOON", 60f); moon.shadows = LightShadows.Hard; moon.shadowStrength = 1f;
                    sauceMade.Add(go);
                    extra += $", the moon spot at {pos} to {target}, angle {moon.spotAngle:0} intensity {moon.intensity:0}, frame shadows {shadowOrig.Count} renderers";
                }
                fogOrig = (RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogDensity, RenderSettings.fogColor);
                RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential;
                RenderSettings.fogDensity = Env("GB_SAUCE_FOG", 0.03f); RenderSettings.fogColor = Warm >= 2 ? new Color(0.12f, 0.08f, 0.05f) : new Color(0.06f, 0.08f, 0.16f);
                foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true).Where(r => r.name.Contains("Floor") && r.transform.parent != null && r.transform.parent.name == "[Surfaces]"))
                    foreach (Material m in Instances(r))
                        if (m.HasProperty(SmoothId)) { if (!glossOrig.ContainsKey(m)) glossOrig[m] = m.GetFloat(SmoothId); m.SetFloat(SmoothId, Mathf.Max(glossOrig[m], Env("GB_SAUCE_GLOSS", 0.85f))); extra += $", floor {r.name} {m.name} smoothness {glossOrig[m]:0.00} to {m.GetFloat(SmoothId):0.00}"; }
            }
            Debug.Log($"[Zone] sauce {level} in {room.id}: {tops.Count} tables (pin {Env("GB_SAUCE_PINANGLE", 50f):0} deg at {Env("GB_SAUCE_PINH", 2.4f):0.0} m, {Env("GB_SAUCE_PIN", 22f):0}), {pools} pool lights gold, {down} lights down (warm {Warm}: {warmed} in amber), {candles} candles (candle {(candle != null ? "found" : "none")}, flame {(flame != null ? "found" : "none")}), ambient {amb}{extra}");
        }

        /// <summary>Everything back as it was.</summary>
        public static void Restore()
        {
            SauceReset();
            foreach (KeyValuePair<Light, (Color c, float i, bool useTemp)> p in lights)
                if (p.Key != null) { p.Key.color = p.Value.c; p.Key.intensity = p.Value.i; p.Key.useColorTemperature = p.Value.useTemp; Flicker(p.Key, p.Value.i); }
            lights.Clear();
            foreach (KeyValuePair<Renderer, Material[]> p in renderers) if (p.Key != null) p.Key.sharedMaterials = p.Value;
            renderers.Clear();
            foreach (Material m in instances) Object.Destroy(m);
            instances.Clear();
            matOrig.Clear();
            foreach (GameObject go in made) Object.Destroy(go);
            made.Clear();
            if (tint != null)
            {
                tint.purple = tintOrig.a; tint.blue = tintOrig.b; tint.strength = tintOrig.s;
                if (tint.probe != null) tint.probe.customBakedTexture = tintOrig.probeTex;
                if (tint == addedTint) Object.Destroy(addedTint);
                addedTint = null;
                tint = null;
            }
            RoomTint.Scale = 1f;
            Grade("milky");
            Push = false;
            Warm = 0;
            current = null;
        }
    }
}
