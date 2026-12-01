using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GlorifiedBody.Systems;

namespace GlorifiedBody.UI
{
    /// <summary>
    /// The main menu (T46, round 173, after Ace Combat 3 Electrosphere): the Memorial background, the red-striped logo,
    /// one row of minimal symbols. START (CONTINUE when a save exists), LOAD, CHALLENGE (round 378), ADVANCED, EXIT. ADVANCED is a second row:
    /// NEW GAME (with a save only), DIFFICULTY, OPTIONS, TUTORIAL, HOW TO PLAY, CREDITS, BACK. The art loads from
    /// Resources/UI/Menu and the fonts from Resources/UI/Fonts (production/ASSET_NAMES.md §6b).
    /// START goes to the demo (Bruno, 2026-10-31). The test rooms (dev only) keep their own column on the right.
    /// Builds its Canvas at run time and tells GameManager that the main menu is ready.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private OptionsMenuUI optionsMenu;
        [SerializeField] private CreditsUI creditsUI;
        [SerializeField] private HowToPlayUI howToPlayUI;
        [SerializeField] private DifficultyMenuUI difficultyMenu;
        [SerializeField] private ChallengeMenuUI challengeMenu; // round 378: the challenge screens

        [SerializeField] private string tutorialScene = "Tutorial"; // the therapy gym demonstration (Bruno, 2026-10-22)
        [SerializeField] private string aiTestScene = "AiTest";     // the FSM soldiers' hall (Bruno, 2026-10-23)
        [SerializeField] private string kitTestScene = "KitTest";       // every system in one room (2026-10-26)
        [SerializeField] private string physicsTestScene = "PhysicsTest"; // the carry and the boxes (2026-11-06)
        public const string BrainTestScene = "BrainTest"; // the brain fight (2026-11-08)
        private const float TestButtonHeight = 32f;

        // The art (T46).
        public const string ArtFolder = "UI/Menu/";
        public const string FontFolder = "UI/Fonts/";
        private const float HeadSqueeze = 0.64f;    // Roboto Condensed 700 at 64 % (round 129)
        private const float ProfileSqueeze = 0.77f; // Arimo 600 at 77 % (round 129)
        private const float RowHeight = 250f;       // the symbol row: 250 px over the bottom, y 830 of 1080 (round 182)
        private const float BackgroundBrightness = 1f; // the B12 frame is already at 80 % with a vignette (round 182)

        private static Font headFont, profileFont, proseFont, namesFont;
        public static Font HeadFont => headFont != null ? headFont : headFont = LoadFont("RobotoCondensed-wght700");
        public static Font ProfileFont => profileFont != null ? profileFont : profileFont = LoadFont("Arimo-wght600");
        /// <summary>The body of round 129: EB Garamond 450, for prose (logs, notes, subtitles, the guide pages).</summary>
        public static Font ProseFont => proseFont != null ? proseFont : proseFont = LoadFont("EBGaramond-wght450");
        /// <summary>The names of round 129: Archivo Narrow 450, as published (the credits).</summary>
        public static Font NamesFont => namesFont != null ? namesFont : namesFont = LoadFont("ArchivoNarrow-wght450");

