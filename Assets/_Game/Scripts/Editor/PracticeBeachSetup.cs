using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Characters;
using GlorifiedBody.Story;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// Builds Scenes/PracticeBeach.unity, the practice room of a load (round 533, Bruno: "it should be the black beach, with only one
    /// camera and tight invisible walls"; reference/generic/practice_room/black_beach_cliff_sea_stacks.webp). One fixed camera looks
    /// from the dunes out to sea: a strip of black sand 12 by 8 m between invisible walls, the surf at its far edge, the grey sea, a
    /// tan cliff in the fog on the left and three black sea stacks out to sea. She stands in the middle, four dummies in front of her
    /// (PracticeDummy: they come back), two washed-up crates for the throw. Run: tools/unity.sh exec GlorifiedBody.Editor.PracticeBeachSetup.Build
    /// </summary>
    public static class PracticeBeachSetup
    {
        public const string ScenePath = MenuLoopSetup.ScenesFolder + "/" + PracticeBeach.SceneName + ".unity";
        private const string ArtFolder = "Assets/_Game/Art/PracticeBeach";

        // The play strip: x -6 to 6, z -3.5 to 4.5. The shore (the wash) at z 5.5.
        private const float HalfWidth = 6f, NearZ = -3.5f, FarZ = 4.5f, ShoreZ = 5.6f;
        private static readonly Color Fog = new Color(0.652f, 0.691f, 0.727f); // the haze over the horizon of the painted plate

        [MenuItem("Glorified/Build Practice Beach")]
        public static void Build()
        {
            Scene scene = MenuLoopSetup.OpenOrCreate(ScenePath);
            foreach (GameObject root in scene.GetRootGameObjects().ToList()) Object.DestroyImmediate(root); // built whole each time

            // Light and air: low grey cloud, soft light, fog that eats the far cliff.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.40f, 0.42f, 0.45f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Fog;
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 170f;
            var sun = new GameObject("Directional Light");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.86f, 0.89f, 0.93f);
            light.intensity = 0.9f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.45f;
            sun.transform.rotation = Quaternion.Euler(58f, -25f, 0f);

            // The one camera, from the dunes over her shoulder to the sea.
            Vector3 eye = new Vector3(0f, 2.9f, -9.2f), look = new Vector3(0f, 1.52f, 2.0f); // 7 degrees down: 17 degrees of sky over the horizon
            Camera camera = MenuLoopSetup.EnsureCamera(eye, look, 48f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Fog;
            camera.farClipPlane = 400f;
            GameObject camerasRoot = MenuLoopSetup.EnsureRoot("[Cameras]");
            FixedCameraDirector director = MenuLoopSetup.EnsureComponent<FixedCameraDirector>(camerasRoot);
            FixedCamera beachCam = MenuLoopSetup.EnsureFixedCamera(camerasRoot, "Cam_Beach", eye, look, 48f);
            director.SetDefaultCamera(beachCam);

            // The ground: black sand to the shore, then the sea.
            GameObject sand = Plane("Sand", new Vector3(0f, 0f, (ShoreZ - 40f) / 2f), new Vector2(160f, ShoreZ + 40f),
                Lit("sand", new Color(0.5f, 0.5f, 0.52f), 0.32f, Tex("T_beach_sand"), new Vector2(40f, 12f)), collider: true);
            sand.isStatic = true;
            Plane("Sea", new Vector3(0f, -0.06f, ShoreZ - 1f + 150f), new Vector2(420f, 300f),
                Lit("sea", new Color(0.70f, 0.76f, 0.80f), 0.5f, Tex("T_beach_sea"), new Vector2(24f, 16f)), collider: false);
            // The wet band at the edge of the sea: the sand darker and shiny.
            Plane("WetSand", new Vector3(0f, 0.004f, ShoreZ - 1.2f), new Vector2(160f, 2.4f),
                Lit("wet_sand", new Color(0.32f, 0.34f, 0.38f), 0.85f, Tex("T_beach_sand"), new Vector2(40f, 0.6f)), collider: false);

            // The surf: three wash strips at the shore, two wave lines that roll in from the sea.
            Material foam = Foam();
            Surf("Wash_A", new Vector3(0f, 0.02f, ShoreZ), 2.4f, foam, BeachSurf.Kind.Wash, 7f, 0f, 1.3f, 0.8f, 2.5f);
            Surf("Wash_B", new Vector3(-30f, 0.021f, ShoreZ + 0.6f), 2.0f, foam, BeachSurf.Kind.Wash, 8.5f, 0.4f, 1.0f, 0.65f, -3.5f);
            Surf("Wash_C", new Vector3(30f, 0.022f, ShoreZ + 0.2f), 2.2f, foam, BeachSurf.Kind.Wash, 6.2f, 0.7f, 1.1f, 0.7f, 4f);
            Surf("Wave_A", new Vector3(0f, -0.02f, ShoreZ + 12f), 1.6f, foam, BeachSurf.Kind.Wave, 7f, 0.15f, 10f, 0.4f, -2f);

            // The far view is a painted plate (Nano Banana Pro, round 533: renders/game_design/practice_beach/beach_plate_v1_1.png): the sky,
            // the tan cliff in the fog on the left, the three black sea stacks. Its bottom edge is the horizon: it stands upright 29 m from
            // the camera, its foot at the camera's height (the horizon of the 3D sea), closer than the fog's start, so the fog leaves it.
            // The 3D sea under it fades into the fog, whose colour is the plate's own haze at the horizon.
            Plate(eye);

            // The walls: tight, unseen (Bruno's pick). 0.5 m thick, as the training room, so a run step does not pass them.
            GameObject walls = MenuLoopSetup.EnsureRoot("[Walls]");
            Wall(walls, "Wall_Far", new Vector3(0f, 1.5f, FarZ + 0.25f), new Vector3(HalfWidth * 2f + 1f, 3f, 0.5f));
            Wall(walls, "Wall_Near", new Vector3(0f, 1.5f, NearZ - 0.25f), new Vector3(HalfWidth * 2f + 1f, 3f, 0.5f));
            Wall(walls, "Wall_East", new Vector3(HalfWidth + 0.25f, 1.5f, (NearZ + FarZ) / 2f), new Vector3(0.5f, 3f, FarZ - NearZ + 1f));
            Wall(walls, "Wall_West", new Vector3(-HalfWidth - 0.25f, 1.5f, (NearZ + FarZ) / 2f), new Vector3(0.5f, 3f, FarZ - NearZ + 1f));

            // Her, the dummies (each with its place, PracticeDummy), two crates the sea left.
            CharacterCatalog catalog = MenuLoopSetup.LoadCatalog();
            MenuLoopSetup.EnsureLucy(catalog, new Vector3(0f, 0f, -1.6f), 0f);
            var spots = new[]
            {
                ("Dummy_A", new Vector3(-3.6f, 0f, 2.4f), "soldier"),
                ("Dummy_B", new Vector3(-1.2f, 0f, 3.3f), "guard"),
                ("Dummy_C", new Vector3(1.3f, 0f, 3.2f), "soldier"),
                ("Dummy_D", new Vector3(3.7f, 0f, 2.3f), "guard"),
            };
            GameObject places = MenuLoopSetup.EnsureRoot("[DummyPlaces]");
            foreach ((string name, Vector3 at, string classId) in spots)
            {
                GameObject dummy = MenuLoopSetup.EnsureDummy(name, at, catalog, classId);
                dummy.transform.rotation = Quaternion.LookRotation(new Vector3(-at.x, 0f, -1.6f - at.z).normalized, Vector3.up); // she is the middle
                var place = new GameObject("Place_" + name);
                place.transform.SetParent(places.transform, false);
                place.AddComponent<PracticeDummy>().dummy = dummy;
            }
            PropAssets.Crate("Prop_Crate_1", new Vector3(-4.4f, 0f, -1.9f), 25f);
            PropAssets.Crate("Prop_Crate_2", new Vector3(4.6f, 0f, -0.6f), -15f);

            new GameObject("[PracticeBeach]").AddComponent<PracticeBeach>();
            MenuLoopSetup.EnsureGameplaySystems();
            MenuLoopSetup.EnsureRuntimeUi();
            MenuLoopSetup.EnsureShotPoints(new[] { beachCam });

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuild();
            AssetDatabase.SaveAssets();
            Debug.Log($"[PracticeBeachSetup] {ScenePath} built.");
        }

        private static void Plate(Vector3 eye)
        {
            Texture2D picture = Tex("T_beach_plate");
            // The band over the horizon: from the camera's height (the horizon) to a little over the top of the frame (17 degrees at 29 m),
            // 60 m wide, so a 21:9 screen fills too (the picture stretches a little across).
            const float distance = 29f, height = 9.6f, width = 60f;
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Quad); // it faces the camera (the camera looks along +z)
            obj.name = "Plate_SkyCliffStacks";
            Object.DestroyImmediate(obj.GetComponent<Collider>());
            // Shifted left a little, so the three stacks on the right stay in the 16:9 frame with most of the cliff.
            obj.transform.position = new Vector3(eye.x - width * 0.06f, eye.y + height / 2f, eye.z + distance);
            obj.transform.localScale = new Vector3(width, height, 1f);
            string path = $"{ArtFolder}/M_beach_plate.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", picture);
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            Renderer r = obj.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            obj.isStatic = true;
        }

        private static void AddToBuild()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            MenuLoopSetup.EnsureBuildScene(scenes, ScenePath);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static GameObject Plane(string name, Vector3 centre, Vector2 size, Material material, bool collider)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Plane); // 10 m a side
            obj.name = name;
            obj.transform.position = centre;
            obj.transform.localScale = new Vector3(size.x / 10f, 1f, size.y / 10f);
            obj.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return obj;
        }

        private static void Wall(GameObject parent, string name, Vector3 centre, Vector3 size)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent.transform, false);
            obj.transform.position = centre;
            obj.AddComponent<BoxCollider>().size = size;
            obj.isStatic = true;
        }

        private static void Surf(string name, Vector3 centre, float depth, Material material, BeachSurf.Kind kind, float period, float phase, float reach, float alpha, float yaw)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            obj.name = name;
            Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.transform.SetPositionAndRotation(centre, Quaternion.Euler(90f, yaw, 0f)); // flat on the ground, its top to the sky, a little askew
            obj.transform.localScale = new Vector3(70f, depth, 1f);
            Renderer r = obj.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            BeachSurf surf = obj.AddComponent<BeachSurf>();
            surf.kind = kind;
            surf.period = period;
            surf.phase = phase;
            surf.reach = reach;
            surf.alpha = alpha;
        }

        private static Texture2D Tex(string id) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArtFolder}/{id}.png");

        private static Material Lit(string id, Color colour, float smooth, Texture2D texture, Vector2 tiling)
        {
            string path = $"{ArtFolder}/M_beach_{id}.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            m.SetTexture("_BaseMap", texture);
            m.SetTextureScale("_BaseMap", tiling);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Foam()
        {
            string path = $"{ArtFolder}/M_beach_foam.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", Tex("T_beach_foam"));
            m.SetTextureScale("_BaseMap", new Vector2(3f, 1f));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.SetShaderPassEnabled("DepthOnly", false);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
