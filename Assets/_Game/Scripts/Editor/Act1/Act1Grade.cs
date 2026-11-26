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
    /// The grade of the game (CANON, round 411: "RE milky", mock A; the fallback is mock B). It replaces the strong grade of round 404,
    /// whose ACES curve hid the floors. One global volume; a local volume can still lift a room (LiftRooms, empty now). The numbers are PROPOSED. Act1World.Build calls Add; on saved scenes: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Grade.Apply
    /// </summary>
    public static class Act1Grade
    {
        public const string Folder = "Assets/_Game/Rendering/Grade";
        public static readonly string[] LiftRooms = { }; // round 411: the milky grade keeps every floor, no room needs its own lift

        public static void Apply()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Add(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        public static void Add(Scene scene)
        {
            VolumeProfile game = Profile("GB_Act1Grade", Game), lift = Profile("GB_Act1Grade_Lift", Lift);
            GameObject world = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "[World]");
            if (world == null) return;
            GameObject root = MenuLoopSetup.EnsureChild(world, "[Grade]");
            foreach (Transform old in root.transform.Cast<Transform>().ToList()) Object.DestroyImmediate(old.gameObject);
            Volume global = MenuLoopSetup.EnsureComponent<Volume>(root);
            global.isGlobal = true;
            global.priority = 0f;
            global.sharedProfile = game;
            int n = 0;
            foreach (Room room in world.GetComponentsInChildren<Room>(true).Where(r => LiftRooms.Contains(r.id)))
            {
                var go = new GameObject("Lift_" + room.id);
                go.transform.SetParent(root.transform, false);
                go.transform.position = room.transform.position + new Vector3((room.rect.x + room.rect.z) * 0.5f, room.height * 0.5f, (room.rect.y + room.rect.w) * 0.5f);
                BoxCollider box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(room.rect.z - room.rect.x + 0.6f, room.height + 1f, room.rect.w - room.rect.y + 0.6f);
                go.layer = LayerMask.NameToLayer("Ignore Raycast");
                Volume v = go.AddComponent<Volume>();
                v.isGlobal = false;
                v.priority = 1f;
                v.blendDistance = 0.5f;
                v.sharedProfile = lift;
                n++;
            }
            Debug.Log($"[Act1Grade] the grade in {scene.name}: global {game.name}, {n} rooms lifted ({string.Join(", ", LiftRooms)})");
        }

        /// <summary>
        /// A sweep of the RE milky grade (round 411): the sets on the same cameras, the stills at the full 1080p (round 412: no render scale, the picture stays crisp).
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Grade.Sweep (runs/stills/sweep3/&lt;camera&gt;_&lt;set&gt;.png, not saved in the scene).
        /// </summary>
        public static void Sweep()
        {
            // name, exposure, contrast, saturation, black floor (lift), gamma, warm (split toning balance), haze (bloom), grain, still scale
            // Round 423: no grain, a more subtle tone (tint: 1 = the split toning of a3, 0 = none).
            var sets = new (string name, float exp, float con, float sat, float floor, float gamma, float warm, float tint, float haze, float grain, float scale)[]
            {
                ("a4", 0.0f, -8f, -60f, 0.008f, -0.03f, 40f, 0.45f, 0.9f, 0f, 1f),
                ("a5", 0.0f, -8f, -45f, 0.008f, -0.03f, 30f, 0.4f, 0.9f, 0f, 1f),
            };
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string dir = System.IO.Path.GetFullPath("runs/stills/sweep4");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var t in sets)
            {
                Exposure = t.exp; Contrast = t.con; Saturation = t.sat; Floor = t.floor; Gamma = t.gamma; Warm = t.warm; Tint = t.tint; Haze = t.haze; Grain = t.grain;
                Add(scene);
                Act1Sauce.StillScale = t.scale;
                Act1Sauce.GameStills(dir, "_" + t.name, new[] { "Cam_G18_nave", "Cam_G18_bar", "Cam_W9_lamp", "Cam_G13b_lockdown", "Cam_G4_nave", "Cam_W15_01", "Cam_H9_03", "Cam_G5_car" });
            }
            Act1Sauce.StillScale = 1f;
            Debug.Log("[Act1Grade] the sweep: " + sets.Length + " sets in " + dir);
        }

        private static VolumeProfile Profile(string name, System.Action<VolumeProfile> fill)
        {
            System.IO.Directory.CreateDirectory(Folder);
            string path = $"{Folder}/{name}.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            foreach (VolumeComponent c in p.components.ToList()) { p.Remove(c.GetType()); Object.DestroyImmediate(c, true); }
            fill(p);
            foreach (VolumeComponent c in p.components) if (!AssetDatabase.IsSubAsset(c)) AssetDatabase.AddObjectToAsset(c, p);
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            return p;
        }

        /// <summary>
        /// The RE milky grade (CANON, round 411; the numbers PROPOSED): the neutral curve, no pure black, less colour, one warm tint in the
        /// light, haze (a wide, soft bloom). No grain, and a subtle tone (round 423). No softness: the picture stays crisp at its full render scale (Bruno, round 412).
        /// The fallback (round 411) is mock B: the milder numbers of the set "b1" of Sweep.
        /// </summary>
        public static float Exposure = 0f, Contrast = -8f, Saturation = -45f, Floor = 0.008f, Gamma = -0.03f, Warm = 30f, Tint = 0.4f, Haze = 0.9f, Grain = 0f; // the set "a5" (round 423: no grain, a more subtle tone)
        public static float LiftExposure = 0.3f, LiftLift = 0f, LiftGamma = 0.02f;

        private static void Game(VolumeProfile p)
        {
            Bloom bloom = p.Add<Bloom>(true);
            bloom.threshold.value = 0.55f;
            bloom.intensity.value = Haze;
            bloom.scatter.value = 0.85f;
            bloom.tint.value = new Color(1f, 0.93f, 0.82f);
            Tonemapping tone = p.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.Neutral;
            ColorAdjustments c = p.Add<ColorAdjustments>(true);
            c.postExposure.value = Exposure;
            c.contrast.value = Contrast;
            c.saturation.value = Saturation;
            LiftGammaGain lgg = p.Add<LiftGammaGain>(true);
            lgg.lift.value = new Vector4(1f, 1f, 1f, Floor);
            lgg.gamma.value = new Vector4(1f, 1f, 1f, Gamma);
            SplitToning split = p.Add<SplitToning>(true);
            Color grey = new Color(0.5f, 0.5f, 0.5f);
            split.highlights.value = Color.Lerp(grey, new Color(0.62f, 0.5f, 0.36f), Tint);
            split.shadows.value = Color.Lerp(grey, new Color(0.47f, 0.5f, 0.47f), Tint);
            split.balance.value = Warm;
            if (Grain > 0f) // Bruno, round 423: no grain
            {
                FilmGrain grain = p.Add<FilmGrain>(true);
                grain.type.value = FilmGrainLookup.Medium3;
                grain.intensity.value = Grain;
                grain.response.value = 0.75f;
            }
            Vignette v = p.Add<Vignette>(true);
            v.intensity.value = 0.18f;
            v.smoothness.value = 0.5f;
        }

        /// <summary>The dark rooms: more light, flatter, almost no vignette (navigation first).</summary>
        private static void Lift(VolumeProfile p)
        {
            ColorAdjustments c = p.Add<ColorAdjustments>(true);
            c.postExposure.value = LiftExposure;
            c.contrast.value = 2f;
            c.saturation.value = 12f;
            LiftGammaGain lgg = p.Add<LiftGammaGain>(true);
            lgg.lift.value = new Vector4(1f, 1f, 1f, LiftLift);
            lgg.gamma.value = new Vector4(1f, 1f, 1f, LiftGamma);
            Vignette v = p.Add<Vignette>(true);
            v.intensity.value = 0.14f;
            v.smoothness.value = 0.5f;
        }
    }
}
#endif