        private static Font LoadFont(string name)
        {
            Font f = Resources.Load<Font>(FontFolder + name);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private Canvas canvas;
        private GameObject menuPanel;
        private GameObject advancedPanel;
        private GameObject testColumn;
        private Text stripLeft;
        private bool advancedOpen;
        private bool hasSave;
        private string saveSpot = "";
        private bool isBuilt = false;

        private Button defaultBtn;
        private Button startBtn;
        private Button advancedBtn;
        private Button advancedDefaultBtn;
        private Button modifiersBtn;
        private Button optionsBtn, howToBtn, creditsBtn;
        private Button challengeBtn;
        private Button firstTestBtn;
        private EventSystem eventSystem;

        private Text modifiersLabel;

        // The new-game intro (round 174).
        private RawImage backgroundPicture;
        private RectTransform logoRect;
        private RectTransform stripesRect;
        private RawImage stripesImage;
        private CanvasGroup stripGroup;
        private Image curtain;
        private bool introRunning;
        private float introTime;
        /// <summary>The new-game intro (round 532): the background fades, the streaks come out of the logo, then the black.</summary>
        public const float IntroSeconds = 4.3f;
        private const float MaxIntroStep = 0.05f;
        private const float BackgroundFadeEnd = 1.0f, StreakStart = 1.0f, CurtainStart = 3.6f, CurtainSeconds = 0.6f;
        private readonly List<(RectTransform rect, RawImage image, float delay, float grow, float height, float alpha)> streaks =
            new List<(RectTransform, RawImage, float, float, float, float)>();
        private float streakTop; // the top of the screen over the logo's middle, in the root's units
        private const float LogoMiddle = 0.56f; // the logo's place in the intro, from the top of the screen (a little under the middle)

        /// <summary>The new-game intro plays (tests).</summary>
        public bool IntroRunning => introRunning;

        /// <summary>The ADVANCED row is open (tests).</summary>
        public bool AdvancedOpen => advancedOpen;

        void Start()
        {
            EnsureDifficultyManagerExists();
            EnsureSubMenusExist();
            BuildUI();

            // Notify GameManager
            if (GameManager.Instance != null)
                GameManager.Instance.OnMainMenuReady();

            // Bot runs only: save one shot of the menu (overlay canvases miss camera shots).
            if (OverlayShot.Enabled)
                StartCoroutine(OverlayShot.Capture(canvas, "main_menu_ui.png", 0.4f));

            // The "intro" bot (tools/unity.sh play Main_Menu Main_Menu intro 120): START after the menu shot, the intro,
            // its checks (RunIntroBot); no level loads.
            if (IntroBot) StartCoroutine(RunIntroBot());
            // The "newgame" bot (round 532): START for real, the load behind the intro and the opening, timed (NewGameBot).
            if (GlorifiedBody.Automation.NewGameBot.Wanted) GlorifiedBody.Automation.NewGameBot.Begin(() => PlayNewGameIntro(Act1Scene));
            // The "beachload" bot (round 558): ACT 1: DINING HALL, the load under the practice beach, timed (BeachLoadBot).
            if (GlorifiedBody.Automation.BeachLoadBot.Wanted) GlorifiedBody.Automation.BeachLoadBot.Begin(OnDiningHallClicked);
            // Quit from a challenge run comes back to the challenge screens (round 378, PROPOSED).
            if (GlorifiedBody.Story.ChallengeMode.ReturnToMenu)
            {
                GlorifiedBody.Story.ChallengeMode.ReturnToMenu = false;
                OpenChallenge();
            }
            // The "menu" bot (tools/unity.sh play Main_Menu Main_Menu menu 120): shots of the ADVANCED row and of the
            // START prompt, then its checks (RunMenuBot); no level loads.
            if (MenuBot) StartCoroutine(RunMenuBot());
        }

        private void EnsureDifficultyManagerExists()
        {
            if (DifficultyManager.Instance == null)
            {
                // DifficultyManager may live on the [GameManagers] object or needs its own
                var managers = FindFirstObjectByType<GameManager>();
                if (managers != null)
                {
                    managers.gameObject.AddComponent<DifficultyManager>();
                }
                else
                {
                    var obj = new GameObject("[DifficultyManager]");
                    obj.AddComponent<DifficultyManager>();
                }
            }
        }

        private void EnsureSubMenusExist()
        {
            // Runtime-assembled main menu objects have no serialized refs; resolve or create siblings.
            if (optionsMenu == null)
            {
                optionsMenu = GetComponent<OptionsMenuUI>();
                if (optionsMenu == null) optionsMenu = gameObject.AddComponent<OptionsMenuUI>();
            }

            if (creditsUI == null)
            {
                creditsUI = GetComponent<CreditsUI>();
                if (creditsUI == null) creditsUI = gameObject.AddComponent<CreditsUI>();
            }

            if (howToPlayUI == null)
            {
                howToPlayUI = GetComponent<HowToPlayUI>();
                if (howToPlayUI == null) howToPlayUI = gameObject.AddComponent<HowToPlayUI>();
            }

            if (difficultyMenu == null)
            {
                difficultyMenu = GetComponent<DifficultyMenuUI>();
                if (difficultyMenu == null) difficultyMenu = gameObject.AddComponent<DifficultyMenuUI>();
            }

            if (challengeMenu == null)
            {
                challengeMenu = GetComponent<ChallengeMenuUI>();
                if (challengeMenu == null) challengeMenu = gameObject.AddComponent<ChallengeMenuUI>();
            }
        }

        void Update()
        {
            if (menuPanel == null || introRunning) return;

            bool subMenu = (optionsMenu != null && optionsMenu.IsVisible)
                        || (creditsUI != null && creditsUI.IsVisible)
                        || (howToPlayUI != null && howToPlayUI.IsVisible)
                        || (difficultyMenu != null && difficultyMenu.IsVisible)
                        || (challengeMenu != null && challengeMenu.IsVisible);
            bool prompt = tutorialPrompt != null && tutorialPrompt.activeSelf;
            bool showMain = !subMenu && !prompt && !advancedOpen;
            bool showAdvanced = !subMenu && !prompt && advancedOpen;
            if (menuPanel.activeSelf != showMain || advancedPanel.activeSelf != showAdvanced)
            {
                menuPanel.SetActive(showMain);
                advancedPanel.SetActive(showAdvanced);
                if (showMain || showAdvanced)
                {
                    RefreshDifficultyPanel();
                    SelectDefaultButton();
                }
            }
            stripLeft.text = advancedOpen ? "ADVANCED" : (hasSave ? $"SAVE DATA  {saveSpot}".TrimEnd() : "NO SAVE DATA");

            // Escape on the ADVANCED row goes back to the main row.
            if (showAdvanced && Input.GetKeyDown(KeyCode.Escape)) OnBackClicked();

            // A click on empty space drops the selection: put it back, so the keys keep working.
            if ((showMain || showAdvanced) && eventSystem != null && eventSystem.currentSelectedGameObject == null)
                SelectDefaultButton();
        }

        private void SelectDefaultButton()
        {
            if (eventSystem == null)
                eventSystem = FindFirstObjectByType<EventSystem>();
            Button target = advancedOpen ? advancedDefaultBtn : defaultBtn;
            if (eventSystem != null && target != null)
                eventSystem.SetSelectedGameObject(target.gameObject);
        }

        private void Select(Button b)
        {
            if (eventSystem == null) eventSystem = FindFirstObjectByType<EventSystem>();
            if (eventSystem != null && b != null) eventSystem.SetSelectedGameObject(b.gameObject);
        }

        private void OnAdvancedClicked()
        {
            advancedOpen = true;
            menuPanel.SetActive(false);
            advancedPanel.SetActive(true);
            RefreshDifficultyPanel();
            Select(advancedDefaultBtn);
        }

        private void OnBackClicked()
        {
            advancedOpen = false;
            advancedPanel.SetActive(false);
            menuPanel.SetActive(true);
            Select(advancedBtn);
        }

        // ── Button Callbacks ─────────────────────────────────────────────

        private void OnContinueClicked()
        {
            int slot = GlorifiedBody.Saving.SaveSystem.Newest();
            if (slot >= 0) GlorifiedBody.Saving.SaveSystem.Load(slot, practice: true); // round 533: the practice beach first
        }

        private void OnLoadClicked() => SaveMenuUI.OpenLoad();

        private void OnTutorialClicked()
        {
            TutorialRecord.StartGameAfter = false; // from the menu: the end screen of the tutorial, as before
            GameManager.Instance?.LoadLevel(tutorialScene);
        }

        /// <summary>
        /// A test room loads with the practice beach first (Bruno, 2026-11-30, round 553: "yes, add it to there"), as CONTINUE and
        /// LOAD do (round 533). START, ACT 1: WALK and ACT 1: PUZZLES keep the new-game intro ("black beach to the start in fact
        /// makes no sense").
        /// </summary>
        private static void LoadTestRoom(string scene) => GameManager.Instance?.LoadLevelWithPractice(scene);

        private void OnAiTestClicked() => LoadTestRoom(aiTestScene);

        private void OnKitTestClicked() => LoadTestRoom(kitTestScene);
        private void OnPhysicsTestClicked() => LoadTestRoom(physicsTestScene);
        private void OnBrainTestClicked() => LoadTestRoom(BrainTestScene);
        /// <summary>mk_sargon, the controlled short (round 324: "test it in an isolated room"). Not on the demo route.</summary>
        public const string SargonTestScene = "SargonTest";
        private void OnSargonTestClicked() => LoadTestRoom(SargonTestScene);
        /// <summary>mk_estate, the drain of the dead (round 334: "an isolated room to test it, same as sargon").</summary>
        public const string EstateTestScene = "EstateTest";
        private void OnEstateTestClicked() => LoadTestRoom(EstateTestScene);
        /// <summary>The Guard laser stream and its deflect (2026-11-26, LaserTestSetup). Not on the demo route.</summary>
        public const string LaserTestScene = "LaserTest";
        private void OnLaserTestClicked() => LoadTestRoom(LaserTestScene);
        private void OnTrainingClicked() => LoadTestRoom(TrainingScene);
        /// <summary>The training room (GameManager.gameplaySceneName).</summary>
        public const string TrainingScene = "TrainingRoom";
        // Inside the glass doors from G2, the hall in front of her (the point of DiningHallTests).
        /// <summary>
        /// START, SKIP TUTORIAL and the tutorial's end: the real level, act 1 (Scenes/Act1/Act1.unity, round 276; Bruno, 2026-11-21:
        /// "make START load Act1 and retire the Demo scene"). It starts in the frame of H1.
        /// </summary>
        public const string Act1Scene = "Act1";

        /// <summary>The walk mode of the slice (GlorifiedBody.Story.Act1WalkMode, round 280).</summary>
        private void OnAct1WalkClicked()
        {
            GlorifiedBody.Story.Act1WalkMode.Requested = true;
            PlayNewGameIntro(Act1Scene);
        }

        /// <summary>The puzzle mode of act 1 (GlorifiedBody.Story.Act1PuzzleMode, round 400): no enemies, the doors locked.</summary>
        private void OnAct1PuzzlesClicked()
        {
            GlorifiedBody.Story.Act1PuzzleMode.Requested = true;
            PlayNewGameIntro(Act1Scene);
        }

        private void OnDiningHallClicked() => GlorifiedBody.DebugTools.DevRoomStart.Begin("G18", new Vector3(36.3f, 0f, 3f), 90f);

        /// <summary>
        /// START (Bruno, 2026-11-16: "add a prompt when starting the game: play tutorial first (Recommended) yes/no"): until the
        /// player finished the tutorial once (TutorialRecord), START asks first. YES plays the tutorial, and the game starts at
        /// its end. NO starts the game, and the next START asks again. Batch runs do not ask (the START test).
        /// </summary>
        private void OnStartClicked()
        {
            if (!TutorialRecord.Done && !Application.isBatchMode)
            {
                ShowTutorialPrompt();
                return;
            }
            PlayNewGameIntro(Act1Scene);
        }

        private GameObject tutorialPrompt;

        private void ShowTutorialPrompt()
        {
            if (tutorialPrompt == null) BuildTutorialPrompt();
            HideRows();
            tutorialPrompt.SetActive(true);
            Button yes = tutorialPrompt.GetComponentInChildren<Button>();
            if (eventSystem != null && yes != null) eventSystem.SetSelectedGameObject(yes.gameObject);
        }

        private void BuildTutorialPrompt()
        {
            // A compact AC3 dialog (T46, 2026-11-17): the orange plate, the stripes, the framed body with the question.
            // It sits under the logo, over the place of the symbol rows (they hide while it shows).
            tutorialPrompt = CreateUIElement("TutorialPrompt", menuPanel.transform.parent);
            var rect = tutorialPrompt.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -440f);
            rect.sizeDelta = new Vector2(980f, 500f);
            MenuStyle.MenuFrame dialog = MenuStyle.Dialog(tutorialPrompt.transform, "NEW GAME", "THE TUTORIAL  /  THE DEMO", rect.sizeDelta);
            MenuStyle.Fill(dialog.Root, 0f);

            var layout = dialog.Content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            Text ask = CreateLabel(dialog.Content, "Play the tutorial first?", 40, TextAnchor.MiddleCenter, 52);
            ask.color = MenuSymbol.OffWhite;
            ask.rectTransform.sizeDelta = new Vector2(900f, ask.rectTransform.sizeDelta.y);
            Text why = CreateLabel(dialog.Content, "It teaches the powers, the lock and the dodge in a safe room. The game starts after it.", 22, TextAnchor.MiddleCenter, 34, FontStyle.Normal, MenuSymbol.Silver);
            why.font = ProfileFont;
            why.rectTransform.sizeDelta = new Vector2(900f, why.rectTransform.sizeDelta.y);
            Button yes = CreateButton(dialog.Content, "YES (RECOMMENDED)", 560, OnTutorialFirst, 60, 30,
                MenuStyle.OrangeDeep, MenuSymbol.Orange, MenuSymbol.OffWhite);
            Button no = CreateButton(dialog.Content, "NO, START THE GAME", 460, OnSkipTutorial, 48);
            Button back = CreateButton(dialog.Content, "BACK", 460, OnTutorialPromptBack, 48);
            foreach (Button b in new[] { yes, no, back })
            {
                var img = (Image)b.targetGraphic;
                img.sprite = MenuStyle.RoundFill; // the small rounded corners of the AC3 buttons
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2.5f;
            }
            MenuStyle.Style(no);
            MenuStyle.Style(back);
            SetVerticalNav(yes, back, no);
            SetVerticalNav(no, yes, back);
            SetVerticalNav(back, no, yes);
            tutorialPrompt.SetActive(false);
        }

