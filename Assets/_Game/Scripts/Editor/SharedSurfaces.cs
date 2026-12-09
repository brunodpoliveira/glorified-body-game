#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using GlorifiedBody.Automation;
using GlorifiedBody.Editor.Automation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// The T52 surface textures and the GALLOP signs (2026-11-17): the maps in Assets/_Game/Art/Shared/Surfaces/
    /// (tools/shared_surfaces.py copies them from the renders folder), their import settings and one URP Lit material
    /// per thing (M_Shared_&lt;thing&gt;.mat, ASSET_NAMES.md section 3). No room uses them yet: the real level is not
    /// started. A room tints the base colour (T52 README 1: the same felt is grey in W9 and warm in G12).
    /// Rebuild: tools/shared_surfaces.py, then tools/unity.sh exec GlorifiedBody.Editor.SharedSurfaces.BuildAll.
    /// The check: tools/unity.sh exec GlorifiedBody.Editor.SharedSurfaces.CheckSheet (one cell per material).
    /// </summary>
    public static class SharedSurfaces
    {
        public const string Folder = "Assets/_Game/Art/Shared/Surfaces";
        public const int MaxSize = 2048;
        public const int Aniso = 8;

        public enum Look { Opaque, Cutout, Transparent }
        public enum Wrap { Repeat, Clamp, RepeatU }

        /// <summary>One thing: its maps, its surface and its wrap. Smoothness and metal from the T52 README notes.</summary>
        public sealed class Spec
        {
            public string Thing;
            public float Smoothness;
            public float Metallic;
            public Look Look = Look.Opaque;
            public Wrap Wrap = Wrap.Repeat;
            public bool DoubleSided;
            /// <summary>The HDR multiplier of the Emission map; 0 = no emission.</summary>
            public float Emission;
            /// <summary>Alpha from the brightness of the colour map (a decal made without an alpha channel).</summary>
            public bool AlphaFromGray;
            /// <summary>A sign or a decal: in the check it stands on a plain backing, not on a floor.</summary>
            public bool Sign;
        }

        private static Spec S(string thing, float smoothness, float metallic = 0f) =>
            new Spec { Thing = thing, Smoothness = smoothness, Metallic = metallic };

        /// <summary>Every thing. Only chrome is a metal; the rest are dielectric, matte unless the README calls them polished, glazed or wet.</summary>
        public static readonly Spec[] All =
        {
            // T52 batch A (N1 to N9)
            S("carpet_felt", 0.05f),
            S("terrazzo", 0.6f),          // polished
            S("concrete_block", 0.15f),   // the wall check: roughness 0.85
            S("concrete_floor", 0.25f),
            S("white_panel", 0.45f),
            S("black_panel", 0.35f),      // the lacquered wall of H9 is a glossier copy at the build
            S("painted_steel", 0.4f),
            S("painted_plaster", 0.2f),
            S("wood_veneer", 0.45f),
            // T52 batch B (N10 to N17)
            S("rubber_floor", 0.2f),
            S("foam_mats", 0.15f),
            S("tile_white", 0.7f),        // glazed
            S("quarry_tile", 0.35f),
            S("stone_block", 0.15f),
            new Spec { Thing = "steel_grating", Smoothness = 0.45f, Look = Look.Cutout, DoubleSided = true }, // round 399: a welded bar grating with real holes (tools/fx/surfaces399.py)
            new Spec { Thing = "glass_block", Smoothness = 0.82f, Emission = 0.85f }, // round 399: the glass roof of G13b, daylight behind it
            S("raised_floor", 0.35f),
            new Spec { Thing = "plastic_sheeting", Smoothness = 0.75f, Look = Look.Transparent, DoubleSided = true }, // alpha from the luminance (README 3.7)
            // N18 to N20
            S("brain_flesh", 0.7f),       // wet: roughness 0.3 (README 3.9)
            new Spec { Thing = "snow_frost", Smoothness = 0.3f, Look = Look.Transparent }, // a layer over any ground (README 3.10)
            S("roller_shutter", 0.35f),
            // Round 290, the room identity (N21 to N24, T52 README §3.14)
            S("vinyl_speckle", 0.45f),    // sheet vinyl, satin
            S("ceiling_tile", 0.08f),     // acoustic mineral tile
            S("wall_sheet", 0.5f),        // hygienic wall sheet, satin
            S("safety_floor", 0.25f),     // anti-slip vinyl
            // Round 294, the cold of W16 (T52 README §3.15, N25 to N27): frost on the walls, the floor and the metal
            S("frost_panel", 0.35f),      // white insulated panels under hoarfrost
            S("frost_floor", 0.3f),       // grey anti-slip floor dusted with frost
            S("frost_steel", 0.5f, 0.5f), // brushed steel plate under frost: half metal
            // Round 672, three new ceilings (T52 README, N28 to N30)
            S("chapel_ceiling", 0.35f),   // N28: black granite coffers, a soft polish (G4)
            S("ceiling_tile_dark", 0.08f), // N29: dark slate mineral tiles in a black frame (G9)
            S("server_ceiling", 0.3f),    // N30: gunmetal perforated steel panels, painted (G9b)
            // The reused T22 and T47 textures, their 2048 T52 maps (R1 to R8)
            S("tile_black", 0.75f),       // glazed
            S("ceiling_grid", 0.2f),
            S("granite_black", 0.8f),     // polished
            S("granite_studs", 0.7f),
            S("chrome", 0.8f, 1f),        // brushed chrome: the only metal
            S("board_concrete", 0.12f),
            S("panel_concrete", 0.2f),    // the wet forecourt of the coda is a glossier copy at the build
            S("asphalt", 0.1f),
            // The GALLOP signs (README 3.11)
            new Spec { Thing = "gallop_fascia", Smoothness = 0.4f, Wrap = Wrap.RepeatU, Sign = true },
            new Spec { Thing = "gallop_stripe", Smoothness = 0.4f, Wrap = Wrap.RepeatU, Sign = true },
            new Spec { Thing = "gallop_logo", Smoothness = 0.3f, Wrap = Wrap.Clamp, Look = Look.Cutout, Sign = true },
            new Spec { Thing = "gallop_pump_decal", Smoothness = 0.3f, Wrap = Wrap.Clamp, Sign = true },
            new Spec { Thing = "gallop_shop_sign", Smoothness = 0.3f, Wrap = Wrap.Clamp, Emission = 1.2f, Sign = true },
            new Spec { Thing = "gallop_pole_sign", Smoothness = 0.3f, Wrap = Wrap.Clamp, Emission = 2f, Sign = true },
            // The T22 gear decal (no T52 map): white gear on black, the alpha from the brightness
            new Spec { Thing = "gear_decal", Smoothness = 0.3f, Wrap = Wrap.Clamp, Look = Look.Cutout, AlphaFromGray = true, Sign = true },
        };

        public static string TexturePath(string thing, string map) => $"{Folder}/T_Shared_{thing}_{map}.png";
        public static string MaterialPath(string thing) => $"{Folder}/M_Shared_{thing}.mat";

        /// <summary>The spec of a texture file in the folder, or null. The map is BaseColor, Normal or Emission.</summary>
        public static Spec SpecOf(string assetPath, out string map)
        {
            map = null;
            if (!assetPath.StartsWith(Folder + "/")) return null;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            foreach (Spec s in All)
            {
                string prefix = $"T_Shared_{s.Thing}_";
                if (!name.StartsWith(prefix)) continue;
                string rest = name.Substring(prefix.Length);
                if (rest == "BaseColor" || rest == "Normal" || rest == "Emission")
                {
                    map = rest;
                    return s;
                }
            }
            return null;
        }

        /// <summary>
        /// The import settings (SharedSurfacesImporter applies them on every import). BaseColor and Emission sRGB,
        /// Normal a normal map (OpenGL green up, as T52 made them), mipmaps, 2048, trilinear, aniso 8, high-quality
        /// compression (BC7, BC5 for the normals). A colour map with an alpha keeps it.
        /// </summary>
        public static bool Apply(TextureImporter ti, Spec s, string map)
        {
            var before = EditorJsonUtility.ToJson(ti);
            bool normal = map == "Normal";
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.textureShape = TextureImporterShape.Texture2D;
            ti.sRGBTexture = !normal;
            ti.convertToNormalmap = false;
            ti.flipGreenChannel = false;
            ti.mipmapEnabled = true;
            ti.streamingMipmaps = true; // 2026-11-26: on. Off, every texture of the whole level stayed at full size in video memory (1477 MB of a 2 GB card): the frames went 4x slower
            ti.maxTextureSize = MaxSize;
            ti.npotScale = TextureImporterNPOTScale.ToNearest;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = Aniso;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.isReadable = false;
            bool alpha = map == "BaseColor" && (s.Look != Look.Opaque || s.AlphaFromGray);
            ti.alphaSource = !alpha ? TextureImporterAlphaSource.None
                : s.AlphaFromGray ? TextureImporterAlphaSource.FromGrayScale : TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = alpha;
            ti.mipMapsPreserveCoverage = alpha && s.Look == Look.Cutout; // thin bars stay at a distance (round 399)
            if (ti.mipMapsPreserveCoverage) ti.alphaTestReferenceValue = 0.5f;
            ti.wrapModeU = s.Wrap == Wrap.Clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.wrapModeV = s.Wrap == Wrap.Repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.wrapModeW = TextureWrapMode.Clamp;
            return EditorJsonUtility.ToJson(ti) != before;
        }

        [MenuItem("GlorifiedBody/Content/Build Shared Surfaces (T52 textures, materials)", priority = 27)]
        public static void BuildAll()
        {
            int fixedImports = 0, made = 0, missing = 0;
            var problems = new List<string>();
            AssetDatabase.Refresh();
            foreach (Spec s in All)
            {
                foreach (string map in new[] { "BaseColor", "Normal", "Emission" })
                {
                    string path = TexturePath(s.Thing, map);
                    if (!File.Exists(path)) continue;
                    var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti == null) { problems.Add($"not a texture: {path}"); continue; }
                    if (Apply(ti, s, map)) { ti.SaveAndReimport(); fixedImports++; }
                }
                Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(s.Thing, "BaseColor"));
                if (baseMap == null) { problems.Add($"no BaseColor for {s.Thing}"); missing++; continue; }
                Texture2D normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(s.Thing, "Normal"));
                Texture2D emissionMap = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(s.Thing, "Emission"));
                if (s.Emission > 0f && emissionMap == null) problems.Add($"no Emission map for {s.Thing}");
                BuildMaterial(s, baseMap, normalMap, emissionMap);
                made++;
            }
            AssetDatabase.SaveAssets();
            foreach (string p in problems) Debug.LogError("[SharedSurfaces] " + p);
            Debug.Log($"[SharedSurfaces] {made} materials, {fixedImports} imports changed, {missing} missing.");
            if (Application.isBatchMode && problems.Count > 0) EditorApplication.Exit(1); // else the run quits normally
        }

        /// <summary>One thing only: its imports and its material (round 399: a new surface, with no rebuild of the others).</summary>
        public static Material BuildOne(string thing)
        {
            Spec s = System.Array.Find(All, x => x.Thing == thing);
            if (s == null) return null;
            foreach (string map in new[] { "BaseColor", "Normal", "Emission" })
                if (File.Exists(TexturePath(thing, map)) && AssetImporter.GetAtPath(TexturePath(thing, map)) is TextureImporter ti && Apply(ti, s, map)) ti.SaveAndReimport();
            Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(thing, "BaseColor"));
            if (baseMap == null) return null;
            return BuildMaterial(s, baseMap, AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(thing, "Normal")), AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(thing, "Emission")));
        }

        private static Material BuildMaterial(Spec s, Texture2D baseMap, Texture2D normalMap, Texture2D emissionMap)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            string path = MaterialPath(s.Thing);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = $"M_Shared_{s.Thing}" };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader) m.shader = shader;

            m.SetFloat("_WorkflowMode", 1f); // metallic
            m.SetTexture("_BaseMap", baseMap);
            m.SetColor("_BaseColor", Color.white); // the room's tint goes here at the build
            m.SetTexture("_BumpMap", normalMap);
            m.SetFloat("_BumpScale", 1f);
            m.SetTexture("_MetallicGlossMap", null);
            m.SetFloat("_Metallic", s.Metallic);
            m.SetFloat("_Smoothness", s.Smoothness);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.SetFloat("_SpecularHighlights", 1f);
            m.SetFloat("_EnvironmentReflections", 1f);
            m.SetFloat("_ReceiveShadows", 1f);
            m.SetFloat("_Surface", s.Look == Look.Transparent ? 1f : 0f);
            m.SetFloat("_Blend", 0f); // alpha
            m.SetFloat("_AlphaClip", s.Look == Look.Cutout ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Cull", s.DoubleSided ? (float)CullMode.Off : (float)CullMode.Back);

            if (s.Emission > 0f && emissionMap != null)
            {
                m.SetTexture("_EmissionMap", emissionMap);
                m.SetColor("_EmissionColor", Color.white * s.Emission);
                // A script-made URP Lit material with emission needs BakedEmissive, or URP drops _EMISSION on a later
                // import (the game CLAUDE.md, T38). FixupEmissiveFlag keeps it while the colour is not black.
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                m.SetTexture("_EmissionMap", null);
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            // URP's own setup: the blend states, the queue, the keywords (_NORMALMAP, _EMISSION, _ALPHATEST_ON, transparent).
            global::UnityEditor.BaseShaderGUI.SetMaterialKeywords(m, global::UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------------------------------------------------
        // The check: every material on a 2 m wall and a 2 m floor, under the light of the Demo world (DemoWorld:
        // flat ambient 0.32, 0.32, 0.35, a sun of 0.9 at 55, 30 with hard shadows). Not saved: an unsaved scene.
        // One 800 x 800 cell per material in <run dir>/surface_cells/; tools/shared_surfaces.py sheet makes the sheet.
        // ---------------------------------------------------------------------------------------------------------

        [MenuItem("GlorifiedBody/Checks/Shared Surfaces Sheet (cells in Temp/surface_cells)", priority = 62)]
        public static void CheckSheet()
        {
            string runDir = AutomationArgs.Get("-gbRunDir", Path.Combine(Directory.GetCurrentDirectory(), "Temp"));
            string outDir = Path.Combine(runDir, "surface_cells");
            Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var ambient = new Color(0.32f, 0.32f, 0.35f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(ambient.linear);
            RenderSettings.ambientProbe = sh;
            RenderSettings.skybox = null;
            // A neutral reflection (the ambient grey): the built-in default sky turned the chrome and the polished
            // floors blue in the first sheet. A room gets its own reflection probes at the build.
            var cube = new Cubemap(16, TextureFormat.RGBA32, false);
            var grey = new Color[16 * 16];
            for (int i = 0; i < grey.Length; i++) grey[i] = ambient;
            for (int f = 0; f < 6; f++) cube.SetPixels(grey, (CubemapFace)f);
            cube.Apply();
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = cube;
            var sun = new GameObject("Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.9f;
            sun.shadows = LightShadows.Hard;
            sun.transform.rotation = Quaternion.Euler(55f, 30f, 0f);

            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.04f, 0.045f);
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.05f;
            cam.transform.position = new Vector3(0.9f, 1.75f, -4.6f);
            cam.transform.LookAt(new Vector3(0f, 0.75f, -0.5f));

            var plain = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            plain.SetColor("_BaseColor", new Color(0.18f, 0.18f, 0.19f));
            plain.SetFloat("_Smoothness", 0.2f);

            int n = 0, failed = 0;
            foreach (Spec s in All)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(s.Thing));
                if (m == null) { Debug.LogError($"[SharedSurfaces] no material for {s.Thing}"); failed++; continue; }
                var root = new GameObject("Cell_" + s.Thing);
                Texture tex = m.GetTexture("_BaseMap");
                float aspect = tex != null ? (float)tex.height / tex.width : 1f;
                Material wallBehind = plain, floorMat = plain;
                if (s.Thing == "plastic_sheeting")
                {
                    wallBehind = Load("concrete_block");
                    floorMat = Load("concrete_floor");
                }
                else if (s.Thing == "snow_frost")
                {
                    wallBehind = Load("panel_concrete");
                    floorMat = Load("panel_concrete");
                }

                if (s.Sign)
                {
                    // The sign at its own aspect, at most 2 m wide and 1.6 m tall, on a plain wall.
                    Quad(root, "Backing", plain, new Vector3(0f, 1f, 0.02f), Quaternion.identity, new Vector3(2.6f, 2.2f, 1f));
                    float w = Mathf.Min(2f, 1.6f / aspect), h = w * aspect;
                    Quad(root, "Sign", m, new Vector3(0f, 0.15f + h * 0.5f + (h < 1f ? 0.5f : 0f), 0f), Quaternion.identity, new Vector3(w, h, 1f));
                    Quad(root, "Floor", plain, new Vector3(0f, 0f, -1f), Quaternion.Euler(90f, 0f, 0f), new Vector3(2.6f, 2f, 1f));
                }
                else if (s.Look == Look.Transparent)
                {
                    Quad(root, "Wall", wallBehind, new Vector3(0f, 1f, 0.3f), Quaternion.identity, new Vector3(2f, 2f, 1f));
                    Quad(root, "Floor", floorMat, new Vector3(0f, 0f, -0.85f), Quaternion.Euler(90f, 0f, 0f), new Vector3(2f, 2.3f, 1f));
                    if (s.Thing == "plastic_sheeting")
                        Quad(root, "Sheet", m, new Vector3(0f, 1f, 0f), Quaternion.identity, new Vector3(2f, 2f, 1f));
                    else
                    {
                        Quad(root, "SnowWall", m, new Vector3(0f, 1f, 0.29f), Quaternion.identity, new Vector3(2f, 2f, 1f));
                        Quad(root, "SnowFloor", m, new Vector3(0f, 0.005f, -0.85f), Quaternion.Euler(90f, 0f, 0f), new Vector3(2f, 2.3f, 1f));
                    }
                }
                else
                {
                    Quad(root, "Wall", m, new Vector3(0f, 1f, 0f), Quaternion.identity, new Vector3(2f, 2f, 1f));
                    Quad(root, "Floor", m, new Vector3(0f, 0f, -1f), Quaternion.Euler(90f, 0f, 0f), new Vector3(2f, 2f, 1f));
                }

                string file = Path.Combine(outDir, $"{n:00}_{s.Thing}.png");
                ShotRenderer.Render(cam, file, 800, 800, useTargetTexture: true); // the first render warms the shaders
                if (ShotRenderer.Render(cam, file, 800, 800, useTargetTexture: true)) n++;
                else { Debug.LogError($"[SharedSurfaces] render failed: {s.Thing}"); failed++; }
                Object.DestroyImmediate(root);
            }
            Debug.Log($"[SharedSurfaces] check: {n} cells in {outDir}, {failed} failed.");
            if (Application.isBatchMode && (failed > 0 || n == 0)) EditorApplication.Exit(1); // else the run quits normally
        }

        private static Material Load(string thing) => AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(thing));

        private static void Quad(GameObject parent, string name, Material m, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(parent.transform, false);
            q.transform.localPosition = pos;
            q.transform.localRotation = rot;
            q.transform.localScale = scale;
            q.GetComponent<MeshRenderer>().sharedMaterial = m;
        }
    }

    /// <summary>The import settings of SharedSurfaces on every texture of its folder, from the first import on.</summary>
    public sealed class SharedSurfacesImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            SharedSurfaces.Spec s = SharedSurfaces.SpecOf(assetPath, out string map);
            if (s == null) return;
            SharedSurfaces.Apply((TextureImporter)assetImporter, s, map);
        }
    }
}
#endif
