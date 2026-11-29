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
                    Debug.LogWarning($"[Loading] the practice beach holds the scene loader for {current.loading}: it waits for the READY key " +
                                     "(a test calls PracticeBeach.Continue)");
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
        }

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

        /// <summary>The practice beach shows while the level reads (the menu's CONTINUE and LOAD, round 533).</summary>
        public static bool Practicing { get; private set; }

        /// <summary>
        /// A load of a save with the practice room first (round 533, Bruno: "a quick black beach room where the player can pratice
        /// their powers on dummies"; his picks: CONTINUE and LOAD, a READY prompt, tight invisible walls, dummies that come back):
        /// 1. The beach loads behind this screen (about a second), and the screen fades. She plays there.
        /// 2. The level reads in the background at a low priority, so the beach stays smooth. It does not start yet.
        /// 3. When it is read, the beach shows READY and the key (PracticeBeach). The player leaves when they want.
        /// 4. This screen fades in, and the level starts behind it with the usual preloads (Preloads).
        /// The level's start and the preloads need the main thread, so they cannot run under the beach: only the read hides there.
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

        private IEnumerator RunWithPractice(string sceneName)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            loading = sceneName;
            Show(0f, "THE BEACH");
            yield return null; // the screen shows before the beach loads
            AsyncOperation beach = SceneManager.LoadSceneAsync(GlorifiedBody.Story.PracticeBeach.SceneName);
            while (beach != null && !beach.isDone) yield return null;
            float beachMs = (float)clock.Elapsed.TotalMilliseconds;

            // The beach plays: the game is not busy (its GameplayInitializer starts play), and this screen fades.
            GlorifiedBody.Story.PracticeBeach.Ready = false;
            GlorifiedBody.Story.PracticeBeach.Progress = 0f;
            Practicing = true;
            Busy = false;
            Time.timeScale = 1f;
            // The beach's GameplayInitializer can start in the frame its load ends, before this line: then it left "ready after the
            // load" with the game manager. This starts play in both orders.
            GlorifiedBody.Systems.GameManager.Instance?.OnLoadingDone();
            group.blocksRaycasts = false;
            ThreadPriority priority = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = ThreadPriority.Low; // a short slice of the main thread a frame: the beach first
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            op.allowSceneActivation = false;
            for (float a = 1f; a > 0f; a -= Time.unscaledDeltaTime / Fade)
            {
                group.alpha = a;
                GlorifiedBody.Story.PracticeBeach.Progress = Mathf.Clamp01(op.progress / 0.9f);
                yield return null;
            }
            group.alpha = 0f;
            while (op.progress < 0.9f)
            {
                GlorifiedBody.Story.PracticeBeach.Progress = Mathf.Clamp01(op.progress / 0.9f);
                yield return null;
            }
            float readMs = (float)clock.Elapsed.TotalMilliseconds;
            GlorifiedBody.Story.PracticeBeach.Progress = 1f;
            GlorifiedBody.Story.PracticeBeach.Ready = true;
            while (!GlorifiedBody.Story.PracticeBeach.ContinuePressed) yield return null;
            float practiceMs = (float)clock.Elapsed.TotalMilliseconds - readMs;

            // The player leaves: this screen fades in, then the level starts behind it.
            Practicing = false;
            GlorifiedBody.Story.PracticeBeach.Ready = false;
            Busy = true;
            GlorifiedBody.Systems.GameManager.Instance?.EnterLoading();
            group.blocksRaycasts = true;
            Show(0.5f, "THE LEVEL");
            for (float a = 0f; a < 1f; a += Time.unscaledDeltaTime / Fade)
            {
                group.alpha = a;
                yield return null;
            }
            group.alpha = 1f;
            yield return null;
            var start = System.Diagnostics.Stopwatch.StartNew();
            Application.backgroundLoadingPriority = ThreadPriority.High;
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            levelIn = true;
            Application.backgroundLoadingPriority = priority;
            float levelMs = (float)start.Elapsed.TotalMilliseconds;
            IEnumerator rest = Preloads(sceneName, clock, levelMs, $"practice=1;beach_ms={beachMs:0};read_ms={readMs:0};practice_ms={practiceMs:0};");
            while (rest.MoveNext()) yield return rest.Current;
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
            Application.backgroundLoadingPriority = ThreadPriority.Low; // the intro first: a short slice of the main thread a frame
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            op.allowSceneActivation = false;
            loading = sceneName;
            Show(0f, "THE LEVEL");
            while (introDone != null && !introDone() && !abortNewGame)
            {
                Show(0.5f * Mathf.Clamp01(op.progress / 0.9f), "THE LEVEL");
                yield return null;
            }
            if (abortNewGame)
            {
                // A test stopped the new game in the intro (AbortNewGame). A load that waits to start blocks every other scene load, and
                // Unity cannot cancel it: it starts, and the menu loads over it.
                abortNewGame = false;
                op.allowSceneActivation = true;
                while (!op.isDone) yield return null;
                Application.backgroundLoadingPriority = priority;
                Time.timeScale = 1f;
                Busy = false;
                current = null;
                SceneManager.LoadScene("Main_Menu");
                Destroy(gameObject);
                yield break;
            }
            float introMs = (float)clock.Elapsed.TotalMilliseconds;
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
        private static IEnumerator Tour(System.Action<float> progress, System.Action<int> count)
        {
            GlorifiedBody.Cameras.FixedCameraDirector director = GlorifiedBody.Cameras.FixedCameraDirector.Instance;
            if (director == null) yield break;
            GlorifiedBody.Cameras.FixedCamera[] cams = FindObjectsByType<GlorifiedBody.Cameras.FixedCamera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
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
                if (i % 4 == 3) { progress?.Invoke(i / (float)cams.Length); yield return null; }
            }
            director.Override(null);
            GlorifiedBody.Rooms.RoomTracker.Instance?.Recull();
            RenderTexture.ReleaseTemporary(rt);
            count?.Invoke(n);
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
            const string chars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";
            foreach (Font f in new[] { MenuStyle.Head, MenuStyle.Body, MenuStyle.Prose, MenuStyle.Names })
            {
                if (f == null || !f.dynamic) continue;
                foreach (int size in new[] { 18, 22, 26, 30, 36, 44 }) f.RequestCharactersInTexture(chars, size, FontStyle.Normal);
            }
        }

        private void OnDestroy()
        {
            if (current == this) { current = null; Busy = false; if (Time.timeScale == 0f) Time.timeScale = 1f; }
        }
    }
}