        private void OnTutorialFirst()
        {
            TutorialRecord.StartGameAfter = true;
            PlayNewGameIntro(tutorialScene); // a new game that starts with the tutorial
        }

        private void OnSkipTutorial() => PlayNewGameIntro(Act1Scene);

        private void OnTutorialPromptBack()
        {
            tutorialPrompt.SetActive(false);
            if (advancedOpen) advancedPanel.SetActive(true); else menuPanel.SetActive(true);
            Select(startBtn);
        }

        private void HideRows()
        {
            menuPanel.SetActive(false);
            advancedPanel.SetActive(false);
        }

        /// <summary>A sub-menu closed: show the row that opened it, with the focus on its button.</summary>
        private void ShowRow(Button focus)
        {
            menuPanel.SetActive(!advancedOpen);
            advancedPanel.SetActive(advancedOpen);
            RefreshDifficultyPanel();
            Select(focus);
        }

        /// <summary>
        /// CHALLENGE (Bruno, round 378: "look into creating challenge maps: re3's mercenaries mode"): the map, the outfit and the
        /// loadout screens, then START (ChallengeMenuUI, GlorifiedBody.Story.ChallengeMode).
        /// </summary>
        public void OpenChallenge()
        {
            if (challengeMenu == null) return;
            HideRows();
            challengeMenu.Show(() => ShowRow(challengeBtn));
        }

        /// <summary>The challenge screens (tests and the bot).</summary>
        public ChallengeMenuUI ChallengeMenu => challengeMenu;

        private void OnModifiersClicked()
        {
            if (difficultyMenu == null) return;
            HideRows();
            difficultyMenu.Show(() => ShowRow(modifiersBtn));
        }

        private void OnOptionsClicked()
        {
            if (optionsMenu == null) return;
            HideRows();
            optionsMenu.Show(() => ShowRow(optionsBtn));
        }

        private void OnHowToPlayClicked()
        {
            if (howToPlayUI == null) return;
            HideRows();
            howToPlayUI.Show(() => ShowRow(howToBtn));
        }

        private void OnCreditsClicked()
        {
            if (creditsUI == null) return;
            HideRows();
            creditsUI.Show(() => ShowRow(creditsBtn));
        }

        private void OnQuitClicked()
        {
            GameManager.Instance?.QuitGame();
        }

