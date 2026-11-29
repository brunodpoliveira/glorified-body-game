using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Characters;
using GlorifiedBody.Rendering;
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

        // The play strip: x -6 to 6, z -3.5 to 4.5. The shore (the wash) at z 5.5. The print ground covers the strip and a margin.
        private const float PrintsW = 14f, PrintsD = 9.5f, PrintsZ = 0.5f, UvMetres = 4f;
        private const float HalfWidth = 6f, NearZ = -3.5f, FarZ = 4.5f, ShoreZ = 5.6f;
        private static readonly Color Fog = new Color(0.652f, 0.691f, 0.727f); // the haze over the horizon of the painted plate

        [MenuItem("Glorified/Build Practice Beach")]
        public static void Build()
        {
            Scene scene = MenuLoopSetup.OpenOrCreate(ScenePath);
            foreach (GameObject root in scene.GetRootGameObjects().ToList()) Object.DestroyImmediate(root); // built whole each time

            // Light and air: low grey cloud, soft light, fog that eats the far cliff.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.37f); // less flat light, so the relief of the sand shows
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Fog;
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 170f;
            var sun = new GameObject("Directional Light");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.86f, 0.89f, 0.93f);
            light.intensity = 1.3f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.7f;
            sun.transform.rotation = Quaternion.Euler(30f, -25f, 0f); // a low sun through the cloud: the prints and the lumps cast shade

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

            // The ground (round 541). The play strip is a DeformableGround: feet, bodies and crates press it (round 541, Bruno: "deformation
            // of mesh on the sand"). Plain sand frames it out to the dunes, the wet shore slopes from it under the sea, so the waterline wanders.
            // All three share world-space UVs (4 m a repeat), so the sand runs on with no seam.
            // The sand takes the prints' shade from the vertex colour (DeformableGround), so it uses the particles' lit shader (it multiplies
            // the vertex colour and takes the normal map); the frame's quads carry white.
            Material sandMat = Lit("sand", new Color(0.62f, 0.62f, 0.64f), 0.28f, Tex("T_beach_sand"), Vector2.one, Tex("T_beach_sand_n"), 1.1f, "Universal Render Pipeline/Particles/Lit");
            Material wetMat = Lit("wet_sand", new Color(0.36f, 0.38f, 0.42f), 0.8f, Tex("T_beach_sand"), Vector2.one, Tex("T_beach_sand_n"), 0.7f);
            GameObject prints = new GameObject("Sand_Prints");
            prints.transform.position = new Vector3(0f, 0f, PrintsZ);
            DeformableGround ground = prints.AddComponent<DeformableGround>();
            ground.size = new Vector2(PrintsW, PrintsD);
            ground.cell = 0.05f;
            ground.uvMetres = UvMetres;
            // Bruno: "exxagerate the deformation ... don't be shy abt it" (Beach Spikers, the sand of Virtua Fighter 4): lumpy sand
            // everywhere, feet that sink deep, piles round each print.
            ground.lumps = 0.09f;
            ground.lumpSize = 0.9f;
            ground.edgeFade = 1.2f;
            // Round 542 (Bruno: "push them more"): prints that read from the beach camera.
            ground.printDepth = 0.16f;
            ground.rim = 1.2f;
            ground.rimReach = 1.0f;
            ground.printShade = new Color(0.3f, 0.3f, 0.33f); // the dark, packed sand in the pit
            ground.rimShade = new Color(2.0f, 2.0f, 2.02f);   // the light, dry sand on the pile: on black sand the pile is what reads
            prints.GetComponent<MeshRenderer>().sharedMaterial = sandMat;
            prints.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; // a pile shades its pit
            Mesh flat = ground.Build();
            flat.name = "Sand_Prints";
            SaveMesh(flat); // the flat grid in the scene; play makes its own copy to press
            var groundBox = prints.AddComponent<BoxCollider>(); // flat: a print is a few centimetres
            groundBox.center = new Vector3(0f, -0.05f, 0f);
            groundBox.size = new Vector3(PrintsW, 0.1f, PrintsD);
            prints.isStatic = false;
            float px0 = -PrintsW / 2f, px1 = PrintsW / 2f, pz0 = PrintsZ - PrintsD / 2f, pz1 = PrintsZ + PrintsD / 2f;
            var frame = new GameObject("Sand_Frame");
            frame.isStatic = true;
            WorldQuad(frame, "West", -80f, px0, -40f, pz1, sandMat);
            WorldQuad(frame, "East", px1, 80f, -40f, pz1, sandMat);
            WorldQuad(frame, "South", px0, px1, -40f, pz0, sandMat);
            var floor = frame.AddComponent<BoxCollider>(); // a body thrown past the strip lands on sand too (just under the strip's collider)
            floor.center = new Vector3(0f, -0.052f, 0f);
            floor.size = new Vector3(200f, 0.1f, 120f);
            Shore(pz1, wetMat);
            GameObject sea = Plane("Sea", new Vector3(0f, -0.06f, ShoreZ - 1f + 150f), new Vector2(420f, 300f),
                Lit("sea", new Color(0.70f, 0.76f, 0.80f), 0.6f, Tex("T_beach_sea"), new Vector2(24f, 16f), Tex("T_beach_sea_n"), 0.3f), collider: false);
            sea.AddComponent<UvScroll>(); // the swell drifts in

            // The surf: three wash strips at the shore, two wave lines that roll in from the sea.
            Material foam = Foam();
            Surf("Wash_A", new Vector3(0f, 0.02f, ShoreZ + 0.9f), 2.4f, foam, BeachSurf.Kind.Wash, 7f, 0f, 1.3f, 0.8f, 2.5f);
            Surf("Wash_B", new Vector3(-30f, 0.021f, ShoreZ + 1.3f), 2.0f, foam, BeachSurf.Kind.Wash, 8.5f, 0.4f, 1.0f, 0.65f, -3.5f);
            Surf("Wash_C", new Vector3(30f, 0.022f, ShoreZ + 0.8f), 2.2f, foam, BeachSurf.Kind.Wash, 6.2f, 0.7f, 1.1f, 0.7f, 4f);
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
            GameObject lucy = MenuLoopSetup.EnsureLucy(catalog, new Vector3(0f, 0f, -1.6f), 0f);
            GroundPrints herPrints = MenuLoopSetup.EnsureComponent<GroundPrints>(lucy);
            herPrints.print = new Vector2(0.45f, 0.22f); // her feet print the sand, big
            herPrints.dragStep = 0.15f;
            herPrints.sink = 0.17f; // round 544 (Bruno: "sink her deeper"): her soles at the bottom of her prints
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
                GroundPrints itsPrints = MenuLoopSetup.EnsureComponent<GroundPrints>(dummy); // its feet, and its body when it falls (its contacts)
                itsPrints.print = new Vector2(0.47f, 0.23f);
                itsPrints.dragStep = 0.15f;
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
            // Round 544 (Bruno: the far cliff and stacks were "very clearly pixelated"): a 2K plate (3168 by 520), kept whole. No resize to a
            // power of two, no block compression, no mipmaps (it faces a fixed camera at one distance).
            string platePath = $"{ArtFolder}/T_beach_plate.png";
            if (AssetImporter.GetAtPath(platePath) is TextureImporter pi)
            {
                pi.textureType = TextureImporterType.Default;
                pi.npotScale = TextureImporterNPOTScale.None;
                pi.textureCompression = TextureImporterCompression.Uncompressed;
                pi.mipmapEnabled = false;
                pi.maxTextureSize = 4096;
                pi.wrapMode = TextureWrapMode.Clamp;
                pi.filterMode = FilterMode.Bilinear;
                pi.SaveAndReimport();
            }
            Texture2D picture = AssetDatabase.LoadAssetAtPath<Texture2D>(platePath);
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
            // Round 541 (Bruno: "remove wall debris and blood splatter; whatever affects walls, since it looks weird"): the marks of a
            // wall (WallDamage, the blood of SpectacleFx, the gore's stains) find their wall with a ray on the Default layer. On this layer
            // no ray finds the unseen walls, so no mark hangs in the air. Her body and the bodies still collide with them.
            obj.layer = LayerMask.NameToLayer("Ignore Raycast");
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

        private static Texture2D Tex(string id)
        {
            string path = $"{ArtFolder}/{id}.png";
            // A normal map (its name ends in _n) imports as one; the others repeat, at up to 1024.
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool normal = id.EndsWith("_n");
                TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (ti.textureType != type || ti.wrapMode != TextureWrapMode.Repeat || ti.anisoLevel < 4)
                {
                    ti.textureType = type;
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.anisoLevel = 4;
                    ti.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material Lit(string id, Color colour, float smooth, Texture2D texture, Vector2 tiling, Texture2D normal = null, float bump = 1f,
            string shaderName = "Universal Render Pipeline/Lit")
        {
            string path = $"{ArtFolder}/M_beach_{id}.mat";
            Shader shader = Shader.Find(shaderName);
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
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", bump);
            if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A flat rectangle of floor with world-space UVs (UvMetres a repeat) and tangents for the normal map.</summary>
        private static void WorldQuad(GameObject parent, string name, float x0, float x1, float z0, float z1, Material material)
        {
            var obj = new GameObject("Sand_" + name);
            obj.transform.SetParent(parent.transform, false);
            obj.isStatic = true;
            var mesh = new Mesh { name = "Sand_" + name };
            var v = new[] { new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0) };
            mesh.vertices = v;
            mesh.uv = v.Select(p => new Vector2(p.x / UvMetres, p.z / UvMetres)).ToArray();
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
            mesh.tangents = Enumerable.Repeat(new Vector4(1f, 0f, 0f, -1f), 4).ToArray();
            mesh.colors = Enumerable.Repeat(Color.white, 4).ToArray(); // the particles' shader multiplies it
            mesh.RecalculateBounds();
            SaveMesh(mesh);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = obj.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>
        /// The wet shore: from the print strip's edge it slopes under the sea (the sea at y -0.06), with a slow wave along x, so the
        /// waterline wanders as on the reference.
        /// </summary>
        private static void Shore(float z0, Material material)
        {
            const float x0 = -80f, x1 = 80f, dx = 0.5f, depth = 3.2f, dz = 0.2f;
            int nx = Mathf.RoundToInt((x1 - x0) / dx) + 1, nz = Mathf.RoundToInt(depth / dz) + 1;
            var v = new Vector3[nx * nz];
            var uv = new Vector2[nx * nz];
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    float wx = x0 + x * dx, wz = z0 + z * dz, k = z * dz;
                    float wander = 0.045f * Mathf.Sin(wx * 0.19f) + 0.025f * Mathf.Sin(wx * 0.53f + 1.3f) + 0.012f * Mathf.Sin(wx * 1.7f + 0.4f);
                    float y = -0.002f - k * 0.03f + wander * Mathf.Clamp01(k / 0.6f); // flat where it meets the strip, then gently down
                    v[z * nx + x] = new Vector3(wx, y, wz);
                    uv[z * nx + x] = new Vector2(wx / UvMetres, wz / UvMetres);
                }
            var tris = new List<int>();
            for (int z = 0; z < nz - 1; z++)
                for (int x = 0; x < nx - 1; x++)
                {
                    int a = z * nx + x, b = a + 1, c = a + nx, d = c + 1;
                    tris.AddRange(new[] { a, c, b, b, c, d });
                }
            var mesh = new Mesh { name = "Sand_Shore", vertices = v, uv = uv, triangles = tris.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            SaveMesh(mesh);
            var obj = new GameObject("Sand_Shore");
            obj.isStatic = true;
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = obj.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A built mesh goes into the scene's mesh asset, so the saved scene keeps it.</summary>
        private static void SaveMesh(Mesh mesh)
        {
            string path = $"{ArtFolder}/Mesh_{mesh.name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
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
