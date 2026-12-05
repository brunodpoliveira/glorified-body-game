#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GlorifiedBody.Automation;
using GlorifiedBody.Editor.Automation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GlorifiedBody.Editor.Props
{
    /// <summary>
    /// The built props of round 399 (no stock model exists): the carriers of the logs, the keys, the candles, the cake, the kitchen
    /// things, the hand truck. tools/props_built_blender.py models them (Assets/_Game/Art/Shared/Props/&lt;thing&gt;/SM_Shared_&lt;thing&gt;.fbx,
    /// metres, the front at +z, the UV in metres). BuildAll makes the URP Lit materials of each folder and PF_Shared_&lt;thing&gt;.prefab.
    /// The metals are part metal only (0.5 to 0.65): a full metal shows only what it reflects, so it is black in a dark room.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Props.BuiltProps.BuildAll; the check shots: BuiltProps.Sheet.
    /// </summary>
    public static class BuiltProps
    {
        public const string Folder = StockProps.Folder;
        public const string Surfaces = "Assets/_Game/Art/Shared/Surfaces";

        public enum Mount { Floor, Wall, Ceiling }

        /// <summary>The props: the mount of the pivot, and if the prefab has a solid box (not the papers and the keys).</summary>
        public static readonly (string thing, Mount mount, bool solid)[] Things =
        {
            ("tape_recorder", Mount.Floor, false), ("dictaphone", Mount.Floor, false), ("reservation_book", Mount.Floor, false), ("logbook", Mount.Floor, false),
            ("in_tray", Mount.Floor, true), ("comment_box", Mount.Floor, true), ("car_key", Mount.Floor, false), ("office_key", Mount.Floor, false),
            ("fuse", Mount.Floor, false), ("sunglasses", Mount.Floor, false), ("pill_capsule", Mount.Floor, false), ("candelabrum", Mount.Floor, true),
            ("candle_stand", Mount.Floor, true), ("birthday_cake", Mount.Floor, true), ("broadcast_radio", Mount.Floor, true), ("walk_in_freezer", Mount.Floor, true),
            ("range_hood", Mount.Ceiling, true), ("heat_lamp", Mount.Ceiling, false), ("pot_set", Mount.Wall, false), ("hand_truck", Mount.Floor, true),
            ("chandelier", Mount.Ceiling, false), ("chapel_pew", Mount.Floor, true), ("paper_flat", Mount.Floor, false), ("paper_pinned", Mount.Wall, false), ("laminated_card", Mount.Floor, false),
        };

        private readonly struct Look
        {
            public readonly Color colour; public readonly float metal, smooth; public readonly string surface; public readonly float tiling; public readonly Color glow; public readonly bool both;
            public Look(float r, float g, float b, float metal, float smooth, string surface = null, float tiling = 1f, Color glow = default, float a = 1f, bool both = false)
            { colour = new Color(r, g, b, a); this.metal = metal; this.smooth = smooth; this.surface = surface; this.tiling = tiling; this.glow = glow; this.both = both; }
        }

        /// <summary>The materials by the name of their slot. Colours sRGB. A surface is a T52 texture (its normal map too), in tiles a metre.</summary>
        private static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
        {
            // metals
            { "steel", new Look(0.74f, 0.75f, 0.78f, 0.55f, 0.62f, "chrome", 0.7f) }, { "steel_light", new Look(0.82f, 0.83f, 0.85f, 0.5f, 0.6f) },
            { "steel_dark", new Look(0.36f, 0.37f, 0.4f, 0.5f, 0.5f) }, { "chrome", new Look(0.86f, 0.87f, 0.9f, 0.6f, 0.78f) },
            { "silver", new Look(0.88f, 0.87f, 0.84f, 0.6f, 0.74f) }, { "brass", new Look(0.83f, 0.64f, 0.3f, 0.6f, 0.66f) }, { "iron", new Look(0.13f, 0.13f, 0.14f, 0.35f, 0.42f) },
            // plastics, rubber
            { "plastic_dark", new Look(0.2f, 0.2f, 0.22f, 0f, 0.46f) }, { "plastic_black", new Look(0.075f, 0.075f, 0.08f, 0f, 0.5f) }, { "plastic_white", new Look(0.86f, 0.85f, 0.81f, 0f, 0.5f) },
            { "plastic_smoke", new Look(0.24f, 0.25f, 0.28f, 0f, 0.62f) }, { "rubber", new Look(0.09f, 0.09f, 0.09f, 0f, 0.22f) }, { "key_red", new Look(0.72f, 0.1f, 0.08f, 0f, 0.55f) },
            { "paint_red", new Look(0.66f, 0.11f, 0.08f, 0.1f, 0.55f) }, { "glass_dark", new Look(0.05f, 0.06f, 0.07f, 0f, 0.9f) }, { "lens", new Look(0.03f, 0.03f, 0.035f, 0.2f, 0.92f, both: true) },
            { "laminate", new Look(0.86f, 0.88f, 0.9f, 0f, 0.8f) }, { "slot", new Look(0.02f, 0.02f, 0.02f, 0f, 0.2f) }, { "pen", new Look(0.08f, 0.1f, 0.22f, 0.1f, 0.7f) },
            // paper, cloth, leather, wood
            { "paper", new Look(0.93f, 0.92f, 0.87f, 0f, 0.12f, both: true) }, { "label", new Look(0.9f, 0.88f, 0.8f, 0f, 0.2f) }, { "label_red", new Look(0.68f, 0.14f, 0.1f, 0f, 0.35f) },
            { "ink", new Look(0.07f, 0.08f, 0.16f, 0f, 0.2f) }, { "ink_line", new Look(0.62f, 0.66f, 0.74f, 0f, 0.1f) }, { "ribbon", new Look(0.6f, 0.06f, 0.08f, 0f, 0.4f) },
            { "leather_red", new Look(0.34f, 0.07f, 0.07f, 0f, 0.42f) }, { "cloth_navy", new Look(0.1f, 0.14f, 0.28f, 0f, 0.16f, "carpet_felt", 4f) }, { "cloth_maroon", new Look(0.36f, 0.08f, 0.1f, 0f, 0.2f) },
            { "cloth_grille", new Look(0.36f, 0.3f, 0.22f, 0f, 0.12f, "carpet_felt", 6f) }, { "wood", new Look(1f, 0.92f, 0.82f, 0f, 0.4f, "wood_veneer", 0.8f) }, { "wood_dark", new Look(0.88f, 0.74f, 0.62f, 0f, 0.42f, "wood_veneer", 0.8f) },
            // ceramic, icing, wax
            { "ceramic", new Look(0.9f, 0.89f, 0.85f, 0f, 0.66f) }, { "icing", new Look(0.95f, 0.91f, 0.83f, 0f, 0.36f) }, { "icing_pink", new Look(0.9f, 0.56f, 0.66f, 0f, 0.4f) }, { "icing_red", new Look(0.68f, 0.08f, 0.1f, 0f, 0.45f) },
            { "wax", new Look(0.94f, 0.9f, 0.8f, 0f, 0.4f, glow: new Color(0.06f, 0.045f, 0.02f)) }, { "wick", new Look(0.08f, 0.07f, 0.06f, 0f, 0.1f) },
            { "candle_blue", new Look(0.3f, 0.5f, 0.85f, 0f, 0.4f) }, { "candle_yellow", new Look(0.95f, 0.82f, 0.3f, 0f, 0.4f) }, { "candle_red", new Look(0.85f, 0.25f, 0.25f, 0f, 0.4f) },
            // what glows
            { "candle_flame", new Look(1f, 0.72f, 0.28f, 0f, 0.1f, glow: new Color(3.2f, 1.7f, 0.5f)) }, { "bulb", new Look(1f, 0.82f, 0.55f, 0f, 0.4f, glow: new Color(2.6f, 1.6f, 0.75f)) },
            { "lamp_glass", new Look(1f, 0.95f, 0.86f, 0f, 0.4f, glow: new Color(1.5f, 1.25f, 0.95f), both: true) }, { "lamp_red", new Look(0.8f, 0.1f, 0.08f, 0f, 0.6f, glow: new Color(0.9f, 0.08f, 0.05f)) },
            { "lamp_green", new Look(0.1f, 0.7f, 0.2f, 0f, 0.6f, glow: new Color(0.08f, 0.8f, 0.2f)) }, { "led_blue", new Look(0.1f, 0.3f, 0.5f, 0f, 0.6f, glow: new Color(0.1f, 0.55f, 0.9f)) },
            { "dial_glow", new Look(0.9f, 0.75f, 0.45f, 0f, 0.5f, glow: new Color(0.75f, 0.5f, 0.2f)) },
            // the capsule (the drug's colour comes on a copy: CapsuleMaterial)
            { "shell_a", new Look(0.8f, 0.3f, 0.2f, 0f, 0.82f) }, { "shell_b", new Look(0.93f, 0.92f, 0.9f, 0f, 0.82f) }, { "band", new Look(0.7f, 0.7f, 0.7f, 0f, 0.8f) },
        };

        public static string PrefabPath(string thing) => $"{Folder}/{thing}/PF_Shared_{thing}.prefab";
        public static GameObject Prefab(string thing) => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(thing));

        public static void BuildAll()
        {
            AssetDatabase.Refresh();
            var problems = new List<string>();
            var report = new StringBuilder();
            int done = 0;
            foreach ((string thing, Mount mount, bool solid) in Things)
            {
                string fbx = $"{Folder}/{thing}/SM_Shared_{thing}.fbx";
                var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
                if (mi == null) { problems.Add($"{thing}: no model (tools/props_built.sh)"); continue; }
                StockProps.Apply(mi);
                var names = new List<string>();
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(fbx)) if (o is Renderer r) foreach (Material m in r.sharedMaterials) if (m != null && !names.Contains(m.name)) names.Add(m.name);
                foreach (KeyValuePair<AssetImporter.SourceAssetIdentifier, Object> e in mi.GetExternalObjectMap()) if (!names.Contains(e.Key.name)) names.Add(e.Key.name);
                foreach (string raw in names)
                {
                    string slot = raw.StartsWith("M_Shared_" + thing + "_") ? raw.Substring(("M_Shared_" + thing + "_").Length) : raw;
                    if (!Looks.TryGetValue(slot, out Look look)) { problems.Add($"{thing}: no look for the slot {slot}"); continue; }
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), BuildMaterial(thing, slot, look));
                }
                mi.SaveAndReimport();
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                var root = new GameObject("PF_Shared_" + thing);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                inst.transform.SetParent(root.transform, false);
                Renderer[] rs = inst.GetComponentsInChildren<Renderer>();
                Bounds b = rs[0].bounds;
                int tris = 0;
                foreach (Renderer r in rs)
                {
                    b.Encapsulate(r.bounds);
                    Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    for (int i = 0; i < mesh.subMeshCount; i++) tris += (int)mesh.GetIndexCount(i) / 3;
                    foreach (Material m in r.sharedMaterials)
                        if (m == null || !AssetDatabase.GetAssetPath(m).StartsWith(Folder)) problems.Add($"{thing}: the material {(m == null ? "none" : m.name)} is not remapped");
                }
                if (solid)
                {
                    BoxCollider box = root.AddComponent<BoxCollider>();
                    box.center = b.center;
                    box.size = Vector3.Max(b.size, Vector3.one * 0.02f);
                }
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(thing), out bool ok);
                Object.DestroyImmediate(root);
                if (!ok) problems.Add($"{thing}: the prefab did not save");
                else done++;
                report.AppendLine($"{thing,-18} {mount,-8} {b.size.x:0.000} x {b.size.y:0.000} x {b.size.z:0.000} m, min {b.min.ToString("0.000")}, {tris} tris, solid {solid}");
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[BuiltProps] {done} of {Things.Length} prefabs\n{report}");
            if (problems.Count > 0) throw new Exception("[BuiltProps] " + string.Join("; ", problems));
        }

        private static Material BuildMaterial(string thing, string slot, Look look)
        {
            string path = $"{Folder}/{thing}/M_Shared_{thing}_{slot}.mat";
            Material m = Lit(path, look.colour, look.metal, look.smooth);
            Texture2D colour = look.surface != null ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{Surfaces}/T_Shared_{look.surface}_BaseColor.png") : null;
            Texture2D normal = look.surface != null ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{Surfaces}/T_Shared_{look.surface}_Normal.png") : null;
            m.SetTexture("_BaseMap", colour);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 0.5f);
            m.SetTextureScale("_BaseMap", Vector2.one * look.tiling);
            m.SetFloat("_Cull", look.both ? (float)CullMode.Off : (float)CullMode.Back);
            Glow(m, look.glow);
            global::UnityEditor.BaseShaderGUI.SetMaterialKeywords(m, global::UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A URP Lit material asset of a plain colour (made once, then set again).</summary>
        public static Material Lit(string path, Color colour, float metal, float smooth)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                m = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetFloat("_WorkflowMode", 1f);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        public static void Glow(Material m, Color glow)
        {
            bool on = glow.maxColorComponent > 0.001f;
            m.SetColor("_EmissionColor", on ? glow : Color.black);
            // A script-made URP Lit material with emission needs BakedEmissive, or URP drops _EMISSION later (T38).
            m.globalIlluminationFlags = on ? MaterialGlobalIlluminationFlags.BakedEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            if (on) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
        }

        /// <summary>The coloured half of a drug capsule: the item's own colour, no glow (Bruno, 2026-12-04: "no illumination like the physics objects").</summary>
        public static Material CapsuleMaterial(string itemId, Color colour)
        {
            Material m = Lit($"{Folder}/pill_capsule/M_Shared_pill_capsule_{itemId}.mat", colour, 0f, 0.82f);
            Glow(m, Color.black);
            return m;
        }

        // ------------------------------------------------------------------ the check shots

        /// <summary>Each prefab three-quarter from the front, 420 px, to renders/game/act1_slice/r399/shots (an unsaved scene).</summary>
        public static void Sheet()
        {
            string outDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/act1_slice/r399/shots");
            Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ambient = new Color(0.36f, 0.36f, 0.39f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(ambient.linear);
            RenderSettings.ambientProbe = sh;
            RenderSettings.skybox = null;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Hard;
            sun.transform.rotation = Quaternion.Euler(50f, 150f, 0f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.09f, 0.1f);
            cam.fieldOfView = 30f;
            var grey = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            grey.SetColor("_BaseColor", new Color(0.32f, 0.32f, 0.33f));
            grey.SetFloat("_Smoothness", 0.1f);
            int failed = 0;
            foreach ((string thing, Mount mount, bool _) in Things)
            {
                GameObject prefab = Prefab(thing);
                if (prefab == null) { failed++; continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                Renderer[] rs = go.GetComponentsInChildren<Renderer>();
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                float span = Mathf.Max(b.size.x, b.size.y, b.size.z);
                GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.GetComponent<MeshRenderer>().sharedMaterial = grey;
                q.transform.localScale = Vector3.one * span * 5f;
                if (mount == Mount.Wall) { q.transform.position = new Vector3(0f, 0f, -0.001f); q.transform.rotation = Quaternion.Euler(0f, 180f, 0f); }
                else if (mount == Mount.Ceiling) { q.transform.position = new Vector3(0f, b.min.y - span * 0.3f, 0f); q.transform.rotation = Quaternion.Euler(90f, 0f, 0f); }
                else { q.transform.position = Vector3.up * -0.001f; q.transform.rotation = Quaternion.Euler(90f, 0f, 0f); }
                float radius = b.extents.magnitude, dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
                cam.nearClipPlane = Mathf.Max(0.005f, dist - radius * 3f);
                cam.farClipPlane = dist + radius * 8f;
                bool flat = b.size.y < span * 0.4f;
                cam.transform.position = b.center + new Vector3(0.6f, flat ? 1f : 0.45f, 1f).normalized * dist;
                cam.transform.LookAt(b.center);
                if (!ShotRenderer.Render(cam, Path.Combine(outDir, thing + ".png"), 420, 420, useTargetTexture: true)) failed++;
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(q);
            }
            Debug.Log($"[BuiltProps] the check shots in {outDir}, {failed} failed");
        }
    }
}
#endif
