using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.UI
{
    /// <summary>
    /// The loading screen (round 476, Bruno: "these preloads can be added to a loading screen?"; "yes, build the loading screen"). A level
    /// load from GameManager (LoadLevel, LoadGameplay, RestartLevel) shows the AC3 frame of the menus (MenuStyle.Frame: LOADING, the act,
    /// a bar, the step in the green status line) and loads the scene in the background. Then, with the game time stopped, it pays the
    /// first-use costs before her first frame, a step at a time so the bar moves: the cover map (CoverMap: about 71,000 rays), the sound
    /// effects (Sfx.WarmAll), the music of the level (MusicDirector.Preload), the shader variants (FirstUseWarmup, a few a frame), the characters of the game fonts. Then the game
    /// enters play (GameManager.OnLoadingDone) and the screen fades out. Play in the editor straight into a level has no loading
    /// screen: the same preloads run at the scene start (RoomTracker, FirstUseWarmup), as before.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        /// <summary>A load runs: FirstUseWarmup and GameManager wait for the screen.</summary>
        public static bool Busy { get; private set; }

        private const float Fade = 0.35f;
        private static LoadingScreen current;

        private CanvasGroup group;
        private RectTransform fill;
        private Text step, percent;

        /// <summary>Loads the scene behind the loading screen.</summary>
        public static void Load(string sceneName)
        {
            if (!GiveWay()) { Debug.LogWarning($"[Loading] a load runs already; {sceneName} waits for none"); return; }
            // A plain load has no opening over it: a mark left by a new game that did not reach its level goes.
            GlorifiedBody.Story.CutscenePlayer.OverLoadId = null;
            GlorifiedBody.Story.CutscenePlayer.LoadHold = null;
            var go = new GameObject("[LoadingScreen]");
            DontDestroyOnLoad(go);
            current = go.AddComponent<LoadingScreen>();
            current.Build(sceneName);
            Busy = true;
            current.StartCoroutine(current.Run(sceneName));
        }

        private string loading;
        private bool levelIn;

        /// <summary>
        /// True when no load runs. A screen whose level is in, while another scene is active now (a scene load from outside the
        /// screen, as a test's menu load), gives way to the new load (round 529: a test that ended in the warm steps lost its next load).
        /// </summary>
        private static bool GiveWay()
        {
            if (current == null) return true;
            if (!current.levelIn || SceneManager.GetActiveScene().name == current.loading)
            {
                // Round 549 (a test left the beach open, and 37 later tests lost their loads): say what holds the loader.
                if (Practicing)
                    Debug.LogWarning($"[Loading] the practice beach loads {current.loading}: a new load waits until the switch to the level " +
                                     "(a test waits for !LoadingScreen.Practicing && !LoadingScreen.Busy)");
                return false;
            }
            Debug.Log($"[Loading] the screen of {current.loading} gives way: {SceneManager.GetActiveScene().name} replaced its level");
            current.StopAllCoroutines();
            if (current.openingPlays != null) GlorifiedBody.Story.CutscenePlayer.LoadHold = null; // its title card holds no more
            Destroy(current.gameObject);
            current = null;
            Busy = false;
            Time.timeScale = 1f;
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Busy = false;
            Practicing = false;
            current = null;
            abortNewGame = false;
        }

        private static string ActName(string scene) =>
            scene.StartsWith("Act1") ? "ACT 1" : scene.StartsWith("Act2") ? "ACT 2" : scene.ToUpperInvariant();

        private void Build(string scene)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = true;

            var back = new GameObject("Black", typeof(RectTransform), typeof(Image));
            back.transform.SetParent(transform, false);
            MenuStyle.Fill((RectTransform)back.transform, 0f);
            back.GetComponent<Image>().color = new Color(0.01f, 0.012f, 0.018f, 1f);

            MenuStyle.MenuFrame frame = MenuStyle.Frame(transform, "LOADING", ActName(scene), "LOAD", "continue", "");
            frameRoot = frame.Root != null ? frame.Root.gameObject : null;
            Text label = MenuStyle.Words(frame.Content, "What", "PREPARING THE LEVEL", MenuStyle.Head, 40, MenuStyle.OffWhite, TextAnchor.MiddleLeft);
            MenuStyle.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(60f, 40f), new Vector2(900f, 60f));
            Image track = MenuStyle.Plate(frame.Content, "Track", MenuStyle.Track, new Color(0.95f, 0.94f, 0.9f, 0.6f));
            MenuStyle.Place(track.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(60f, 20f), new Vector2(1200f, 44f));
            var fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillObj.transform.SetParent(track.transform, false);
            fill = (RectTransform)fillObj.transform;
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = new Vector2(6f, 6f);
            fill.offsetMax = new Vector2(6f, -6f);
            var fillImg = fillObj.GetComponent<Image>();
            fillImg.color = MenuStyle.Orange;
            fillImg.raycastTarget = false;
            percent = MenuStyle.Words(frame.Content, "Percent", "0 %", MenuStyle.Head, 40, MenuStyle.Orange, TextAnchor.MiddleLeft);
            MenuStyle.Place(percent.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(1290f, 20f), new Vector2(200f, 44f));
            step = frame.Status;
            if (step != null) step.text = "THE LEVEL";
        }

        private void Show(float progress, string what)
        {
            progress = Mathf.Clamp01(progress);
            if (fill != null)
            {
                float width = ((RectTransform)fill.parent).rect.width - 12f;
                fill.offsetMax = new Vector2(6f + width * progress, -6f);
            }
            if (percent != null) percent.text = Mathf.RoundToInt(progress * 100f) + " %";
            if (step != null && what != null) step.text = what;
            if (what != null) Step = what;
        }

        /// <summary>The screen covers the game now (the bots count those frames as the screen's, not the beach's).</summary>
        public static bool Covered => current != null && current.group != null && current.group.alpha > 0.99f;

        /// <summary>The step of the load now (the bots time each frame by it).</summary>
        public static string Step { get; private set; } = "";

        private IEnumerator Run(string sceneName)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            loading = sceneName;
            Show(0f, "THE LEVEL");
            yield return null; // the screen shows before the load starts
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            while (op != null && !op.isDone)
            {
                Show(0.5f * Mathf.Clamp01(op.progress / 0.9f), "THE LEVEL");
                yield return null;
            }
            levelIn = true;
            float levelMs = (float)clock.Elapsed.TotalMilliseconds;
            IEnumerator rest = Preloads(sceneName, clock, levelMs, "");
            while (rest.MoveNext()) yield return rest.Current;
        }

        /// <summary>The steps after the level is in: the game time stops, the first-use costs, then play (Run, RunWithPractice).</summary>
        private IEnumerator Preloads(string sceneName, System.Diagnostics.Stopwatch clock, float levelMs, string extra)
        {
            Time.timeScale = 0f; // the scene waits behind the screen
            yield return null; // its Awake and Start ran

            var part = System.Diagnostics.Stopwatch.StartNew();
            Show(0.55f, "THE COVER MAP");
            yield return null;
            GlorifiedBody.Enemy.CoverMap.Warm();
            float coverMs = (float)part.Elapsed.TotalMilliseconds;

            part.Restart();
            Show(0.62f, "THE SOUNDS");
            yield return null;
            GlorifiedBody.Audio.Sfx.WarmAll();
            float soundMs = (float)part.Elapsed.TotalMilliseconds;

            part.Restart();
            Show(0.64f, "THE MUSIC");
            yield return null;
            int tracks = GlorifiedBody.Audio.MusicDirector.Preload();
            float musicMs = (float)part.Elapsed.TotalMilliseconds;

            part.Restart();
            Show(0.66f, "THE CODE");
            IEnumerator code = GlorifiedBody.Core.CodeWarm.Run(); // round 546: the game's code compiled before the first fight
            while (code.MoveNext()) yield return code.Current;
            float codeMs = (float)part.Elapsed.TotalMilliseconds;
            part.Restart();
            IEnumerator shaders = GlorifiedBody.Gore.Warmup.FirstUseWarmup.RunProgressive(sceneName, p => Show(0.66f + 0.3f * p, "THE SHADERS"));
            while (shaders.MoveNext()) yield return shaders.Current;
            float shaderMs = (float)part.Elapsed.TotalMilliseconds;

            part.Restart();
            Show(0.93f, "THE ROOMS");
            yield return null;
            int toured = 0;
            if (System.Environment.GetEnvironmentVariable("GB_NO_TOUR") != "1")
            {
                IEnumerator tour = Tour(p => Show(0.93f + 0.04f * p, "THE ROOMS"), n => toured = n);
                while (tour.MoveNext()) yield return tour.Current;
            }
            float tourMs = (float)part.Elapsed.TotalMilliseconds;

            part.Restart();
            Show(0.97f, "THE EFFECTS");
            yield return null;
            WarmEffects();
            int touched = TouchAssets();
            float touchMs = (float)part.Elapsed.TotalMilliseconds;

            part.Restart();
            Show(0.97f, "THE TEXT");
            yield return null;
            WarmFonts();
            float fontMs = (float)part.Elapsed.TotalMilliseconds;

            Show(1f, "READY");
            yield return null;
            string detail = $"scene={sceneName};{extra}level_ms={levelMs:0};cover_ms={coverMs:0};sound_ms={soundMs:0};music_ms={musicMs:0};tracks={tracks};shader_ms={shaderMs:0};tour_ms={tourMs:0};cameras={toured};touch_ms={touchMs:0};touched={touched};font_ms={fontMs:0};code_ms={codeMs:0};compiled={GlorifiedBody.Core.CodeWarm.Compiled};total_ms={clock.Elapsed.TotalMilliseconds:0}";
            RunTelemetry.Event("loading", detail);
            Debug.Log("[Loading] " + detail);

            Time.timeScale = 1f;
            Busy = false;
            GlorifiedBody.Systems.GameManager.Instance?.OnLoadingDone();
            group.blocksRaycasts = false;
            current = null; // the load is done: the next load may start while this screen fades (round 529: a test that ended in the fade lost its next load)
            for (float t = 0f; t < Fade; t += Time.unscaledDeltaTime)
            {
                group.alpha = 1f - t / Fade;
                yield return null;
            }
            Destroy(gameObject);
        }


        /// <summary>The pools and the tables that a fight uses at its first shot, kill or bark (rounds 519 to 527).</summary>
        private static void WarmEffects()
        {
            // Round 519: the first wave of a fight built these (16 ms, and a walk of every renderer for the attachment index).
            if (GlorifiedBody.Spectacle.SpectacleFx.Enabled) GlorifiedBody.Spectacle.SpectacleRig.Get();
            GlorifiedBody.Spectacle.Attachments.Warm();
            // Round 525: the bark table (a 134 KB CSV, read and parsed at the first bark: 160 ms when the G18 soldiers first saw her) and
            // the comment on a dropped gun.
            _ = GlorifiedBody.Enemy.BarkBook.Rows;
            GlorifiedBody.Interaction.GunComment.Line();
            GlorifiedBody.Rendering.LaserScorch.Warm(); // round 527: the spare scorch marks and glows
            GlorifiedBody.Rendering.FireFx.Warm(); // round 527: the fire rigs of bodies and things
            GlorifiedBody.Enemy.ShotEffects.WarmImpacts(); // round 529: the vendor impacts and the explosion
            GlorifiedBody.Enemy.EnemyProjectile.Warm(); // round 529: the bullets
            GlorifiedBody.Audio.OneShotPool.Warm(); // round 524: the sources of the one-shots
            GlorifiedBody.Destruction.BurstPool.Warm(); // round 524: the bursts of the chips and the breaks
            GlorifiedBody.Spectacle.WallDamage.Warm(); // round 522: the spare wall marks
            GlorifiedBody.Gore.LimbGorePool.Prewarm(); // round 521: the copies of a kill's gore
            GlorifiedBody.Player.ShockArc.Warm(); // round 545: the arcs of her shock
            _ = Resources.Load<AudioClip>(GlorifiedBody.Audio.RoomScore.PlaceholderMusic); // round 546: a fight with no kit loaded it in its first frame (10 ms)
            GlorifiedBody.Subtitles.SubtitleUI.Ensure(); // round 546: the first bark built the overlay in combat
        }

        /// <summary>
        /// A new game (round 532, Bruno: "surely we can squeeze in our loading as that happens?"). The level loads behind the menu's
        /// intro and the opening cutscene, with no loading screen while they cover it:
        /// 1. The scene loads in the background from START, at a low priority, so the intro stays smooth. It does not start yet.
        /// 2. When the intro ends on black, the opening starts (CutscenePlayer.PlayOverLoad). Its title card (a still) holds while the
        ///    scene starts and every preload runs (the cover map, the sounds, the music, the effects, the assets, the fonts, the shaders,
        ///    the camera tour). A frame that takes seconds does not show on a picture that does not move.
        /// 3. The movie plays with nothing behind it.
        /// 4. The game enters the cutscene state, and the end of the opening starts play.
        /// A skip, or an opening that ends before the load, shows this screen for the rest. With no opening (the tutorial) the screen
        /// shows after the intro, as for any load.
        /// </summary>
        public static void LoadNewGame(string sceneName, GlorifiedBody.Story.CutsceneAsset opening, System.Func<bool> introDone)
        {
            if (!GiveWay()) { Debug.LogWarning($"[Loading] a load runs already; {sceneName} waits for none"); return; }
            var go = new GameObject("[LoadingScreen]");
            DontDestroyOnLoad(go);
            current = go.AddComponent<LoadingScreen>();
            current.Build(sceneName);
            current.group.alpha = 0f; // the menu's intro covers the start
            Busy = true;
            current.StartCoroutine(current.RunNewGame(sceneName, opening, introDone));
        }

        /// <summary>The practice beach plays while the level loads (CONTINUE, LOAD and the test rooms, rounds 533, 553 and 558).</summary>
        public static bool Practicing { get; private set; }

        /// <summary>The longest work a frame on the beach, in milliseconds: the beach stays smooth while the level loads under it.</summary>
        public const float BeachBudgetMs = 4f;
        /// <summary>The shortest time on the beach, so a small room does not flash the beach (round 558, PROPOSED).</summary>
        public const float MinBeachSeconds = 1.5f;

        /// <summary>
        /// A load of a save with the practice beach first (round 533; round 558, Bruno: "the beach is a disguise to the loading ... so
        /// it's meant to be loading the level as the player is on the beach, and transition to the level (it wasn't even supposed to be
        /// a key press) when loading is complete"). No READY, no key.
        /// 1. Behind this screen: the beach, the list of the level's assets, the code, the shader variants, the sounds, the first-hit assets
        ///    and the fonts (each loads or compiles in pieces of up to 1.2 s that cannot be cut).
        /// 2. The screen fades and she plays. On the beach (the default, HeavyBeforeBeach false): the level's assets in the editor
        ///    (EditorAssets, BeachBudgetMs a frame: the editor loads a scene's assets on the main thread), the read (additive, not
        ///    active), the activation with the level held (ActivateHeld: its roots inactive in sceneLoaded, after Awake and before any
        ///    Start; the props become breakable there, as at a plain load; the other sceneLoaded listeners do not hear it; the beach's
        ///    camera director goes first), its music and figure prefabs, then the textures of the held level. In the editor the read and
        ///    the activation each stop the beach once (Act1: 2 to 4 s and 1.3 to 3 s); a player build reads on its loading thread. With
        ///    HeavyBeforeBeach true they run behind this screen, and the beach only has the textures. The corner line shows the share.
        /// 3. The switch, by itself when all is done (at least MinBeachSeconds on the beach): a black fade, the beach unloads, the level
        ///    is the active scene, its roots come back, its sceneLoaded listeners hear a single load (Dispatch: the save applies, the
        ///    music starts, the props become breakable, as on a plain load), the light probes join, the Starts, then the cover map, the
        ///    effect pools and the camera tour (SwitchPreloads), and the fade opens on play.
        /// With no sceneLoaded field (a new engine), the level loads the old way at the switch: single, behind the black.
        /// </summary>
        public static void LoadWithPractice(string sceneName)
        {
            if (!GiveWay()) { Debug.LogWarning($"[Loading] a load runs already; {sceneName} waits for none"); return; }
            GlorifiedBody.Story.CutscenePlayer.OverLoadId = null;
            GlorifiedBody.Story.CutscenePlayer.LoadHold = null;
            var go = new GameObject("[LoadingScreen]");
            DontDestroyOnLoad(go);
            current = go.AddComponent<LoadingScreen>();
            current.Build(sceneName);
            Busy = true;
            current.StartCoroutine(current.RunWithPractice(sceneName));
        }

        private GameObject frameRoot;
        private readonly System.Collections.Generic.List<GameObject> heldRoots = new System.Collections.Generic.List<GameObject>();
        private readonly System.Collections.Generic.List<Object> keepLoaded = new System.Collections.Generic.List<Object>();
        private System.Collections.Generic.HashSet<GameObject> beachRoots;
        private UnityEngine.Events.UnityAction<Scene, LoadSceneMode> heldListeners;
        private bool listenersHeld;
        private float heldMs, propsMs;
        private bool propsInstalled;

        private static System.Reflection.FieldInfo ListenerField =>
            typeof(SceneManager).GetField("sceneLoaded", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        /// <summary>The share of the load under the beach (the corner line): each step's share of the whole.</summary>
        private static void Share(float from, float to, float p) =>
            GlorifiedBody.Story.PracticeBeach.Progress = Mathf.Lerp(from, to, Mathf.Clamp01(p));

        private IEnumerator RunWithPractice(string sceneName)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            loading = sceneName;
            Show(0f, "THE BEACH");
            yield return null; // the screen shows before the beach loads
            AsyncOperation beach = SceneManager.LoadSceneAsync(GlorifiedBody.Story.PracticeBeach.SceneName);
            while (beach != null && !beach.isDone) yield return null;
            float beachMs = (float)clock.Elapsed.TotalMilliseconds;
            GlorifiedBody.Story.PracticeBeach.Progress = 0f;
            ThreadPriority priority = Application.backgroundLoadingPriority;
            var part = System.Diagnostics.Stopwatch.StartNew();
            bool additive = ListenerField != null;
            if (!additive) Debug.LogWarning("[Loading] SceneManager.sceneLoaded not found: the level loads behind the black at the switch");
            int assets = 0;
            float assetsMs = 0f, readMs = 0f, activateMs = 0f;
            AsyncOperation op = null;
            IEnumerator steps;

            // Behind this screen in both modes: the list of the level's assets (one call of about 1 s), the code, the shader variants, the
            // sounds, the first-hit assets and the fonts. Each compiles or loads in pieces of up to 1.2 s that cannot be cut (round 558:
            // beach freezes of 1.1, 1.2 and 0.6 s when they ran on the beach).
            Show(0.02f, "THE ASSETS");
            yield return null;
            string[] deps = EditorDependencies(sceneName);
            part.Restart();
            Show(0.05f, "THE CODE");
            steps = GlorifiedBody.Core.CodeWarm.Run(40f);
            while (steps.MoveNext()) yield return steps.Current;
            float codeMs = (float)part.Elapsed.TotalMilliseconds;
            part.Restart();
            Show(0.1f, "THE SHADERS");
            steps = WarmShaders(null);
            while (steps.MoveNext()) yield return steps.Current;
            float shaderMs = (float)part.Elapsed.TotalMilliseconds;
            part.Restart();
            Show(0.15f, "THE SOUNDS");
            yield return null;
            GlorifiedBody.Audio.Sfx.WarmAll();
            steps = FirstHits(null);
            while (steps.MoveNext()) yield return steps.Current;
            WarmFonts(); // the HUD draws its first text as the beach shows
            float warmMs = (float)part.Elapsed.TotalMilliseconds;

            // The steps that stop the main thread for seconds in the editor (Act1: the read 2 to 4 s, the activation 1.3 to 3 s, each in
            // one frame): behind this screen when HeavyBeforeBeach, else on the beach (below).
            if (HeavyBeforeBeach)
            {
                part.Restart();
                steps = EditorAssets(deps, 40f, p => Show(0.2f + 0.45f * p, "THE ASSETS"), n => assets = n);
                while (steps.MoveNext()) yield return steps.Current;
                assetsMs = (float)part.Elapsed.TotalMilliseconds;
                part.Restart();
                Show(0.65f, "THE LEVEL");
                yield return null;
                op = SceneManager.LoadSceneAsync(sceneName, additive ? LoadSceneMode.Additive : LoadSceneMode.Single);
                op.allowSceneActivation = false;
                while (op.progress < 0.9f) yield return null;
                readMs = (float)part.Elapsed.TotalMilliseconds;
                if (additive)
                {
                    part.Restart();
                    Show(0.85f, "THE LEVEL");
                    steps = ActivateHeld(op);
                    while (steps.MoveNext()) yield return steps.Current;
                    activateMs = (float)part.Elapsed.TotalMilliseconds;
                    steps = HeldMusic(sceneName);
                    while (steps.MoveNext()) yield return steps.Current;
                }
            }
            GlorifiedBody.Story.PracticeBeach.Progress = HeavyBeforeBeach ? (additive ? 0.8f : 0.3f) : 0.1f; // the share done here
            Show(1f, "THE BEACH");
            yield return null;

            // The beach plays: the game is not busy (its GameplayInitializer starts play), and this screen fades.
            Practicing = true;
            Busy = false;
            Time.timeScale = 1f;
            // The beach's GameplayInitializer can start in the frame its load ends, before this line: then it left "ready after the
            // load" with the game manager. This starts play in both orders.
            GlorifiedBody.Systems.GameManager.Instance?.OnLoadingDone();
            group.blocksRaycasts = false;
            // The first frames of play (the HUD and the sound wake up: one frame of 0.4 s in the bot runs) pass behind the screen.
            for (int i = 0; i < 3; i++) yield return null;
            for (float a = 1f; a > 0f; a -= Time.unscaledDeltaTime / Fade)
            {
                group.alpha = a;
                yield return null;
            }
            group.alpha = 0f;
            if (frameRoot != null) frameRoot.SetActive(false); // the switch shows only the black
            float shownAt = Time.realtimeSinceStartup;
            Application.backgroundLoadingPriority = ThreadPriority.Low; // a short slice of the main thread a frame: the beach first

            // On the beach: the level's assets a slice a frame, the read and the activation (each one long frame in the editor).
            if (!HeavyBeforeBeach)
            {
                Step = "ASSETS";
                part.Restart();
                steps = EditorAssets(deps, BeachBudgetMs, p => Share(0.1f, 0.5f, p), n => assets = n);
                while (steps.MoveNext()) yield return steps.Current;
                assetsMs = (float)part.Elapsed.TotalMilliseconds;
                Step = "READ";
                part.Restart();
                op = SceneManager.LoadSceneAsync(sceneName, additive ? LoadSceneMode.Additive : LoadSceneMode.Single);
                op.allowSceneActivation = false;
                while (op.progress < 0.9f) { Share(0.5f, 0.65f, op.progress / 0.9f); yield return null; }
                readMs = (float)part.Elapsed.TotalMilliseconds;
                if (additive)
                {
                    Share(0f, 0.65f, 1f);
                    Step = "ACTIVATE";
                    part.Restart();
                    steps = ActivateHeld(op);
                    while (steps.MoveNext()) yield return steps.Current;
                    activateMs = (float)part.Elapsed.TotalMilliseconds;
                    Share(0f, 0.75f, 1f);
                    Step = "MUSIC";
                    steps = HeldMusic(sceneName);
                    while (steps.MoveNext()) yield return steps.Current;
                }
            }

            // The steps on the held level: the textures and meshes of its renderers.
            float heldStepsMs = 0f;
            if (additive)
            {
                Share(0f, 0.8f, 1f);
                Step = "HELD";
                part.Restart();
                steps = HeldSteps(sceneName, p => Share(0.8f, 0.95f, p));
                while (steps.MoveNext()) yield return steps.Current;
                heldStepsMs = (float)part.Elapsed.TotalMilliseconds;
            }
            Share(0f, 0.95f, 1f);
            Step = "WAIT";

            // The switch, when the beach has shown long enough (and no test holds it).
            while (Time.realtimeSinceStartup - shownAt < MinBeachSeconds || GlorifiedBody.Story.PracticeBeach.Hold) yield return null;
            float practiceMs = (float)clock.Elapsed.TotalMilliseconds;
            GlorifiedBody.Story.PracticeBeach.Progress = 1f;
            Practicing = false;
            Busy = true;
            GlorifiedBody.Systems.GameManager.Instance?.EnterLoading();
            group.blocksRaycasts = true;
            Show(1f, "THE SWITCH");
            for (float a = 0f; a < 1f; a += Time.unscaledDeltaTime / Fade)
            {
                group.alpha = a;
                yield return null;
            }
            group.alpha = 1f;
            yield return null;
            var black = System.Diagnostics.Stopwatch.StartNew();
            Application.backgroundLoadingPriority = ThreadPriority.High;
            string listeners = "";
            if (additive)
            {
                Scene beachScene = SceneManager.GetSceneByName(GlorifiedBody.Story.PracticeBeach.SceneName);
                AsyncOperation gone = beachScene.isLoaded ? SceneManager.UnloadSceneAsync(beachScene) : null;
                while (gone != null && !gone.isDone) yield return null;
                Scene level = SceneManager.GetSceneByName(sceneName);
                if (!level.IsValid() || !level.isLoaded)
                {
                    // A scene load from outside (a test's menu load) took the level away: give the load up.
                    Debug.LogWarning($"[Loading] {sceneName} is gone before the switch: the load stops");
                    Application.backgroundLoadingPriority = priority;
                    Finish();
                    yield break;
                }
                SceneManager.SetActiveScene(level);
                Time.timeScale = 0f; // the level waits behind the black, as behind the loading screen
                foreach (GameObject root in heldRoots) if (root != null) root.SetActive(true);
                heldRoots.Clear();
                // Its listeners hear the load now, as a single load: after Awake and OnEnable, before Start.
                listeners = Dispatch(level);
                LightProbes.Tetrahedralize();
            }
            else
            {
                op.allowSceneActivation = true;
                while (!op.isDone) yield return null;
            }
            levelIn = true;
            Application.backgroundLoadingPriority = priority;
            float levelMs = (float)black.Elapsed.TotalMilliseconds;
            IEnumerator rest = SwitchPreloads(sceneName, clock, black, levelMs,
                $"practice=1;additive={(additive ? 1 : 0)};heavy_first={(HeavyBeforeBeach ? 1 : 0)};beach_ms={beachMs:0};assets={assets};assets_ms={assetsMs:0};" +
                $"read_ms={readMs:0};activate_ms={activateMs:0};held_ms={heldMs:0};props_ms={propsMs:0};code_ms={codeMs:0};shader_ms={shaderMs:0};warm_ms={warmMs:0};" +
                $"held_steps_ms={heldStepsMs:0};practice_ms={practiceMs:0};listeners={listeners};");
            while (rest.MoveNext()) yield return rest.Current;
        }

        /// <summary>
        /// THE MODE (round 558, Bruno decides): false (the default) = the read and the activation run on the beach, closest to Bruno's
        /// words ("loading the level as the player is on the beach"); in the editor each stops the beach once (Act1: the read 2 to 4 s,
        /// the activation 1.3 to 3 s), a player build reads on its loading thread. true = they run behind the first screen, with the
        /// one-piece loads (code, shaders, sounds, music): a longer first screen, a smooth
        /// short beach, a shorter black at the switch. The bots set it with GB_BEACH_HEAVY_FIRST=1 or 0.
        /// </summary>
        public static bool HeavyBeforeBeach = System.Environment.GetEnvironmentVariable("GB_BEACH_HEAVY_FIRST") == "1";

        /// <summary>The level's sceneLoaded listeners, one at a time, as a single load. Returns the slowest three, for the log.</summary>
        private string Dispatch(Scene level)
        {
            var all = ListenerField.GetValue(null) as UnityEngine.Events.UnityAction<Scene, LoadSceneMode>;
            if (all == null) return "";
            var times = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, float>>();
            var watch = new System.Diagnostics.Stopwatch();
            foreach (System.Delegate d in all.GetInvocationList())
            {
                // The props were made breakable when the level woke (HoldLevel): not twice.
                if (propsInstalled && d.Method.DeclaringType == typeof(GlorifiedBody.Spectacle.PropBreakables) && d.Method.Name == "OnLoaded") continue;
                watch.Restart();
                try { ((UnityEngine.Events.UnityAction<Scene, LoadSceneMode>)d).Invoke(level, LoadSceneMode.Single); }
                catch (System.Exception e) { Debug.LogException(e); }
                times.Add(new System.Collections.Generic.KeyValuePair<string, float>(d.Method.DeclaringType?.Name + "." + d.Method.Name, (float)watch.Elapsed.TotalMilliseconds));
            }
            times.Sort((a, b) => b.Value.CompareTo(a.Value));
            var top = new System.Text.StringBuilder();
            for (int i = 0; i < times.Count && i < 3; i++) top.Append(i > 0 ? "," : "").Append(times[i].Key).Append(':').Append(times[i].Value.ToString("0"));
            return top.ToString();
        }

        /// <summary>The level loads, held under the beach: the activation, its roots inactive in sceneLoaded, its listeners held back.</summary>
        private IEnumerator ActivateHeld(AsyncOperation op)
        {
            Scene beachScene = SceneManager.GetSceneByName(GlorifiedBody.Story.PracticeBeach.SceneName);
            beachRoots = new System.Collections.Generic.HashSet<GameObject>(beachScene.IsValid() ? beachScene.GetRootGameObjects() : new GameObject[0]);
            // The beach's camera director goes first: the level's director gives way to one that exists in its Awake. The beach camera
            // stays where it is (the beach has one camera).
            GlorifiedBody.Cameras.FixedCameraDirector director = GlorifiedBody.Cameras.FixedCameraDirector.Instance;
            if (director != null && director.gameObject.scene == beachScene) Destroy(director);
            yield return null;
            System.Reflection.FieldInfo field = ListenerField;
            heldListeners = field.GetValue(null) as UnityEngine.Events.UnityAction<Scene, LoadSceneMode>;
            field.SetValue(null, new UnityEngine.Events.UnityAction<Scene, LoadSceneMode>(HoldLevel));
            listenersHeld = true;
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            if (listenersHeld) RestoreListeners(); // the level did not report (it should): every listener comes back
        }

        /// <summary>
        /// sceneLoaded during the held activation: the level's roots go inactive (after Awake and OnEnable, before any Start), with any
        /// root that the level's Awake made in the beach scene (it would go with the beach). The other listeners come back.
        /// </summary>
        private void HoldLevel(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != loading) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            RestoreListeners();
            // The props become breakable here, as at a plain load: the level is awake and active, and no Start ran. Act1: 0.5 s here,
            // 2 to 3 s when the same call ran in the black of the switch (the level active and lit then).
            propsMs = 0f;
            if (GlorifiedBody.Spectacle.SpectacleFx.Enabled)
            {
                GlorifiedBody.Spectacle.PropBreakables.Install(scene);
                propsInstalled = true;
                propsMs = (float)watch.Elapsed.TotalMilliseconds;
            }
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.activeSelf) { root.SetActive(false); heldRoots.Add(root); }
            Scene beachScene = SceneManager.GetSceneByName(GlorifiedBody.Story.PracticeBeach.SceneName);
            if (beachScene.IsValid() && beachRoots != null)
                foreach (GameObject root in beachScene.GetRootGameObjects())
                {
                    if (beachRoots.Contains(root)) continue;
                    SceneManager.MoveGameObjectToScene(root, scene);
                    if (root.activeSelf) { root.SetActive(false); heldRoots.Add(root); }
                }
            heldMs = (float)watch.Elapsed.TotalMilliseconds;
        }

        /// <summary>The sceneLoaded listeners come back (with any that the level's Awake added meanwhile).</summary>
        private void RestoreListeners()
        {
            if (!listenersHeld) return;
            listenersHeld = false;
            System.Reflection.FieldInfo field = ListenerField;
            var now = field.GetValue(null) as UnityEngine.Events.UnityAction<Scene, LoadSceneMode>;
            now -= HoldLevel;
            field.SetValue(null, (UnityEngine.Events.UnityAction<Scene, LoadSceneMode>)System.Delegate.Combine(heldListeners, now));
            heldListeners = null;
        }

        /// <summary>
        /// The editor loads a scene's assets on the main thread at its read and its activation (Act1: 5.6 s in one frame). Here they load
        /// first, a slice a frame. A player build reads them on its loading thread, so this is for the editor only.
        /// </summary>
        private IEnumerator EditorAssets(string[] deps, float budgetMs, System.Action<float> progress, System.Action<int> count)
        {
#if UNITY_EDITOR
            if (deps == null) { count(0); yield break; }
            var slice = System.Diagnostics.Stopwatch.StartNew();
            int n = 0;
            for (int i = 0; i < deps.Length; i++)
            {
                string dep = deps[i];
                if (dep.EndsWith(".cs") || dep.EndsWith(".unity") || dep.EndsWith(".dll")) continue;
                Object main = UnityEditor.AssetDatabase.LoadMainAssetAtPath(dep);
                if (main != null) { keepLoaded.Add(main); n++; }
                if (slice.Elapsed.TotalMilliseconds > budgetMs)
                {
                    progress(i / (float)deps.Length);
                    yield return null;
                    slice.Restart();
                }
            }
            count(n);
#else
            count(0);
            yield break;
#endif
        }

        /// <summary>The level's assets in the editor (null in a player build, which reads them with the scene).</summary>
        private static string[] EditorDependencies(string sceneName)
        {
#if UNITY_EDITOR
            foreach (UnityEditor.EditorBuildSettingsScene s in UnityEditor.EditorBuildSettings.scenes)
                if (System.IO.Path.GetFileNameWithoutExtension(s.path) == sceneName) return UnityEditor.AssetDatabase.GetDependencies(s.path, true);
#endif
            return null;
        }

        /// <summary>The shader variants of both warm-up sets, a few a frame (FirstUseWarmup draws its prefabs at the switch).</summary>
        private static IEnumerator WarmShaders(System.Action<float> progress)
        {
            var sets = new[]
            {
                Resources.Load<GlorifiedBody.Gore.Warmup.WarmupSet>(GlorifiedBody.Gore.Warmup.WarmupSet.RoomsResourcePath),
                Resources.Load<GlorifiedBody.Gore.Warmup.WarmupSet>(GlorifiedBody.Gore.Warmup.WarmupSet.ResourcePath),
            };
            int total = 0, done = 0;
            foreach (var set in sets) if (set != null) foreach (ShaderVariantCollection c in set.collections) if (c != null) total += c.variantCount;
            var slice = System.Diagnostics.Stopwatch.StartNew();
            foreach (var set in sets)
            {
                if (set == null) continue;
                foreach (ShaderVariantCollection c in set.collections)
                {
                    if (c == null || c.variantCount == 0 || c.isWarmedUp) { done += c != null ? c.variantCount : 0; continue; }
                    while (!c.WarmUpProgressively(1))
                    {
                        done++;
                        if (slice.Elapsed.TotalMilliseconds > BeachBudgetMs)
                        {
                            progress?.Invoke(total > 0 ? done / (float)total : 1f);
                            yield return null;
                            slice.Restart();
                        }
                    }
                }
            }
            progress?.Invoke(1f);
        }

        /// <summary>The Resources assets of the first hits (as TouchAssets), one load a frame.</summary>
        private IEnumerator FirstHits(System.Action<float> progress)
        {
            var loads = new System.Func<Object[]>[]
            {
                () => new Object[] { GlorifiedBody.Enemy.ShotEffects.Load() },
                () => Resources.LoadAll<AudioClip>("Spectacle/Heavy"),
                () => new Object[] { Resources.Load<GameObject>(GlorifiedBody.Gore.GoreBootstrap.ResourcePath) },
                () => new Object[] { Resources.Load<GameObject>("ThatIndividualGore/PF_ThatIndividualGore") },
                () => new Object[] { Resources.Load<GlorifiedBody.Destruction.DestructionFxSettings>("Destruction/destruction_fx") },
                () => new Object[] { Resources.Load<GameObject>(GlorifiedBody.Enemy.EnemyGrenade.ModelHe) },
                () => new Object[] { Resources.Load<GameObject>(GlorifiedBody.Enemy.EnemyGrenade.ModelGas) },
                () => Resources.LoadAll<Texture2D>("Spectacle"),
                () => new Object[] { Resources.Load<Material>(GlorifiedBody.Destruction.GlassPane.CrackMaterialResource) },
                () => Resources.LoadAll<Material>("Effects/Fx"),
                () => new Object[] { Resources.Load<AudioClip>(GlorifiedBody.Audio.RoomScore.PlaceholderMusic) },
                () => { var set = Resources.Load<GlorifiedBody.Gore.Warmup.WarmupSet>(GlorifiedBody.Gore.Warmup.WarmupSet.RoomsResourcePath);
                        return set != null && set.drawPrefabs != null ? set.drawPrefabs : new Object[0]; },
            };
            for (int i = 0; i < loads.Length; i++)
            {
                foreach (Object o in loads[i]())
                {
                    if (o == null) continue;
                    keepLoaded.Add(o);
                    if (o is Texture t) _ = t.width;
                }
                progress?.Invoke((i + 1f) / loads.Length);
                yield return null;
            }
        }

        /// <summary>
        /// The music of the held level's rooms, a key a frame (MusicDirector.Preload at the switch then finds it loaded), and the prefabs
        /// of its figures that spawn later. A folder or a prefab loads in one piece (up to a third of a second): behind the screen.
        /// </summary>
        private IEnumerator HeldMusic(string sceneName)
        {
            Scene level = SceneManager.GetSceneByName(sceneName);
            // The music of its rooms (MusicDirector.Preload at the switch then finds them loaded).
            var keys = new System.Collections.Generic.HashSet<string> { GlorifiedBody.Audio.MusicDirector.DemoKey, GlorifiedBody.Audio.MusicDirector.Placeholder };
            foreach (GlorifiedBody.Audio.RoomMusic m in FindObjectsByType<GlorifiedBody.Audio.RoomMusic>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (m != null && m.gameObject.scene == level && !string.IsNullOrEmpty(m.Key))
                {
                    keys.Add(m.Key);
                    string extra = GlorifiedBody.Audio.MusicDirector.ExtraKey(m.Key); // rounds 662, 668 and round 681
                    if (extra != null) keys.Add(extra);
                }
            yield return null;
            foreach (string key in keys)
            {
                foreach (AudioClip c in Resources.LoadAll<AudioClip>(GlorifiedBody.Audio.MusicDirector.Folder + key))
                {
                    if (c == null) continue;
                    keepLoaded.Add(c);
                    if (c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
                }
                yield return null;
            }
            // The figures that spawn later.
            var kinds = new System.Collections.Generic.HashSet<string>();
            foreach (GlorifiedBody.Enemy.EnemySpawn spawn in FindObjectsByType<GlorifiedBody.Enemy.EnemySpawn>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (spawn != null && kinds.Add(spawn.kind))
                {
                    GameObject prefab = Resources.Load<GameObject>(GlorifiedBody.Enemy.EnemySpawn.Folder + spawn.kind);
                    if (prefab != null) { keepLoaded.Add(prefab); TouchRenderers(prefab.GetComponentsInChildren<Renderer>(true)); }
                    yield return null;
                }
        }

        /// <summary>With the level held: the textures and meshes of its renderers, in slices.</summary>
        private IEnumerator HeldSteps(string sceneName, System.Action<float> progress)
        {
            Scene level = SceneManager.GetSceneByName(sceneName);
            // The textures and meshes of the level's renderers (the inactive ones too).
            var all = new System.Collections.Generic.List<Renderer>();
            foreach (GameObject root in level.GetRootGameObjects()) all.AddRange(root.GetComponentsInChildren<Renderer>(true));
            yield return null;
            var slice = System.Diagnostics.Stopwatch.StartNew();
            var one = new Renderer[1];
            for (int i = 0; i < all.Count; i++)
            {
                one[0] = all[i];
                TouchRenderers(one);
                if (slice.Elapsed.TotalMilliseconds > BeachBudgetMs)
                {
                    progress((float)i / all.Count);
                    yield return null;
                    slice.Restart();
                }
            }
            progress(1f);
        }

        private static readonly System.Collections.Generic.List<int> touchIds = new System.Collections.Generic.List<int>();
        private static readonly Mesh[] touchMeshes = new Mesh[4];

        /// <summary>Loads the textures and the meshes of these renderers (the width loads a texture; the vertex count a mesh).</summary>
        private static int TouchRenderers(Renderer[] renderers)
        {
            int n = 0;
            void Touch(Material m)
            {
                if (m == null) return;
                touchIds.Clear();
                m.GetTexturePropertyNameIDs(touchIds);
                foreach (int id in touchIds) { Texture t = m.GetTexture(id); if (t != null && t.width > 0) n++; }
            }
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                foreach (Material m in r.sharedMaterials) Touch(m);
                if (r is ParticleSystemRenderer pr)
                {
                    Touch(pr.trailMaterial);
                    int count = pr.GetMeshes(touchMeshes);
                    for (int i = 0; i < count; i++) if (touchMeshes[i] != null && touchMeshes[i].vertexCount > 0) n++;
                }
                else if (r is SkinnedMeshRenderer sk) { if (sk.sharedMesh != null && sk.sharedMesh.vertexCount > 0) n++; }
                else if (r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null && f.sharedMesh.vertexCount > 0) n++;
            }
            return n;
        }

        /// <summary>
        /// Behind the black of the switch, the steps that need the level active: the cover map, the music list, the effect pools (they
        /// live in the active scene), the touch of what the level made at its start, the prefab draw of the warm-up set, the camera tour.
        /// Then play, and the fade opens.
        /// </summary>
        private IEnumerator SwitchPreloads(string sceneName, System.Diagnostics.Stopwatch clock, System.Diagnostics.Stopwatch black, float levelMs, string extra)
        {
            Time.timeScale = 0f; // the scene waits behind the black
            yield return null; // its Starts ran
            float startMs = (float)black.Elapsed.TotalMilliseconds - levelMs;
            var part = System.Diagnostics.Stopwatch.StartNew();
            GlorifiedBody.Enemy.CoverMap.Warm();
            GlorifiedBody.Audio.Sfx.WarmAll();
            int tracks = GlorifiedBody.Audio.MusicDirector.Preload();
            WarmEffects();
            float warmMs = (float)part.Elapsed.TotalMilliseconds;
            yield return null;
            part.Restart();
            IEnumerator draw = GlorifiedBody.Gore.Warmup.FirstUseWarmup.RunProgressive(sceneName, null); // the variants are warm: only its draw
            while (draw.MoveNext()) yield return draw.Current;
            float drawMs = (float)part.Elapsed.TotalMilliseconds;
            part.Restart();
            int toured = 0;
            if (System.Environment.GetEnvironmentVariable("GB_NO_TOUR") != "1")
            {
                IEnumerator tour = Tour(null, n => toured = n, 16, System.Environment.GetEnvironmentVariable("GB_TOUR_FULL") != "1");
                while (tour.MoveNext()) yield return tour.Current;
            }
            float tourMs = (float)part.Elapsed.TotalMilliseconds;
            float blackMs = (float)black.Elapsed.TotalMilliseconds;
            string detail = $"scene={sceneName};{extra}level_ms={levelMs:0};start_ms={startMs:0};switch_warm_ms={warmMs:0};tracks={tracks};draw_ms={drawMs:0};" +
                            $"tour_ms={tourMs:0};cameras={toured};black_ms={blackMs:0};total_ms={clock.Elapsed.TotalMilliseconds:0}";
            RunTelemetry.Event("loading", detail);
            Debug.Log("[Loading] " + detail);
            LastSwitchMs = blackMs;
            keepLoaded.Clear();

            Time.timeScale = 1f;
            Busy = false;
            GlorifiedBody.Systems.GameManager.Instance?.OnLoadingDone();
            group.blocksRaycasts = false;
            current = null;
            for (float t = 0f; t < Fade; t += Time.unscaledDeltaTime)
            {
                group.alpha = 1f - t / Fade;
                yield return null;
            }
            Destroy(gameObject);
        }

        /// <summary>The time in the black of the last switch from the beach, in milliseconds (the bots and the tests read it).</summary>
        public static float LastSwitchMs { get; private set; }

        /// <summary>A load that stops: the game is free again.</summary>
        private void Finish()
        {
            Practicing = false;
            Busy = false;
            Time.timeScale = 1f;
            current = null;
            Destroy(gameObject);
        }

        private static bool abortNewGame;

        /// <summary>Tests: a new game stopped in the menu's intro goes back to the menu (after the level, which cannot be cancelled).</summary>
        public static void AbortNewGame()
        {
            if (current != null && Busy) abortNewGame = true;
        }

        private bool introOver;
        private GlorifiedBody.Story.CutsceneAsset openingPlays;

        /// <summary>This screen shows when nothing else covers the load: after the intro, with no opening, a skipped one or one at its end.</summary>
        private void Cover()
        {
            bool show = introOver && (openingPlays == null || !GlorifiedBody.Story.CutscenePlayer.IsPlaying
                || GlorifiedBody.Story.CutscenePlayer.SkippedNow || GlorifiedBody.Story.CutscenePlayer.ShotIndex < 0);
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime / 0.2f);
        }

        private IEnumerator RunNewGame(string sceneName, GlorifiedBody.Story.CutsceneAsset opening, System.Func<bool> introDone)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            ThreadPriority priority = Application.backgroundLoadingPriority;
            loading = sceneName;
            Show(0f, "THE LEVEL");
            // Round 553 (Bruno, 2026-11-30: the logo animation "keeps stuck there"): the read of Act1 in the editor took 12.8 s and
            // stopped the frames of the 4.3 s intro (intro_ms 13027). The read starts when the intro is black, under the title card.
            while (introDone != null && !introDone() && !abortNewGame) yield return null;
            if (abortNewGame)
            {
                // A test stopped the new game in the intro (AbortNewGame): no level load started, so the menu loads at once.
                abortNewGame = false;
                Time.timeScale = 1f;
                Busy = false;
                current = null;
                SceneManager.LoadScene("Main_Menu");
                Destroy(gameObject);
                yield break;
            }
            float introMs = (float)clock.Elapsed.TotalMilliseconds;
            Application.backgroundLoadingPriority = ThreadPriority.Low; // the title card fades in first: a short slice a frame
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            op.allowSceneActivation = false;
            float readAtIntro = op.progress;
            introOver = true;

            bool hold = true;
            if (opening != null)
            {
                GlorifiedBody.Story.CutscenePlayer.LoadHold = () => hold;
                if (GlorifiedBody.Story.CutscenePlayer.PlayOverLoad(opening)) openingPlays = opening;
                else GlorifiedBody.Story.CutscenePlayer.LoadHold = null;
            }
            // The title card on the screen (its fade in done) before the long frames.
            while (openingPlays != null && GlorifiedBody.Story.CutscenePlayer.IsPlaying
                   && !(GlorifiedBody.Story.CutscenePlayer.ShowsPicture && ScreenFade.Alpha < 0.01f) && !GlorifiedBody.Story.CutscenePlayer.SkippedNow)
            {
                Cover();
                yield return null;
            }
            Application.backgroundLoadingPriority = ThreadPriority.High;
            while (op.progress < 0.9f)
            {
                Cover();
                Show(0.5f * Mathf.Clamp01(op.progress / 0.9f), "THE LEVEL");
                yield return null;
            }
            op.allowSceneActivation = true;
            while (!op.isDone) { Cover(); yield return null; }
            levelIn = true;
            Application.backgroundLoadingPriority = priority;
            float levelMs = (float)clock.Elapsed.TotalMilliseconds;
            Time.timeScale = 0f; // the scene waits behind the title card
            yield return null; // its Awake and Start ran
            // The level's music director is new: it takes the opening's score, as it does when the level plays the cutscene itself.
            if (openingPlays != null && GlorifiedBody.Story.CutscenePlayer.IsPlaying) GlorifiedBody.Audio.MusicDirector.Score(openingPlays.music);

            var part = System.Diagnostics.Stopwatch.StartNew();
            Show(0.55f, "THE COVER MAP");
            Cover();
            yield return null;
            GlorifiedBody.Enemy.CoverMap.Warm();
            GlorifiedBody.Audio.Sfx.WarmAll();
            int tracks = GlorifiedBody.Audio.MusicDirector.Preload();
            Show(0.6f, "THE EFFECTS");
            Cover();
            yield return null;
            IEnumerator code = GlorifiedBody.Core.CodeWarm.Run(); // round 546: the game's code compiled behind the title card
            while (code.MoveNext()) { Cover(); yield return code.Current; }
            WarmEffects();
            int touched = TouchAssets();
            Show(0.65f, "THE TEXT");
            Cover();
            yield return null;
            WarmFonts();
            float heldMs = (float)part.Elapsed.TotalMilliseconds;

            // The shaders and the camera tour stay behind the title card too: one camera a frame behind the movie took 11.8 s at about
            // 17 frames a second (the first newgame run), and a movie that stutters shows it.
            part.Restart();
            IEnumerator shaders = GlorifiedBody.Gore.Warmup.FirstUseWarmup.RunProgressive(sceneName, p => Show(0.66f + 0.27f * p, "THE SHADERS"));
            while (shaders.MoveNext()) { Cover(); yield return shaders.Current; }
            float shaderMs = (float)part.Elapsed.TotalMilliseconds;

            part.Restart();
            int toured = 0;
            if (System.Environment.GetEnvironmentVariable("GB_NO_TOUR") != "1")
            {
                IEnumerator tour = Tour(p => { Cover(); Show(0.93f + 0.06f * p, "THE ROOMS"); }, n => toured = n);
                while (tour.MoveNext()) yield return tour.Current;
            }
            float tourMs = (float)part.Elapsed.TotalMilliseconds;

            // The title card goes, and the movie plays with nothing behind it.
            hold = false;
            GlorifiedBody.Story.CutscenePlayer.LoadHold = null;

            Show(1f, "READY");
            Cover();
            yield return null;
            bool underOpening = openingPlays != null && GlorifiedBody.Story.CutscenePlayer.IsPlaying && !GlorifiedBody.Story.CutscenePlayer.SkippedNow;
            string detail = $"scene={sceneName};new_game=1;opening={(openingPlays != null ? openingPlays.cutsceneId : "-")};intro_ms={introMs:0};read_at_intro={readAtIntro:0.00};level_ms={levelMs:0};held_ms={heldMs:0};tracks={tracks};touched={touched};shader_ms={shaderMs:0};tour_ms={tourMs:0};cameras={toured};under_opening={(underOpening ? 1 : 0)};total_ms={clock.Elapsed.TotalMilliseconds:0}";
            RunTelemetry.Event("loading", detail);
            Debug.Log("[Loading] " + detail);

            Time.timeScale = 1f;
            Busy = false;
            GlorifiedBody.Systems.GameManager.Instance?.OnLoadingDone(underOpening); // the cutscene state while the opening plays on
            group.blocksRaycasts = false;
            current = null;
            for (float a = group.alpha; a > 0f; a -= Time.unscaledDeltaTime / Fade)
            {
                group.alpha = a;
                yield return null;
            }
            Destroy(gameObject);
        }

        /// <summary>
        /// The camera tour (round 477, Bruno: "have camera tour behind the loading screen to see if improves hitching"): every fixed camera
        /// of the level in turn, as the game draws it (the director takes the camera, RoomTracker shows its rooms and lamps), one small
        /// frame each. The first draw of a room (its meshes, textures and shader states, 50 ms and more in H7) happens here, not in play.
        /// Then her own camera comes back. GB_NO_TOUR=1 skips it (the A/B).
        /// </summary>
        private static IEnumerator Tour(System.Action<float> progress, System.Action<int> count, int perFrame = 4, bool cover = false)
        {
            GlorifiedBody.Cameras.FixedCameraDirector director = GlorifiedBody.Cameras.FixedCameraDirector.Instance;
            if (director == null) yield break;
            GlorifiedBody.Cameras.FixedCamera[] cams = FindObjectsByType<GlorifiedBody.Cameras.FixedCamera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (cover) cams = CoverCameras(cams, 2);
            var rt = RenderTexture.GetTemporary(640, 360, 24, RenderTextureFormat.DefaultHDR);
            int n = 0;
            for (int i = 0; i < cams.Length; i++)
            {
                if (cams[i] == null) continue;
                director.Override(cams[i]);
                GlorifiedBody.Rooms.RoomTracker.Instance?.Recull();
                Camera cam = Camera.main;
                if (cam != null)
                {
                    RenderTexture keep = cam.targetTexture;
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = keep;
                    n++;
                }
                if (i % perFrame == perFrame - 1) { progress?.Invoke(i / (float)cams.Length); yield return null; }
            }
            director.Override(null);
            GlorifiedBody.Rooms.RoomTracker.Instance?.Recull();
            RenderTexture.ReleaseTemporary(rt);
            count?.Invoke(n);
        }

        /// <summary>
        /// The tour of the switch from the beach (round 558: the full tour was 3.6 to 6.9 s of the black). Each camera draws her room and
        /// the rooms it sees (FixedCamera.sees, RoomTracker.Cull). This keeps every camera that sees her room, then adds the camera that
        /// sees the most rooms not yet seen twice, until each room is seen by `times` cameras (or by all that see it).
        /// </summary>
        private static GlorifiedBody.Cameras.FixedCamera[] CoverCameras(GlorifiedBody.Cameras.FixedCamera[] cams, int times)
        {
            string here = GlorifiedBody.Rooms.RoomTracker.Current != null ? GlorifiedBody.Rooms.RoomTracker.Current.id : null;
            var need = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var c in cams)
                if (c != null && c.sees != null)
                    foreach (string id in c.sees) need[id] = times;
            var chosen = new System.Collections.Generic.List<GlorifiedBody.Cameras.FixedCamera>();
            var left = new System.Collections.Generic.List<GlorifiedBody.Cameras.FixedCamera>();
            foreach (var c in cams)
            {
                if (c == null || c.sees == null || c.sees.Length == 0) continue; // it draws only her room and its neighbours
                if (here != null && System.Array.IndexOf(c.sees, here) >= 0)
                {
                    chosen.Add(c);
                    foreach (string id in c.sees) need[id]--;
                }
                else left.Add(c);
            }
            while (left.Count > 0)
            {
                int best = -1, bestGain = 0;
                for (int i = 0; i < left.Count; i++)
                {
                    int gain = 0;
                    foreach (string id in left[i].sees) if (need[id] > 0) gain++;
                    if (gain > bestGain) { bestGain = gain; best = i; }
                }
                if (best < 0) break;
                foreach (string id in left[best].sees) need[id]--;
                chosen.Add(left[best]);
                left.RemoveAt(best);
            }
            return chosen.ToArray();
        }

        /// <summary>
        /// Round 511 (the G18 hitch: a frame of 267 ms in a fight, 130 to 160 ms of it a read from disk). After the scene loads, the
        /// editor unloads the assets that nothing uses at that moment ("Unloading 72 Unused Serialized files"). An effect that has not
        /// played yet then reads its mesh or texture back from disk in its first draw (ParticleSystem.ScheduleGeometryJobs, the cull's
        /// CreateSharedRendererScene). This touches the meshes and the textures of every renderer and particle system of the scene, the
        /// inactive ones too, so they load here. Returns how many assets it touched.
        /// </summary>
        private static int TouchAssets()
        {
            int n = 0;
            var ids = new System.Collections.Generic.List<int>();
            var meshes = new Mesh[4]; // GetMeshes takes 4 at most
            void Touch(Material m)
            {
                if (m == null) return;
                ids.Clear();
                m.GetTexturePropertyNameIDs(ids);
                foreach (int id in ids) { Texture t = m.GetTexture(id); if (t != null && t.width > 0) n++; } // the width loads it (GetTexture alone left it to the texture streaming)
            }
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r == null) continue;
                foreach (Material m in r.sharedMaterials) Touch(m);
                if (r is ParticleSystemRenderer pr)
                {
                    Touch(pr.trailMaterial);
                    int count = pr.GetMeshes(meshes);
                    for (int i = 0; i < count; i++) if (meshes[i] != null && meshes[i].vertexCount > 0) n++;
                }
                else if (r is SkinnedMeshRenderer sk) { if (sk.sharedMesh != null && sk.sharedMesh.vertexCount > 0) n++; }
                else if (r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null && f.sharedMesh.vertexCount > 0) n++;
            }
            // The figures that spawn later (a marker in a group that is off at the load, as the power armour's arrival in G18): their
            // prefabs and their meshes and textures load here, not in their first draw (texture streaming read 190 ms for one in a fight).
            var kinds = new System.Collections.Generic.HashSet<string>();
            var prefabs = new System.Collections.Generic.List<GameObject>();
            foreach (GlorifiedBody.Enemy.EnemySpawn spawn in Object.FindObjectsByType<GlorifiedBody.Enemy.EnemySpawn>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (spawn != null && kinds.Add(spawn.kind)) prefabs.Add(Resources.Load<GameObject>(GlorifiedBody.Enemy.EnemySpawn.Folder + spawn.kind));
            // The warm-up set's prefabs too: every enemy and every weapon (a dropped gun draws its own model).
            var set = Resources.Load<GlorifiedBody.Gore.Warmup.WarmupSet>(GlorifiedBody.Gore.Warmup.WarmupSet.RoomsResourcePath);
            if (set != null && set.drawPrefabs != null) prefabs.AddRange(set.drawPrefabs);
            var seen = new System.Collections.Generic.HashSet<GameObject>();
            foreach (GameObject prefab in prefabs)
            {
                if (prefab == null || !seen.Add(prefab)) continue;
                foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (Material m in r.sharedMaterials) Touch(m);
                    if (r is SkinnedMeshRenderer sk) { if (sk.sharedMesh != null && sk.sharedMesh.vertexCount > 0) n++; }
                    else if (r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null && f.sharedMesh.vertexCount > 0) n++;
                }
            }
            // The materials that effects load by path on their first use (the glass crack: 150 ms of texture streaming in a G18 fight;
            // the sprinklers and the fire share Effects/Fx).
            Touch(Resources.Load<Material>(GlorifiedBody.Destruction.GlassPane.CrackMaterialResource));
            foreach (Material m in Resources.LoadAll<Material>("Effects/Fx")) Touch(m);
            // Round 517 (the H7 start: the first aim of a soldier read its click sound from disk, 95 to 131 ms): the shot sounds
            // (ShotEffects, in Resources: a build loads its clips with it) and the heavy reports of SpectacleFx load here.
            Object shotFx = GlorifiedBody.Enemy.ShotEffects.Load();
            n += Resources.LoadAll<AudioClip>("Spectacle/Heavy").Length;
            // Round 518 (the first second of an H7 fight: 110 to 170 ms of reads from disk): the Resources assets of the first hits.
            // The gore prefabs (the gore driver and its profile: the cut limbs, their sprays), the destruction effects (the break
            // sounds of the props) and the textures of the spectacle effects. A build loads what they point at with them.
            var firstHits = new Object[]
            {
                Resources.Load<GameObject>(GlorifiedBody.Gore.GoreBootstrap.ResourcePath),
                Resources.Load<GameObject>("ThatIndividualGore/PF_ThatIndividualGore"),
                Resources.Load<GlorifiedBody.Destruction.DestructionFxSettings>("Destruction/destruction_fx"),
                // Round 523: the first grenade of a fight loaded its model from disk (232 ms at the G18 start).
                Resources.Load<GameObject>(GlorifiedBody.Enemy.EnemyGrenade.ModelHe),
                Resources.Load<GameObject>(GlorifiedBody.Enemy.EnemyGrenade.ModelGas),
            };
            foreach (Texture2D t in Resources.LoadAll<Texture2D>("Spectacle")) if (t.width > 0) n++;