        /// <summary>The DIFFICULTY button names the active preset, or CUSTOM and its total.</summary>
        private void RefreshDifficultyPanel()
        {
            if (DifficultyManager.Instance == null || modifiersLabel == null) return;
            modifiersLabel.text = $"DIFFICULTY  {DifficultyManager.Instance.Label}";
        }

        // ── UI Construction ────────────────────────────────────────────

        private void BuildUI()
        {
            if (isBuilt) return;

            int newest = GlorifiedBody.Saving.SaveSystem.Newest();
            hasSave = newest >= 0;
            if (hasSave)
            {
                var data = GlorifiedBody.Saving.SaveSystem.Read(newest);
                // The date and the play time, as the load screen shows them (the spot is an internal id).
                if (data != null)
                {
                    int t = Mathf.FloorToInt(data.playSeconds);
                    saveSpot = $"{data.savedAt}   {t / 3600}:{t / 60 % 60:00}:{t % 60:00}";
                }
            }

            // Canvas
            GameObject canvasObj = new GameObject("MainMenuCanvas");
            canvasObj.transform.SetParent(transform);
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            // Ensure an EventSystem exists for UI interaction
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var esObj = new GameObject("EventSystem");
                esObj.AddComponent<EventSystem>();
                esObj.AddComponent<StandaloneInputModule>();
            }

            // The background: T46 A_memorial_2, a stand-in until the render of the final hospital model (round 173), a little darker, so the symbols read. It covers the screen
            // at any aspect (the picture is 16:9; a wider screen crops the top and the bottom).
            GameObject bg = CreateUIElement("Background", canvasObj.transform);
            StretchFill(bg.GetComponent<RectTransform>());
            var bgFill = bg.AddComponent<Image>();
            bgFill.color = Color.black;
            Texture2D bgTex = Resources.Load<Texture2D>(ArtFolder + "UI_menu_background");
            if (bgTex != null)
            {
                GameObject pic = CreateUIElement("Picture", bg.transform);
                StretchFill(pic.GetComponent<RectTransform>());
                var raw = pic.AddComponent<RawImage>();
                backgroundPicture = raw;
                raw.texture = bgTex;
                raw.raycastTarget = false;
                raw.color = new Color(BackgroundBrightness, BackgroundBrightness, BackgroundBrightness, 1f);
                var fit = pic.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = (float)bgTex.width / bgTex.height;
            }

            // The stripe field of the new-game intro (round 174): hidden until START, behind the logo, on the canvas root
            // (the whole screen; the safe area root can be smaller).
            Texture2D stripesTex = Resources.Load<Texture2D>(ArtFolder + "UI_menu_stripes");
            GameObject stripes = CreateUIElement("Stripes", canvasObj.transform);
            stripesRect = stripes.GetComponent<RectTransform>();
            stripesRect.anchorMin = stripesRect.anchorMax = new Vector2(0.5f, 0.5f);
            stripesRect.pivot = new Vector2(0.5f, 0.5f);
            stripesImage = stripes.AddComponent<RawImage>();
            stripesImage.texture = stripesTex;
            stripesImage.raycastTarget = false;
            stripesImage.enabled = false;

            Transform safeAreaRoot = RuntimeUIRootUtility.CreateSafeAreaRoot(canvasObj.transform);

            // The logo: the round 16 menu logo as is, black letters on the red stripes (round 174). It stays on both rows.
            Texture2D logoTex = Resources.Load<Texture2D>(ArtFolder + "UI_menu_logo");
            GameObject logo = CreateUIElement("Logo", safeAreaRoot);
            logoRect = logo.GetComponent<RectTransform>();
            logoRect.anchorMin = logoRect.anchorMax = new Vector2(0.5f, 1f);
            logoRect.pivot = new Vector2(0.5f, 0.5f);
            logoRect.anchoredPosition = new Vector2(0f, -260f);
            if (logoTex != null)
            {
                var raw = logo.AddComponent<RawImage>();
                raw.texture = logoTex;
                raw.raycastTarget = false;
                logoRect.sizeDelta = new Vector2(980f, 980f * logoTex.height / logoTex.width);
            }
            else
            {
                logoRect.sizeDelta = new Vector2(980f, 150f);
                Text t = CreateLabel(logo.transform, "GLORIFIED", 120, TextAnchor.MiddleCenter, 150, FontStyle.Bold);
                StretchFill(t.rectTransform);
            }

            // The bottom strip, after the reference: one thin rule, the save state in green, the name in silver.
            GameObject strip = CreateUIElement("Strip", safeAreaRoot);
            StretchFill(strip.GetComponent<RectTransform>());
            stripGroup = strip.AddComponent<CanvasGroup>();
            stripGroup.blocksRaycasts = false;
            GameObject rule = CreateUIElement("StripRule", strip.transform);
            var ruleRect = rule.GetComponent<RectTransform>();
            ruleRect.anchorMin = new Vector2(0f, 0f);
            ruleRect.anchorMax = new Vector2(1f, 0f);
            ruleRect.offsetMin = new Vector2(120f, 79f);
            ruleRect.offsetMax = new Vector2(-120f, 81f);
            var ruleImg = rule.AddComponent<Image>();
            Color ruleColor = MenuSymbol.Silver; ruleColor.a = 0.47f;
            ruleImg.color = ruleColor;
            ruleImg.raycastTarget = false;
            stripLeft = CreateSmallPrint(strip.transform, "StripLeft", "", MenuSymbol.Green, 0f);
            CreateSmallPrint(strip.transform, "StripRight", "GLORIFIED  DEMO " + Application.version, MenuSymbol.Silver, 1f);

