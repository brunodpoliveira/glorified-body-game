using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using GlorifiedBody.Cameras;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Rendering
{
    /// <summary>
    /// The photo mode for the store screenshots (RULINGS round 578, Bruno: "the screenshots will use the best graphics possible, and some
    /// will be straight up gameplay photos, others will be more elaborate in-game posed pictures"). A dev tool: the editor, a dev build or
    /// -gbDev. P in play starts it and stops it.
    ///
    /// While it is on:
    /// 1. Time stops (Time.timeScale 0): the bodies, the bullets, the debris, the fire and the poses hold where they are. No game key
    ///    passes (GameManager.AllowsAction).
    /// 2. The main camera leaves the fixed cameras (FixedCameraDirector off) and flies free: WASD, Q and E down and up, the right mouse
    ///    button or the arrow keys turn it, Z and C roll it, X levels it, the wheel or [ and ] change the lens, Shift is fast, Ctrl is slow,
    ///    Backspace takes it back to the game camera.
    /// 3. The frame takes the highest settings that fit the 2 GB card: render scale 1, the 4096 sun map and the 4096 spot atlas, ambient occlusion, full textures,
    ///    16x filtering, the near LODs, SMAA High. The baked sight of the fixed cameras (CameraSight) is off, so no lamp, shadow or prop
    ///    of the drawn rooms goes away for a free angle. The screen canvases (the HUD) hide, so the screen shows the photo.
    /// 4. Return saves the frame: 3840 x 2160 with SMAA High (a 4K frame is 2 x 2 samples for a 1080p store page), to
    ///    ~/MEGA/glorified/renders/game/store_shots/, with one line in shots.log (the room, the camera pose and lens, her place).
    /// Everything goes back at the stop, at a scene change and at the end of play: the URP asset is a file in the editor.
    /// The bots stage posed frames with Enter, SetCamera, Capture and Exit (StoreShotsPlaythrough).
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public sealed class PhotoMode : MonoBehaviour
    {
        public const KeyCode ToggleKey = KeyCode.P;
        public const KeyCode ShotKey = KeyCode.Return;
        public const int ShotWidth = 3840, ShotHeight = 2160, ShotSupersample = 1;
        /// <summary>
        /// The most pixels one render may have: 3840 x 2160. The GTX 1050 of this PC has 2 GB of video memory. A 7680 x 4320 render (4K with
        /// 2 x 2 samples) with the 8192 atlas spilled into the system memory: one bot run swapped 1.3 GB, the next was killed for memory,
        /// and the third froze the PC (2026-12-06). A larger supersample asks for a smaller frame.
        /// </summary>
        public const int MaxRenderPixels = 3840 * 2160;
        public const float MoveSpeed = 1.5f, TurnSpeed = 0.15f, KeyTurnSpeed = 60f, RollSpeed = 30f;
        public const float MinFov = 15f, MaxFov = 90f;

        /// <summary>The ambient occlusion of the stock renderer in a photo (the Ultra preset's; a still has no frame budget).</summary>
        public static bool AmbientOcclusion = true;

        public static PhotoMode Instance { get; private set; }
        public static bool Active { get; private set; }
        /// <summary>The last file Capture wrote (the tests, the bots).</summary>
        public static string LastShot { get; private set; } = "";
        public static int Shots { get; private set; }

        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MEGA", "glorified", "renders", "game", "store_shots");

        // ── What Enter changed, for Exit ──────────────────────────────

        private struct Saved
        {
            public float timeScale;
            public bool director;
            public Camera cam;
            public Vector3 pos;
            public Quaternion rot;
            public float fov, near;
            public bool sight;
            public bool hasAsset;
            public float renderScale;
            public int mainMap, atlas;
            public bool ao;
            public int mip;
            public AnisotropicFiltering aniso;
            public float lodBias;
            public int maxLod;
            public AntialiasingMode aa;
            public AntialiasingQuality aaQuality;
            public bool hasCameraData;
            public LockOnController lockOn;
            public bool marker;
        }

        private static Saved saved;
        private static readonly List<Canvas> hiddenCanvases = new List<Canvas>();
        private static bool stopNeedsRestore;

        private bool help = true;
        private bool grid;
        private Vector3 lastMouse;
        private string lastSavedLabel = "";
        private float savedAt = -10f;
        private GUIStyle style, shadowStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = false;
            Instance = null;
            hiddenCanvases.Clear();
            stopNeedsRestore = false;
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= OnSceneUnloaded;
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += OnSceneUnloaded;
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!GameBuild.Dev || Instance != null) return;
            var go = new GameObject("[PhotoMode]");
            DontDestroyOnLoad(go);
            go.AddComponent<PhotoMode>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Active) Exit();
        }

        private static void OnSceneUnloaded(UnityEngine.SceneManagement.Scene scene)
        {
            if (Active) Exit();
        }

        private static void OnQuitting()
        {
            if (!Active) return;
            Exit();
            // GraphicsOptions and ShadowDistance put the asset's own values back at the end of play; run them again after this restore,
            // whatever the order of the quitting handlers.
            GraphicsOptions.RestoreAsset();
            ShadowDistance.Restore();
        }

        // ── Start and stop ────────────────────────────────────────────

        /// <summary>Starts the photo mode: the time stops, the camera is free, the highest settings. False when the game is not in play.</summary>
        public static bool Enter()
        {
            if (Active) return true;
            GameManager gm = GameManager.Instance;
            if (gm != null && !gm.IsPlaying) return false;
            Camera cam = Camera.main;
            if (cam == null) return false;

            saved = new Saved { timeScale = Time.timeScale, cam = cam, pos = cam.transform.position, rot = cam.transform.rotation, fov = cam.fieldOfView, near = cam.nearClipPlane, sight = CameraSight.Enabled };
            Time.timeScale = 0f;
            Active = true;

            FixedCameraDirector director = FixedCameraDirector.Instance;
            saved.director = director != null && director.enabled;
            if (director != null) director.enabled = false;

            CameraSight.Enabled = false;
            RoomTracker.Instance?.Recull();

            UniversalRenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset != null)
            {
                ScreenSpaceAmbientOcclusion occlusion = Occlusion(asset);
                saved.hasAsset = true;
                saved.renderScale = asset.renderScale;
                saved.mainMap = asset.mainLightShadowmapResolution;
                saved.atlas = asset.additionalLightsShadowmapResolution;
                saved.ao = occlusion != null && occlusion.isActive;
                asset.renderScale = 1f;
                asset.mainLightShadowmapResolution = 4096;
                asset.additionalLightsShadowmapResolution = 4096; // the High atlas: 8192 is 256 MB of the 2 GB card
                if (occlusion != null) occlusion.SetActive(AmbientOcclusion);
                stopNeedsRestore = true;
            }
            saved.mip = QualitySettings.globalTextureMipmapLimit;
            saved.aniso = QualitySettings.anisotropicFiltering;
            saved.lodBias = QualitySettings.lodBias;
            saved.maxLod = QualitySettings.maximumLODLevel;
            QualitySettings.globalTextureMipmapLimit = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            Texture.SetGlobalAnisotropicFilteringLimits(16, 16);
            QualitySettings.lodBias = Mathf.Max(saved.lodBias, 4f);
            QualitySettings.maximumLODLevel = 0;

            if (cam.TryGetComponent(out UniversalAdditionalCameraData data))
            {
                saved.hasCameraData = true;
                saved.aa = data.antialiasing;
                saved.aaQuality = data.antialiasingQuality;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
            }
            cam.nearClipPlane = 0.05f;

            GameObject her = GameObject.FindWithTag("Player");
            saved.lockOn = her != null ? her.GetComponentInChildren<LockOnController>() : null;
            if (saved.lockOn != null) { saved.marker = saved.lockOn.ShowMarker; saved.lockOn.ShowMarker = false; }

            hiddenCanvases.Clear();
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c != null && c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace) { c.enabled = false; hiddenCanvases.Add(c); }

            Debug.Log($"[PhotoMode] on: time stopped, the free camera at {cam.transform.position.ToString("F2")}, the highest settings, {hiddenCanvases.Count} screen canvases hidden.");
            return true;
        }

        /// <summary>Stops the photo mode: the time, the game camera, the settings, the HUD and the sight come back as they were.</summary>
        public static void Exit()
        {
            if (!Active) return;
            Active = false;

            foreach (Canvas c in hiddenCanvases) if (c != null) c.enabled = true;
            hiddenCanvases.Clear();
            if (saved.lockOn != null) saved.lockOn.ShowMarker = saved.marker;

            UniversalRenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset != null && saved.hasAsset && stopNeedsRestore)
            {
                asset.renderScale = saved.renderScale;
                asset.mainLightShadowmapResolution = saved.mainMap;
                asset.additionalLightsShadowmapResolution = saved.atlas;
                ScreenSpaceAmbientOcclusion occlusion = Occlusion(asset);
                if (occlusion != null) occlusion.SetActive(saved.ao);
            }
            stopNeedsRestore = false;
            QualitySettings.globalTextureMipmapLimit = saved.mip;
            QualitySettings.anisotropicFiltering = saved.aniso;
            QualitySettings.lodBias = saved.lodBias;
            QualitySettings.maximumLODLevel = saved.maxLod;
            int anisotropy = GraphicsOptions.Anisotropy;
            Texture.SetGlobalAnisotropicFilteringLimits(anisotropy, anisotropy);

            Camera cam = saved.cam;
            if (cam != null)
            {
                if (saved.hasCameraData && cam.TryGetComponent(out UniversalAdditionalCameraData data))
                {
                    data.antialiasing = saved.aa;
                    data.antialiasingQuality = saved.aaQuality;
                }
                cam.transform.SetPositionAndRotation(saved.pos, saved.rot);
                cam.fieldOfView = saved.fov;
                cam.nearClipPlane = saved.near;
            }

            CameraSight.Enabled = saved.sight;
            FixedCameraDirector director = FixedCameraDirector.Instance;
            if (director != null && saved.director)
            {
                director.enabled = true;
                director.ForceResolve();
            }
            RoomTracker.Instance?.Recull();
            // The time comes back only in play: in another state (a game over in the frozen frame) the GameManager owns it.
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.IsPlaying) Time.timeScale = saved.timeScale;
            Debug.Log("[PhotoMode] off: the time, the game camera and the settings are back.");
        }

        /// <summary>The HUD and the lock marker show again while the photo mode holds the time (an in-game frame with the HUD), or
        /// hide again. The stop shows them in any case.</summary>
        public static void ShowHud(bool show)
        {
            if (!Active) return;
            foreach (Canvas c in hiddenCanvases) if (c != null) c.enabled = show;
            if (saved.lockOn != null) saved.lockOn.ShowMarker = show && saved.marker;
            Canvas.ForceUpdateCanvases();
        }

        private static ScreenSpaceAmbientOcclusion Occlusion(UniversalRenderPipelineAsset asset)
        {
            if (asset == null || asset.rendererDataList.Length == 0 || asset.rendererDataList[0] == null) return null;
            foreach (ScriptableRendererFeature f in asset.rendererDataList[0].rendererFeatures)
                if (f is ScreenSpaceAmbientOcclusion ao) return ao;
            return null;
        }

        // ── The camera ────────────────────────────────────────────────

        /// <summary>Puts the free camera at a point, looking at a target, with a vertical lens in degrees and a roll.</summary>
        public static void SetCamera(Vector3 at, Vector3 lookAt, float fov, float roll = 0f)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 forward = lookAt - at;
            if (forward.sqrMagnitude < 1e-6f) forward = cam.transform.forward;
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, roll));
            cam.fieldOfView = Mathf.Clamp(fov, MinFov, MaxFov);
        }

        /// <summary>The camera back to the pose of the game camera at the start.</summary>
        public static void ResetCamera()
        {
            Camera cam = Camera.main;
            if (!Active || cam == null) return;
            cam.transform.SetPositionAndRotation(saved.pos, saved.rot);
            cam.fieldOfView = saved.fov;
        }

        private void Update()
        {
            if (Input.GetKeyDown(ToggleKey) && GameBuild.Dev)
            {
                if (Active) Exit();
                else Enter();
                lastMouse = Input.mousePosition;
                return;
            }
            if (!Active) return;
            if (Time.timeScale != 0f) Time.timeScale = 0f; // an impact frame that ends now must not start the time again
            if (Input.GetKeyDown(ShotKey) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                string file = Capture();
                lastSavedLabel = file != null ? Path.GetFileName(file) : "the save failed (see the console)";
                savedAt = Time.unscaledTime;
            }
            if (Input.GetKeyDown(KeyCode.H)) help = !help;
            if (Input.GetKeyDown(KeyCode.G)) grid = !grid;
            if (Input.GetKeyDown(KeyCode.Backspace)) ResetCamera();
            Fly(Time.unscaledDeltaTime);
        }

        private void Fly(float dt)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Transform t = cam.transform;
            float speed = MoveSpeed * (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 4f : 1f)
                * (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ? 0.25f : 1f);
            Vector3 move = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) move += t.forward;
            if (Input.GetKey(KeyCode.S)) move -= t.forward;
            if (Input.GetKey(KeyCode.D)) move += t.right;
            if (Input.GetKey(KeyCode.A)) move -= t.right;
            if (Input.GetKey(KeyCode.E)) move += Vector3.up;
            if (Input.GetKey(KeyCode.Q)) move -= Vector3.up;
            t.position += move * (speed * dt);

            Vector3 mouse = Input.mousePosition;
            Vector3 delta = mouse - lastMouse;
            lastMouse = mouse;
            float yaw = 0f, pitch = 0f, roll = 0f;
            if (Input.GetMouseButton(1)) { yaw += delta.x * TurnSpeed; pitch -= delta.y * TurnSpeed; }
            if (Input.GetKey(KeyCode.LeftArrow)) yaw -= KeyTurnSpeed * dt;
            if (Input.GetKey(KeyCode.RightArrow)) yaw += KeyTurnSpeed * dt;
            if (Input.GetKey(KeyCode.UpArrow)) pitch -= KeyTurnSpeed * dt;
            if (Input.GetKey(KeyCode.DownArrow)) pitch += KeyTurnSpeed * dt;
            if (Input.GetKey(KeyCode.Z)) roll += RollSpeed * dt;
            if (Input.GetKey(KeyCode.C)) roll -= RollSpeed * dt;
            if (yaw != 0f || pitch != 0f || roll != 0f)
            {
                Vector3 e = t.eulerAngles;
                float p = Mathf.DeltaAngle(0f, e.x) + pitch;
                t.rotation = Quaternion.Euler(Mathf.Clamp(p, -89f, 89f), e.y + yaw, e.z + roll);
            }
            if (Input.GetKeyDown(KeyCode.X)) { Vector3 e = t.eulerAngles; t.rotation = Quaternion.Euler(e.x, e.y, 0f); }

            float zoom = -Input.mouseScrollDelta.y * 2f;
            if (Input.GetKey(KeyCode.LeftBracket)) zoom -= 20f * dt;
            if (Input.GetKey(KeyCode.RightBracket)) zoom += 20f * dt;
            if (zoom != 0f) cam.fieldOfView = Mathf.Clamp(cam.fieldOfView + zoom, MinFov, MaxFov);
        }

        // ── The save ──────────────────────────────────────────────────

        /// <summary>Saves the frame of the main camera to the store shots folder with a time stamp. Returns the file, or null.</summary>
        public static string Capture()
        {
            string room = RoomTracker.CurrentId;
            string name = (string.IsNullOrEmpty(room) ? "shot" : room) + "_" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".png";
            return Capture(Path.Combine(Folder, name)) ? Path.Combine(Folder, name) : null;
        }

        /// <summary>
        /// Saves the frame of the main camera: rendered at width and height times supersample (1, 2 or 4), then halved to the size, so
        /// each pixel is the mean of supersample x supersample samples. The screen canvases are not in it (a Screen Space Overlay canvas
        /// draws on the screen only, and a Screen Space Camera canvas hides). Works outside the photo mode too (the game camera's frame).
        /// </summary>
        public static bool Capture(string path, int width = ShotWidth, int height = ShotHeight, int supersample = ShotSupersample)
        {
            Camera cam = Camera.main;
            if (cam == null || string.IsNullOrEmpty(path)) return false;
            supersample = supersample >= 4 ? 4 : supersample >= 2 ? 2 : 1;
            while (supersample > 1 && (long)width * height * supersample * supersample > MaxRenderPixels) supersample /= 2;
            var cameraCanvases = new List<Canvas>();
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c != null && c.enabled && c.renderMode == RenderMode.ScreenSpaceCamera) { c.enabled = false; cameraCanvases.Add(c); }
            UniversalRenderPipelineAsset urp = UniversalRenderPipeline.asset;
            int samples = cam.allowMSAA && urp != null ? Mathf.Max(1, urp.msaaSampleCount) : 1;
            RenderTexture big = RenderTexture.GetTemporary(width * supersample, height * supersample, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, samples);
            big.filterMode = FilterMode.Bilinear;
            var halves = new List<RenderTexture>();
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                cam.targetTexture = big;
                cam.Render();
                cam.targetTexture = prevTarget;
                // Each halving with the bilinear filter samples the corner of four texels: their mean, a box filter.
                RenderTexture src = big;
                for (int w = width * supersample / 2, h = height * supersample / 2; w >= width; w /= 2, h /= 2)
                {
                    RenderTexture half = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                    half.filterMode = FilterMode.Bilinear;
                    Graphics.Blit(src, half);
                    halves.Add(half);
                    src = half;
                }
                RenderTexture.active = src;
                tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PhotoMode] the save failed: " + ex.Message);
                return false;
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(big);
                foreach (RenderTexture h in halves) RenderTexture.ReleaseTemporary(h);
                if (tex != null) Destroy(tex);
                foreach (Canvas c in cameraCanvases) if (c != null) c.enabled = true;
            }
            LastShot = path;
            Shots++;
            Log(path, cam);
            Debug.Log($"[PhotoMode] saved {path} ({width} x {height}, {supersample}x{supersample} samples)");
            return true;
        }

        /// <summary>One line in shots.log beside the file: the room, the camera pose and lens, her place, so a frame can be made again.</summary>
        private static void Log(string path, Camera cam)
        {
            try
            {
                GameObject her = GameObject.FindWithTag("Player");
                Vector3 p = cam.transform.position, e = cam.transform.eulerAngles, h = her != null ? her.transform.position : Vector3.zero;
                string line = string.Format(CultureInfo.InvariantCulture,
                    "{0:yyyy-MM-dd HH:mm:ss}\t{1}\troom {2}\tcamera {3:0.00} {4:0.00} {5:0.00}\tangles {6:0.0} {7:0.0} {8:0.0}\tfov {9:0.0}\tphoto {10}\ther {11:0.00} {12:0.00} {13:0.00}\n",
                    DateTime.Now, Path.GetFileName(path), RoomTracker.CurrentId, p.x, p.y, p.z, e.x, e.y, e.z, cam.fieldOfView, Active ? "on" : "off", h.x, h.y, h.z);
                File.AppendAllText(Path.Combine(Path.GetDirectoryName(path), "shots.log"), line);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PhotoMode] shots.log: " + ex.Message);
            }
        }

        // ── The help on the screen (not in the saved frame) ───────────

        private void OnGUI()
        {
            if (!Active) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 15, richText = false };
                style.normal.textColor = new Color(1f, 0.95f, 0.8f);
                shadowStyle = new GUIStyle(style);
                shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            }
            if (grid)
            {
                Color keep = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.35f);
                for (int i = 1; i < 3; i++)
                {
                    GUI.DrawTexture(new Rect(Screen.width * i / 3f, 0f, 1f, Screen.height), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(0f, Screen.height * i / 3f, Screen.width, 1f), Texture2D.whiteTexture);
                }
                GUI.color = keep;
            }
            Camera cam = Camera.main;
            string text = "PHOTO MODE   " + (cam != null ? $"lens {cam.fieldOfView:0}°   " : "") + "Return: save   P: stop   H: help";
            if (help)
                text += "\nWASD move, Q/E down/up, right mouse or arrows turn, Z/C roll, X level, wheel or [ ] lens, Shift fast, Ctrl slow"
                      + "\nBackspace: the game camera again   G: thirds grid   The saved frame has no HUD and no text";
            if (Time.unscaledTime - savedAt < 4f) text += "\nSaved " + lastSavedLabel;
            var rect = new Rect(16f, 12f, Screen.width - 32f, 90f);
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, shadowStyle);
            GUI.Label(rect, text, style);
        }
    }
}
