#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Stills of the level as the game draws it (1080p, SMAA), and the comparison for Bruno's question of round
    /// 399 ("whole level looks very sauceless"): the frame as it is, and with the grade of the remake look (T26, GB_RemakeGrade: bloom,
    /// tone mapping, vignette, grain), which Act1 does not use. Only the lights a camera's rooms have, as RoomTracker does in play.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Sauce.Stills -gbCams Cam_W15_01,Cam_G18_add5 [-gbGrade 1] [-gbRooms G4,H6]
    /// </summary>
    public static class Act1Sauce
    {
        public static void Stills()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string Arg(string n) { int i = System.Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : ""; }
            var names = new HashSet<string>(Arg("-gbCams").Split(',').Where(s => s.Length > 0));
            var roomIds = new HashSet<string>(Arg("-gbRooms").Split(',').Where(s => s.Length > 0));
            bool grade = Arg("-gbGrade") == "1" || Arg("-gbGrade") == "2", strong = Arg("-gbGrade") == "2", game = Arg("-gbGrade") == "game";
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string dir = Path.GetFullPath("runs/stills/sauce");
            Directory.CreateDirectory(dir);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            foreach (GlorifiedBody.Interaction.FireAlarm a in Object.FindObjectsByType<GlorifiedBody.Interaction.FireAlarm>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (a.lamps != null) a.lamps.SetActive(false);
                if (a.flames != null) a.flames.SetActive(false);
            }
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled).ToArray();
            Volume volume = null;
            if (grade)
            {
                volume = new GameObject("[Grade]").AddComponent<Volume>();
                volume.isGlobal = true;
                volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/_Game/Remake/Settings/GB_RemakeGrade.asset");
            }
            VolumeProfile t26 = volume != null ? volume.sharedProfile : null, more = strong ? Strong() : null, top = strong ? OverTheTop() : null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(GlorifiedBody.Story.Act1WalkMode.Ambient);
            RenderSettings.ambientProbe = sh;
            int n = 0;
            foreach (FixedCamera fc in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(c => c.name))
            {
                Room mine = fc.GetComponentInParent<Room>(true);
                if (!names.Contains(fc.name) && (mine == null || !roomIds.Contains(mine.id))) continue;
                var shown = new HashSet<string>(fc.sees ?? new string[0]);
                if (mine != null) shown.Add(mine.id);
                foreach (Light l in lights)
                {
                    Room lr = l.GetComponentInParent<Room>(true);
                    l.enabled = lr == null || shown.Contains(lr.id);
                }
                if (volume != null) volume.enabled = false;
                if (game) { Shot(Path.Combine(dir, fc.name + "_game.png"), fc, true); n++; continue; } // the scene's own grade (round 404)
                Shot(Path.Combine(dir, fc.name + ".png"), fc, false);
                if (volume != null)
                {
                    volume.enabled = true;
                    volume.sharedProfile = t26;
                    Shot(Path.Combine(dir, fc.name + "_grade.png"), fc, true);
                    if (more != null)
                    {
                        volume.sharedProfile = more;
                        Shot(Path.Combine(dir, fc.name + "_strong.png"), fc, true);
                        volume.sharedProfile = top;
                        Shot(Path.Combine(dir, fc.name + "_ott.png"), fc, true);
                    }
                }
                n++;
            }
            Debug.Log($"[Act1Sauce] {n} cameras, stills in {dir}");
        }

        /// <summary>A grade that shows (round 402, a trial for Bruno's eye, not in the game): a low bloom threshold, contrast, colour, a vignette.</summary>
        private static VolumeProfile Strong()
        {
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            Bloom bloom = p.Add<Bloom>(true);
            bloom.threshold.value = 0.75f;
            bloom.intensity.value = 1.4f;
            bloom.scatter.value = 0.72f;
            Tonemapping tone = p.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.ACES;
            ColorAdjustments c = p.Add<ColorAdjustments>(true);
            c.postExposure.value = 0.65f;
            c.contrast.value = 22f;
            c.saturation.value = 14f;
            Vignette v = p.Add<Vignette>(true);
            v.intensity.value = 0.32f;
            v.smoothness.value = 0.45f;
            return p;
        }

        /// <summary>Over the top (CANON, round 403: "i'll want a more over the top grade"; the numbers a trial): a wide bloom, teal shadows and warm highlights, hard contrast, grain, a fringe of colour at the edges.</summary>
        private static VolumeProfile OverTheTop()
        {
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            Bloom bloom = p.Add<Bloom>(true);
            bloom.threshold.value = 0.55f;
            bloom.intensity.value = 2.6f;
            bloom.scatter.value = 0.82f;
            Tonemapping tone = p.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.ACES;
            ColorAdjustments c = p.Add<ColorAdjustments>(true);
            c.postExposure.value = 0.85f;
            c.contrast.value = 34f;
            c.saturation.value = 24f;
            SplitToning split = p.Add<SplitToning>(true);
            split.shadows.value = new Color(0.32f, 0.55f, 0.62f);
            split.highlights.value = new Color(0.74f, 0.58f, 0.42f);
            split.balance.value = -10f;
            Vignette v = p.Add<Vignette>(true);
            v.intensity.value = 0.42f;
            v.smoothness.value = 0.5f;
            ChromaticAberration ca = p.Add<ChromaticAberration>(true);
            ca.intensity.value = 0.3f;
            FilmGrain grain = p.Add<FilmGrain>(true);
            grain.type.value = FilmGrainLookup.Medium3;
            grain.intensity.value = 0.38f;
            return p;
        }

        /// <summary>The cameras with the scene's own grade, in the open scene (the sweep of Act1Grade): only the lights of each camera's rooms.</summary>
        public static void GameStills(string dir, string suffix, string[] cameras)
        {
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(l => l.enabled || l.GetComponentInParent<Room>(true) != null).ToArray();
            RenderSettings.ambientMode = AmbientMode.Flat;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(AmbientOverride ?? GlorifiedBody.Story.Act1WalkMode.Ambient);
            RenderSettings.ambientProbe = sh;
            foreach (FixedCamera fc in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => cameras.Contains(c.name)))
            {
                Room mine = fc.GetComponentInParent<Room>(true);
                var shown = new HashSet<string>(fc.sees ?? new string[0]);
                if (mine != null) shown.Add(mine.id);
                foreach (Light l in lights)
                {
                    Room lr = l.GetComponentInParent<Room>(true);
                    l.enabled = lr == null || shown.Contains(lr.id);
                }
                Shot(Path.Combine(dir, fc.name + suffix + ".png"), fc, true);
            }
        }

        /// <summary>The render scale of the stills (round 411: the softness of the RE milky grade). 1 = 1080p.</summary>
        public static float StillScale = 1f;

        /// <summary>The ambient light of the stills, when a test sets its own (round 449, the light pass: an ambient for each room). Null: the level's.</summary>
        public static Color? AmbientOverride;

        private static void Shot(string file, FixedCamera fc, bool post)
        {
            var go = new GameObject("[Still]");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(fc.transform.position, fc.transform.rotation);
            cam.fieldOfView = fc.fieldOfView;
            cam.nearClipPlane = FixedCamera.NearClip;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.allowHDR = true;
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = post;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            RenderTexture low = StillScale < 0.99f ? new RenderTexture(Mathf.RoundToInt(1920 * StillScale), Mathf.RoundToInt(1080 * StillScale), 24, RenderTextureFormat.ARGB32) : null;
            if (low != null) low.filterMode = FilterMode.Bilinear;
            cam.targetTexture = low != null ? low : rt;
            cam.Render();
            cam.Render(); // the second frame has the probes and the shadow atlas settled
            if (low != null) { cam.targetTexture = null; Graphics.Blit(low, rt); Object.DestroyImmediate(low); } // as the game's render scale: a bilinear upscale
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
        }
    }
}
#endif