            // ── The main row ──
            menuPanel = CreateUIElement("MenuPanel", safeAreaRoot);
            StretchFill(menuPanel.GetComponent<RectTransform>());
            var main = new List<Button>();
            // START, or CONTINUE when a save exists (round 173): CONTINUE takes the newest file.
            startBtn = hasSave
                ? CreateSymbol(menuPanel.transform, "CONTINUE", "continue", OnContinueClicked)
                : CreateSymbol(menuPanel.transform, "START", "start", OnStartClicked);
            main.Add(startBtn);
            main.Add(CreateSymbol(menuPanel.transform, "LOAD", "load", OnLoadClicked));
            // Round 378: the timed combat mode, after LOAD (PROPOSED: the name CHALLENGE and its place on the row).
            challengeBtn = CreateSymbol(menuPanel.transform, "CHALLENGE", "challenge", OpenChallenge);
            main.Add(challengeBtn);
            advancedBtn = CreateSymbol(menuPanel.transform, "ADVANCED", "advanced", OnAdvancedClicked);
            main.Add(advancedBtn);
            Button exitBtn = CreateSymbol(menuPanel.transform, "EXIT", "exit", OnQuitClicked);
            main.Add(exitBtn);
            // The web build: a page cannot quit (Application.Quit does nothing in a browser).
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                exitBtn.gameObject.SetActive(false);
                main.Remove(exitBtn);
            }
            LayRow(main, 220f);

            // ── The ADVANCED row ──
            advancedPanel = CreateUIElement("AdvancedPanel", safeAreaRoot);
            StretchFill(advancedPanel.GetComponent<RectTransform>());
            var adv = new List<Button>();
            // With a save, CONTINUE has the place of START, so a new game starts here.
            if (hasSave) adv.Add(CreateSymbol(advancedPanel.transform, "NEW GAME", "start", OnStartClicked));
            modifiersBtn = CreateSymbol(advancedPanel.transform, "DIFFICULTY", "difficulty", OnModifiersClicked);
            modifiersLabel = modifiersBtn.GetComponentInChildren<Text>();
            adv.Add(modifiersBtn);
            optionsBtn = CreateSymbol(advancedPanel.transform, "OPTIONS", "options", OnOptionsClicked);
            adv.Add(optionsBtn);
            adv.Add(CreateSymbol(advancedPanel.transform, "TUTORIAL", "tutorial", OnTutorialClicked));
            howToBtn = CreateSymbol(advancedPanel.transform, "HOW TO PLAY", "howtoplay", OnHowToPlayClicked);
            adv.Add(howToBtn);
            creditsBtn = CreateSymbol(advancedPanel.transform, "CREDITS", "credits", OnCreditsClicked);
            adv.Add(creditsBtn);
            adv.Add(CreateSymbol(advancedPanel.transform, "BACK", "back", OnBackClicked));
            LayRow(adv, hasSave ? 200f : 220f);
            advancedDefaultBtn = modifiersBtn;
            advancedPanel.SetActive(false);

            // ── The test rooms (right, dev only, rank 16) ──
            testColumn = CreateUIElement("TestColumn", menuPanel.transform);
            testColumn.SetActive(GameBuild.Dev);
            var testsRect = testColumn.GetComponent<RectTransform>();
            testsRect.anchorMin = testsRect.anchorMax = new Vector2(0.9f, 0.71f);
            testsRect.pivot = new Vector2(0.5f, 1f);
            testsRect.sizeDelta = new Vector2(300f, 0f);
            var testsLayout = testColumn.AddComponent<VerticalLayoutGroup>();
            testsLayout.spacing = 5;
            testsLayout.childAlignment = TextAnchor.UpperCenter;
            testsLayout.childControlWidth = false;
            testsLayout.childControlHeight = true;
            testsLayout.childForceExpandWidth = false;
            testsLayout.childForceExpandHeight = false;
            testColumn.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Text testsHeader = CreateLabel(testColumn.transform, "TEST ROOMS", 22, TextAnchor.MiddleCenter, 36, FontStyle.Normal, MenuSymbol.Silver);
            testsHeader.rectTransform.sizeDelta = new Vector2(280f, testsHeader.rectTransform.sizeDelta.y);
            var tests = new List<Button>();
            // The training room is dev only (Bruno, 2026-11-02: "remove the training room, or set it to dev only").
            tests.Add(CreateButton(testColumn.transform, "TRAINING ROOM", 280, OnTrainingClicked, TestButtonHeight, 20));
            // The level from the Dining Hall (Bruno, 2026-11-15: "get the player dragged to the dining hall"; in Act1 since 2026-11-21).
            tests.Add(CreateButton(testColumn.transform, "ACT 1: DINING HALL", 280, OnDiningHallClicked, TestButtonHeight, 20));
            // Bruno, 2026-11-16: "remove all redundant debug rooms: keep only the current useful ones for us".
            // ACT 1: THE SLICE is gone (2026-11-21): START loads the act 1 level now.
            // Bruno, round 280: "a walkmode for me to review": no figures, every door open, no scripts, the tube out.
            tests.Add(CreateButton(testColumn.transform, "ACT 1: WALK", 280, OnAct1WalkClicked, TestButtonHeight, 20));
            // Bruno, round 400: "a version of act 1 with no enemies but doors locked to test the puzzles".
            tests.Add(CreateButton(testColumn.transform, "ACT 1: PUZZLES", 280, OnAct1PuzzlesClicked, TestButtonHeight, 20));
            tests.Add(CreateButton(testColumn.transform, "AI TEST", 280, OnAiTestClicked, TestButtonHeight, 20));
            tests.Add(CreateButton(testColumn.transform, "KIT TEST", 280, OnKitTestClicked, TestButtonHeight, 20));
            tests.Add(CreateButton(testColumn.transform, "BRAIN TEST", 280, OnBrainTestClicked, TestButtonHeight, 20));
            tests.Add(CreateButton(testColumn.transform, "PHYSICS TEST", 280, OnPhysicsTestClicked, TestButtonHeight, 20));
            tests.Add(CreateButton(testColumn.transform, "SARGON TEST", 280, OnSargonTestClicked, TestButtonHeight, 20));
            tests.Add(CreateButton(testColumn.transform, "ESTATE TEST", 280, OnEstateTestClicked, TestButtonHeight, 20));
            tests.Add(CreateButton(testColumn.transform, "LASER TEST", 280, OnLaserTestClicked, TestButtonHeight, 20));

            // ── The keys: left and right along a row (it wraps), down from the main row into the test rooms ──
            firstTestBtn = GameBuild.Dev ? tests[0] : null;
            WireRow(main, firstTestBtn);
            WireRow(adv, null);
            if (GameBuild.Dev)
                for (int i = 0; i < tests.Count; i++)
                    SetVerticalNav(tests[i], i > 0 ? tests[i - 1] : startBtn, i < tests.Count - 1 ? tests[i + 1] : null);

            defaultBtn = startBtn;
            SelectDefaultButton();
            RefreshDifficultyPanel();

            // The last black of the intro: over everything, clear until the end of the intro.
            GameObject cur = CreateUIElement("Curtain", canvasObj.transform);
            StretchFill(cur.GetComponent<RectTransform>());
            curtain = cur.AddComponent<Image>();
            curtain.color = new Color(0f, 0f, 0f, 0f);
            curtain.raycastTarget = false;

            isBuilt = true;
        }

        /// <summary>
        /// The new-game intro (round 174: only on a new game, not in continue nor load), after the opening titles of Total Recall
        /// (1990). Round 532 (Bruno: "the bg fades to black, then an animation of the stripes come out of the logo, then it fades
        /// to black to start"): the symbols and the strip fade out, the background fades to black around the logo, red streaks rise
        /// out of the logo (BuildStreaks), then the black closes over all. The level loads behind it from START.
        /// </summary>
        private static bool IntroBot => OverlayShot.Enabled && string.Equals(GlorifiedBody.Automation.BotArgs.Bot, "intro", System.StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The "intro" bot: START, the intro to its end, then three checks into playthrough.json: the tallest streaks reach the
        /// top of the screen, the background is black, no level loaded. No shots: a camera-mode render of the intro crashes the
        /// batch editor (exit 139: five runs in T46, two in round 529, also with the canvas in camera mode before START).
        /// </summary>
        private System.Collections.IEnumerator RunIntroBot()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            PlayNewGameIntro(Act1Scene);
            yield return null;
            while (introRunning) yield return null;
            float highest = 0f;
            foreach (var s in streaks) if (s.rect != null && s.rect.pivot.y < 0.5f) highest = Mathf.Max(highest, s.rect.sizeDelta.y);
            bool covers = streaks.Count > 0 && highest >= streakTop * 0.95f; // the tallest streaks reach the top of the screen
            bool black = backgroundPicture == null || backgroundPicture.color.r < 0.01f;
            bool stayed = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Main_Menu";
            string Step(string name, bool ok, string detail) =>
                $"{{\"name\": \"{name}\", \"ok\": {(ok ? "true" : "false")}, \"t\": {introTime.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}, \"detail\": \"{detail}\"}}";
            string json = "{\n  \"bot\": \"intro\",\n  \"pass\": " + (covers && black && stayed ? "true" : "false") + ",\n  \"steps\": [\n    "
                + Step("streaks_reach_top", covers, $"{streaks.Count} streaks, tallest {highest:0} of {streakTop:0}") + ",\n    "
                + Step("background_black", black, $"brightness {(backgroundPicture != null ? backgroundPicture.color.r : 0f):0.000}") + ",\n    "
                + Step("no_level_in_bot", stayed, "") + "\n  ]\n}\n";
            System.IO.File.WriteAllText(System.IO.Path.Combine(GlorifiedBody.Automation.BotArgs.RunDir, "playthrough.json"), json);
            Debug.Log("[IntroBot] finished");
        }

        private static bool MenuBot => OverlayShot.Enabled && string.Equals(GlorifiedBody.Automation.BotArgs.Bot, "menu", System.StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The "menu" bot (T46): the ADVANCED row (main_menu_advanced.png), back to the main row, the START prompt
        /// (main_menu_tutorial_prompt.png), back again, then each credits page (built, not shot). Four checks into playthrough.json. Plain overlay shots: only a
        /// render of the growing intro stripes crashed the batch editor.
        /// </summary>
        private System.Collections.IEnumerator RunMenuBot()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            OnAdvancedClicked();
            yield return OverlayShot.Capture(canvas, "main_menu_advanced.png", 0.4f);
            bool advanced = advancedOpen && advancedPanel.activeSelf && !menuPanel.activeSelf;
            OnBackClicked();
            yield return new WaitForSecondsRealtime(0.3f);
            ShowTutorialPrompt();
            yield return OverlayShot.Capture(canvas, "main_menu_tutorial_prompt.png", 0.4f);
            bool prompt = tutorialPrompt != null && tutorialPrompt.activeSelf && !menuPanel.activeSelf;
            OnTutorialPromptBack();
            yield return new WaitForSecondsRealtime(0.3f);
            bool back = menuPanel.activeSelf && !advancedOpen && !tutorialPrompt.activeSelf;
            // The credits pages (2026-11-17): one shot a page.
            bool credits = creditsUI != null;
            if (credits)
            {
                creditsUI.Show();
                for (int i = 0; i < creditsUI.PageCount; i++)
                {
                    creditsUI.ShowPage(i);
                    // No overlay shot here: OverlayShot on the credits canvas crashed the batch editor every run
                    // (2026-11-17), while the screen itself draws fine. Editor/Props/CreditsShots makes the shots.
                    yield return new WaitForSecondsRealtime(0.3f);
                    credits &= creditsUI.Page == i && creditsUI.PageText.Length > 0;
                }
                creditsUI.Hide();
            }
            string Step(string name, bool ok) => $"{{\"name\": \"{name}\", \"ok\": {(ok ? "true" : "false")}, \"detail\": \"\"}}";
            string json = "{\n  \"bot\": \"menu\",\n  \"pass\": " + (advanced && prompt && back && credits ? "true" : "false") + ",\n  \"steps\": [\n    "
                + Step("advanced_row", advanced) + ",\n    " + Step("start_prompt", prompt) + ",\n    " + Step("back_to_main_row", back)
                + ",\n    " + Step("credits_pages", credits) + "\n  ]\n}\n";
            System.IO.File.WriteAllText(System.IO.Path.Combine(GlorifiedBody.Automation.BotArgs.RunDir, "playthrough.json"), json);
            Debug.Log("[MenuBot] finished");
        }

        private void PlayNewGameIntro(string scene)
        {
            if (introRunning) return;
            // A new game clears the checkpoint slot, so a death never restarts into another playthrough (CANON, round 319).
            GlorifiedBody.Saving.SaveSystem.NewGame();
            StartCoroutine(NewGameIntro(scene));
        }

        /// <summary>The cutscene that opens this new game over its load (LoadingScreen.LoadNewGame); none for the tutorial and the walk mode.</summary>
        private static GlorifiedBody.Story.CutsceneAsset Opening(string scene)
        {
            if (scene != Act1Scene || GlorifiedBody.Story.Act1WalkMode.Requested) return null;
            return Resources.Load<GlorifiedBody.Story.CutsceneAsset>(OpeningResource);
        }

        /// <summary>The opening of act 1: the title card, then the wake (the H1 beat plays the same cutscene).</summary>
        public const string OpeningResource = "Cutscenes/cutscene_01_the_wake";

        private System.Collections.IEnumerator NewGameIntro(string scene)
        {
            introRunning = true;
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            if (raycaster != null) raycaster.enabled = false;
            if (eventSystem != null) eventSystem.SetSelectedGameObject(null);

            var rows = new List<CanvasGroup>();
            foreach (GameObject g in new[] { menuPanel, advancedPanel, tutorialPrompt })
            {
                if (g == null || !g.activeSelf) continue;
                CanvasGroup cg = g.GetComponent<CanvasGroup>();
                if (cg == null) cg = g.AddComponent<CanvasGroup>();
                cg.interactable = false;
                rows.Add(cg);
            }

            // Round 532: the level loads from now, behind the intro and the opening (LoadingScreen.LoadNewGame).
            bool introOver = false;
            if (!IntroBot) GameManager.Instance?.LoadNewGame(scene, Opening(scene), () => introOver);

            // The logo glides to the middle of the screen while the background fades, so the streaks have room to rise (after the
            // reference: the letters low, the light over them).
            Vector2 logoFrom = logoRect.anchoredPosition;
            Vector2 logoTo = new Vector2(logoFrom.x, -((RectTransform)logoRect.parent).rect.height * LogoMiddle);
            bool built = false;
            float t = 0f;
            while (t < IntroSeconds)
            {
                // Round 553: the START frame took 1.1 s (the new game's setup), and the intro began 1.1 s in, half its fade gone.
                // A step of at most 50 ms a frame: a long frame pauses the intro, it never skips a part of it.
                t += Mathf.Min(Time.unscaledDeltaTime, MaxIntroStep);
                introTime = t;
                float chrome = 1f - Mathf.Clamp01(t / 0.4f);
                foreach (CanvasGroup cg in rows) cg.alpha = chrome;
                stripGroup.alpha = chrome;

                // 1. The background fades to black; the logo stays.
                float bg = BackgroundBrightness * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / BackgroundFadeEnd)));
                if (backgroundPicture != null) backgroundPicture.color = new Color(bg, bg, bg, 1f);

                logoRect.anchoredPosition = Vector2.Lerp(logoFrom, logoTo, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.1f) / (BackgroundFadeEnd - 0.1f))));
                if (!built && t >= StreakStart)
                {
                    built = true;
                    BuildStreaks();
                    Debug.Log($"[MainMenu] new-game intro: {streaks.Count} streaks out of the logo, top {streakTop:0}");
                }

                // 2. The stripes come out of the logo: streaks of red light rise from behind the letters (and a short, dim one falls).
                foreach (var s in streaks)
                {
                    float u = Mathf.Clamp01((t - StreakStart - s.delay) / s.grow);
                    float ease = 1f - (1f - u) * (1f - u) * (1f - u);
                    s.rect.sizeDelta = new Vector2(s.rect.sizeDelta.x, s.height * ease);
                    s.image.color = new Color(s.image.color.r, s.image.color.g, s.image.color.b, s.alpha * Mathf.Clamp01(u * 4f));
                }

                // 3. The black, over the logo too; then the opening.
                curtain.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - CurtainStart) / CurtainSeconds)));
                yield return null;
            }
            curtain.color = Color.black;
            introOver = true;
            if (IntroBot)
            {
                introRunning = false; // the bot stops here: no level loads
                yield break;
            }
        }

        /// <summary>
        /// The streaks of the intro (round 532, after the opening titles of Total Recall, 1990: red light rises from behind the black
        /// letters, each streak to its own height). Built at START, behind the logo: each starts at the middle of the logo box, so the
        /// box hides its foot and it seems to come out of the stripes of the logo. A short, dim twin falls under the box (the reflection).
        /// </summary>
        private void BuildStreaks()
        {
            foreach (var s in streaks) if (s.rect != null) Destroy(s.rect.gameObject);
            streaks.Clear();
            var root = (RectTransform)stripesRect.parent;
            var corners = new Vector3[4];
            logoRect.GetWorldCorners(corners);
            Vector2 lo = root.InverseTransformPoint(corners[0]), hi = root.InverseTransformPoint(corners[2]);
            float midY = (lo.y + hi.y) / 2f;
            streakTop = root.rect.yMax - midY;
            float boxHalf = (hi.y - lo.y) / 2f;
            int order = stripesRect.GetSiblingIndex();
            var rng = new System.Random(174);
            float R() => (float)rng.NextDouble();
            float width = hi.x - lo.x;
            const int count = 64;
            for (int i = 0; i < count; i++)
            {
                float x = lo.x + width * (0.03f + 0.94f * (i + 0.15f + 0.7f * R()) / count);
                float w = 10f + 28f * R() * R(); // round 529: "make the streaks bolder and more glow and brigher"
                float reach = boxHalf + (streakTop - boxHalf) * (0.35f + 0.75f * R()); // some past the top of the screen
                Color c = R() < 0.25f ? new Color(1f, 0.32f, 0.22f) : R() < 0.5f ? new Color(1f, 0.08f, 0.05f) : new Color(0.8f, 0.03f, 0.03f);
                float delay = 1.1f * R() * R();
                float grow = 0.9f + 0.9f * R();
                float alpha = 0.85f + 0.15f * R();
                float fall = boxHalf + (reach - boxHalf) * 0.35f;
                bool falls = R() < 0.7f;
                // The glow first (under the core): a wide, soft copy of the streak.
                streaks.Add(MakeStreak(root, x, midY, w * 4.5f, reach * 1.03f, c, delay, grow, alpha * 0.32f, true, order));
                if (falls) streaks.Add(MakeStreak(root, x, midY, w * 4.5f, fall, c, delay + 0.1f, grow, alpha * 0.16f, false, order));
                streaks.Add(MakeStreak(root, x, midY, w, reach, c, delay, grow, alpha, true, order));
                if (falls) streaks.Add(MakeStreak(root, x, midY, w, fall, c, delay + 0.1f, grow, alpha * 0.5f, false, order));
            }
        }

        private (RectTransform, RawImage, float, float, float, float) MakeStreak(RectTransform root, float x, float y, float w, float height,
            Color c, float delay, float grow, float alpha, bool up, int order)
        {
            GameObject obj = CreateUIElement(up ? "Streak" : "StreakFall", root);
            obj.transform.SetSiblingIndex(order);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, up ? 0f : 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, 0f);
            var img = obj.AddComponent<RawImage>();
            img.texture = StreakTexture(c); // the red is in the texture: a tint would turn the white centre red
            img.uvRect = up ? new Rect(0f, 0f, 1f, 1f) : new Rect(0f, 1f, 1f, -1f);
            img.color = new Color(1f, 1f, 1f, 0f);
            img.raycastTarget = false;
            return (rect, img, delay, grow, height, alpha);
        }

        private static readonly Dictionary<Color, Texture2D> streakTextures = new Dictionary<Color, Texture2D>();

        /// <summary>One streak in one red: a soft core across, a white-hot centre at its foot, bright for most of its length.</summary>
        private static Texture2D StreakTexture(Color c)
        {
            if (streakTextures.TryGetValue(c, out Texture2D made) && made != null) return made;
            const int w = 16, h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "intro_streak", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float along = Mathf.Pow(1f - y / (h - 1f), 0.7f); // bright for most of its length, as in the reference
                for (int x = 0; x < w; x++)
                {
                    float d = Mathf.Abs((x + 0.5f) / w - 0.5f) * 2f;
                    float across = Mathf.Exp(-d * d * 3.2f) * (1f - d * 0.35f);
                    float white = Mathf.Clamp01(across * along * 1.4f - 0.4f); // the hot centre
                    Color col = Color.Lerp(c, Color.white, white * 0.75f);
                    col.a = Mathf.Clamp01(across * along * 1.15f);
                    px[y * w + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            streakTextures[c] = tex;
            return tex;
        }

        /// <summary>One symbol: a clear hit box, the tinted icon, the label and the blue rule under it (MenuSymbol).</summary>
        private Button CreateSymbol(Transform parent, string label, string icon, UnityEngine.Events.UnityAction onClick)
        {
            var obj = CreateUIElement("Btn_" + label.Replace(" ", "_"), parent);
            var rect = obj.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(180f, 150f);
            var hit = obj.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);

            var btn = obj.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = hit;
            btn.onClick.AddListener(onClick);

            var sym = obj.AddComponent<MenuSymbol>();

            var iconObj = CreateUIElement("Icon", obj.transform);
            var iconRect = iconObj.GetComponent<RectTransform>();
            iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
            sym.Icon = iconObj.AddComponent<RawImage>();
            sym.Icon.texture = Resources.Load<Texture2D>(ArtFolder + "UI_menu_" + icon);
            sym.Icon.raycastTarget = false;

            // The label: Roboto Condensed 700 squeezed to 64 % (a narrow scale on a wide rect).
            var labelObj = CreateUIElement("Label", obj.transform);
            var labelRect = labelObj.GetComponent<RectTransform>();
            labelRect.anchorMin = labelRect.anchorMax = new Vector2(0.5f, 0.5f);
            labelRect.pivot = new Vector2(0.5f, 1f);
            labelRect.anchoredPosition = new Vector2(0f, -84f);
            labelRect.sizeDelta = new Vector2(900f, 76f);
            labelRect.localScale = new Vector3(HeadSqueeze, 1f, 1f);
            sym.Label = labelObj.AddComponent<Text>();
            sym.Label.text = label;
            sym.Label.font = HeadFont;
            sym.Label.fontSize = 64;
            sym.Label.alignment = TextAnchor.MiddleCenter;
            sym.Label.horizontalOverflow = HorizontalWrapMode.Overflow;
            sym.Label.raycastTarget = false;

            var ruleObj = CreateUIElement("Rule", obj.transform);
            var ruleRect = ruleObj.GetComponent<RectTransform>();
            ruleRect.anchorMin = ruleRect.anchorMax = new Vector2(0.5f, 0.5f);
            ruleRect.pivot = new Vector2(0.5f, 1f);
            ruleRect.anchoredPosition = new Vector2(0f, -164f);
            ruleRect.sizeDelta = new Vector2(140f, 3f);
            sym.Rule = ruleObj.AddComponent<Image>();
            sym.Rule.color = MenuSymbol.Blue;
            sym.Rule.raycastTarget = false;
            return btn;
        }

        /// <summary>Centres the symbols on one row, 250 px over the bottom of the 1080 frame (y 830, round 182).</summary>
        private static void LayRow(List<Button> row, float gap)
        {
            float x0 = -(row.Count - 1) * gap / 2f;
            for (int i = 0; i < row.Count; i++)
            {
                var r = (RectTransform)row[i].transform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
                r.pivot = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = new Vector2(x0 + i * gap, RowHeight);
            }
        }

        private static void WireRow(List<Button> row, Button down)
        {
            for (int i = 0; i < row.Count; i++)
            {
                var nav = new Navigation { mode = Navigation.Mode.Explicit };
                nav.selectOnLeft = row[(i + row.Count - 1) % row.Count];
                nav.selectOnRight = row[(i + 1) % row.Count];
                nav.selectOnDown = down;
                row[i].navigation = nav;
            }
        }

        /// <summary>Arimo 600 squeezed to 77 %, 26 px, on the bottom strip (left or right end).</summary>
        private Text CreateSmallPrint(Transform parent, string name, string text, Color color, float side)
        {
            var obj = CreateUIElement(name, parent);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(side, 0f);
            rect.pivot = new Vector2(side, 1f);
            rect.anchoredPosition = new Vector2(side < 0.5f ? 120f : -120f, 72f);
            rect.sizeDelta = new Vector2(1000f, 36f);
            rect.localScale = new Vector3(ProfileSqueeze, 1f, 1f);
            var t = obj.AddComponent<Text>();
            t.text = text;
            t.font = ProfileFont;
            t.fontSize = 26;
            t.color = color;
            t.alignment = side < 0.5f ? TextAnchor.UpperLeft : TextAnchor.UpperRight;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        // ── UI Helpers ─────────────────────────────────────────────────

        private GameObject CreateUIElement(string name, Transform parent)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            return obj;
        }

        private void StretchFill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private Text CreateLabel(Transform parent, string text, int fontSize, TextAnchor alignment, float height, FontStyle style = FontStyle.Normal, Color? color = null)
        {
            var obj = CreateUIElement("Label_" + text.Replace("\n", ""), parent);
            var le = obj.AddComponent<LayoutElement>();
            le.preferredHeight = height;

            var txt = obj.AddComponent<Text>();
            txt.text = text;
            txt.fontSize = fontSize;
            txt.alignment = alignment;
            txt.fontStyle = style;
            txt.color = color ?? Color.white;
            txt.font = HeadFont;
            return txt;
        }

        private Button CreateButton(Transform parent, string label, float width, UnityEngine.Events.UnityAction onClick,
            float height = 55, int fontSize = 24, Color? normal = null, Color? highlight = null, Color? textColor = null)
        {
            var obj = CreateUIElement("Btn_" + label, parent);
            var le = obj.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;
            ((RectTransform)obj.transform).sizeDelta = new Vector2(width, height);

            // The Image stays white; the Button tint gives the colour, so the selected state shows.
            var img = obj.AddComponent<Image>();
            img.color = Color.white;

            var btn = obj.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = normal ?? new Color(0.12f, 0.12f, 0.15f, 0.9f);
            colors.highlightedColor = highlight ?? new Color(0.3f, 0.3f, 0.4f, 1f);
            colors.selectedColor = highlight ?? new Color(0.3f, 0.3f, 0.4f, 1f);
            colors.pressedColor = new Color(0.1f, 0.1f, 0.13f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            // Button label
            var txtObj = CreateUIElement("Text", obj.transform);
            var txtRect = txtObj.GetComponent<RectTransform>();
            StretchFill(txtRect);

            var txt = txtObj.AddComponent<Text>();
            txt.text = label;
            txt.fontSize = fontSize;
            txt.fontStyle = fontSize >= 30 ? FontStyle.Bold : FontStyle.Normal;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = textColor ?? Color.white;
            txt.font = HeadFont;

            return btn;
        }

        /// <summary>
        /// Wire explicit up/down navigation between buttons.
        /// </summary>
        private void SetVerticalNav(Button btn, Button up, Button down)
        {
            var nav = new Navigation();
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = up;
            nav.selectOnDown = down;
            btn.navigation = nav;
        }

        private void CreateSpacer(Transform parent, float height)
        {
            var obj = CreateUIElement("Spacer", parent);
            var le = obj.AddComponent<LayoutElement>();
            le.preferredHeight = height;
        }
    }
}