#if UNITY_EDITOR
            // The editor loads an asset at its first use (a player build loads the scene's assets with the scene). So in the editor,
            // every asset that the scene's objects point at, the inactive ones too (a field like a crack material), loads here.
            var roots = new System.Collections.Generic.List<Object>();
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects()) roots.Add(root);
            if (shotFx != null) roots.Add(shotFx);
            foreach (Object o in firstHits) if (o != null) roots.Add(o);
            // The objects kept across loads (the gore driver and the gore manager live there, made from Resources at run time).
            if (current != null) foreach (GameObject root in current.gameObject.scene.GetRootGameObjects()) roots.Add(root);
            foreach (Object o in UnityEditor.EditorUtility.CollectDependencies(roots.ToArray()))
            {
                if (o is Texture t) { if (t.width > 0) n++; }
                else if (o is Mesh mesh) { if (mesh.vertexCount > 0) n++; }
                else if (o is Material m) Touch(m);
                else if (o is AudioClip) n++;
            }
#endif
            foreach (ParticleSystem ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (ps == null) continue;
                ParticleSystem.ShapeModule shape = ps.shape;
                if (shape.mesh != null && shape.mesh.vertexCount > 0) n++;
                if (shape.texture != null && shape.texture.width > 0) n++;
            }
            return n;
        }

        /// <summary>The printable characters of the game fonts at the sizes of the HUD and the menus (a first text cost 9 ms in a fight).</summary>
        private static void WarmFonts()
        {
            foreach (Font f in new[] { MenuStyle.Head, MenuStyle.Body, MenuStyle.Prose, MenuStyle.Names })
            {
                if (f == null || !f.dynamic) continue;
                foreach (int size in FontSizes) f.RequestCharactersInTexture(FontChars, size, FontStyle.Normal);
            }
        }

        private const string FontChars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";
        private static readonly int[] FontSizes = { 18, 22, 26, 30, 36, 44 };

        private void OnDestroy()
        {
            RestoreListeners(); // never leave the scene loader's listeners held
            if (current == this) { current = null; Busy = false; if (Time.timeScale == 0f) Time.timeScale = 1f; }
        }
    }
}
