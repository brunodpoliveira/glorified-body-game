using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.UI;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.Systems
{
    /// <summary>
    /// Central game state manager. Handles scene loading, pause, cursor state.
    /// GameManager owns Time.timeScale in this project (pause, game over, load).
    /// Persists across scenes via DontDestroyOnLoad.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public enum GameState
        {
            MainMenu,
            Loading,
            Playing,
            Paused,
            Inventory, // the inventory overlay: time stops, only its keys pass (Bruno, 2026-10-22)
            GameOver,
            LevelComplete,
            Cutscene, // a cutscene plays: time stops, no game key passes (2026-10-26)
            Reading // a log or a scan fills the screen: time stops, only its close keys pass (Bruno, 2026-10-26)
            // No map state: the map is a corner of the screen and the game goes on (Bruno, 2026-11-02).
        }

        public static GameManager Instance { get; private set; }

        [Header("Scene Names")]
        [SerializeField] private string mainMenuSceneName = "Main_Menu";
        [SerializeField] private string gameplaySceneName = "TrainingRoom";

        private GameState currentState = GameState.MainMenu;
        private float storedTimeScale = 1f;

        public GameState CurrentState => currentState;
        public bool IsPaused => currentState == GameState.Paused;
        public bool IsInventory => currentState == GameState.Inventory;

        /// <summary>The keys the inventory overlay uses; every other game action is blocked while it is open.</summary>
        public static bool IsInventoryAction(InputManager.GameAction action) =>
            action == InputManager.GameAction.Inventory || action == InputManager.GameAction.Interact
            || action == InputManager.GameAction.Back || action == InputManager.GameAction.Forward
            || action == InputManager.GameAction.TurnLeft || action == InputManager.GameAction.TurnRight
            || action == InputManager.GameAction.Drop;

        /// <summary>False while a menu or the game over owns the keys; inside the inventory only its keys pass.</summary>
        public bool AllowsAction(InputManager.GameAction action)
        {
            if (currentState == GameState.Paused) return false;
            if (GlorifiedBody.Rendering.PhotoMode.Active) return false; // the photo mode (round 578): the world is frozen, the keys fly the camera
            // The death screen: only the skip key (Bruno, 2026-11-16: "e does not skip the scene").
            if (currentState == GameState.GameOver) return action == InputManager.GameAction.Interact;
            // The skip key; with the skip menu open (2026-11-02) also forward and back, which choose RESUME or SKIP.
            if (currentState == GameState.Cutscene)
                return action == InputManager.GameAction.Interact || (GlorifiedBody.Story.CutscenePlayer.MenuOpen
                    && (action == InputManager.GameAction.Forward || action == InputManager.GameAction.Back));
            if (currentState == GameState.Inventory) return IsInventoryAction(action);
            if (currentState == GameState.Reading) return IsReadingAction(action);
            return true;
        }

        /// <summary>The keys that close a log or a scan.</summary>
        public static bool IsReadingAction(InputManager.GameAction action) =>
            action == InputManager.GameAction.Interact || action == InputManager.GameAction.Back
            || action == InputManager.GameAction.Scan
            // A log longer than its reader (round 553): forward scrolls up, as back scrolls down.
            || (action == InputManager.GameAction.Forward && GlorifiedBody.UI.ReaderScroll.Active != null)
            // The keypad of a terminal (KeypadUI): the digit and cursor keys, and the Inventory key to close it.
            || (GlorifiedBody.UI.KeypadUI.IsOpen && (action == InputManager.GameAction.Forward || action == InputManager.GameAction.TurnLeft
                || action == InputManager.GameAction.TurnRight || action == InputManager.GameAction.Inventory));

        public bool IsReading => currentState == GameState.Reading;

        /// <summary>A log or a scan opens: the world stops as in the pause. False when the game is not playing.</summary>
        public bool BeginReading()
        {
            if (currentState != GameState.Playing) return false;
            storedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            SetState(GameState.Reading);
            return true;
        }

        public void EndReading()
        {
            if (currentState != GameState.Reading) return;
            Time.timeScale = storedTimeScale;
            SetState(GameState.Playing);
        }

        /// <summary>Opens the inventory overlay: the game stops as in the pause, the overlay owns the keys.</summary>
        public void OpenInventory()
        {
            if (currentState != GameState.Playing) return;
            storedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            SetState(GameState.Inventory);
        }

        public void CloseInventory()
        {
            if (currentState != GameState.Inventory) return;
            Time.timeScale = storedTimeScale;
            SetState(GameState.Playing);
        }

        public bool IsCutscene => currentState == GameState.Cutscene;

        /// <summary>A cutscene starts: the world stops as in the pause, and no game key passes. False when the game is not playing.</summary>
        public bool BeginCutscene()
        {
            if (currentState != GameState.Playing) return false;
            storedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            SetState(GameState.Cutscene);
            return true;
        }

        public void EndCutscene()
        {
            if (currentState != GameState.Cutscene) return;
            Time.timeScale = storedTimeScale;
            SetState(GameState.Playing);
        }
        public bool IsGameOver => currentState == GameState.GameOver;
        public bool IsPlaying => currentState == GameState.Playing;
        public bool IsInMenu => currentState == GameState.MainMenu;
        public bool IsLevelComplete => currentState == GameState.LevelComplete;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void Update()
        {
            if (currentState == GameState.Inventory)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) CloseInventory();
                return;
            }
            if (currentState == GameState.Playing || currentState == GameState.Paused)
            {
                if (InputManager.Instance != null && InputManager.Instance.IsRebinding) return;

                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    var options = FindFirstObjectByType<OptionsMenuUI>();
                    if (options != null && options.IsVisible) return;
                    var credits = FindFirstObjectByType<CreditsUI>();
                    if (credits != null && credits.IsVisible) return;
                    var difficulty = FindFirstObjectByType<DifficultyMenuUI>();
                    if (difficulty != null && difficulty.IsVisible) return;

                    if (currentState == GameState.Playing)
                        Pause();
                    else if (currentState == GameState.Paused)
                        Resume();
                }
            }
        }

        // ── State Transitions ──────────────────────────────────────────

        public void SetState(GameState newState)
        {
            if (newState != currentState) RunTelemetry.Event("game_state", newState.ToString());
            if (currentState == newState) return;

            currentState = newState;

            ApplyStateSettings(newState);
            OnStateChanged?.Invoke(newState);
        }

        /// <summary>Each change of the game state (the sound pauses with the game, 2026-10-26).</summary>
        public static event Action<GameState> OnStateChanged;

        public void Pause()
        {
            if (currentState != GameState.Playing) return;
            // The practice beach (round 533) has no pause: its level loads under it, and a menu load would wait behind it.
            if (GlorifiedBody.UI.LoadingScreen.Practicing) return;
            // The photo mode holds the time at 0: a pause now would keep that 0 and resume into a frozen game. P stops the photo mode first.
            if (GlorifiedBody.Rendering.PhotoMode.Active) return;

            storedTimeScale = Time.timeScale;

            Time.timeScale = 0f;

            SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (currentState != GameState.Paused) return;

            Time.timeScale = storedTimeScale;

            SetState(GameState.Playing);
        }

        public void TriggerGameOver()
        {
            if (currentState == GameState.GameOver || currentState == GameState.Loading)
                return;

            if (currentState == GameState.MainMenu && SceneManager.GetActiveScene().name == mainMenuSceneName)
                return;

            storedTimeScale = Time.timeScale;

            Time.timeScale = 0f;

            SetState(GameState.GameOver);
        }

        public void CompleteLevel()
        {
            if (currentState == GameState.LevelComplete || currentState == GameState.GameOver
                || currentState == GameState.Loading || currentState == GameState.MainMenu)
                return;

            storedTimeScale = Time.timeScale;

            Time.timeScale = 0f;

            SetState(GameState.LevelComplete);
        }

        // ── Scene Loading ──────────────────────────────────────────────

        public void LoadMainMenu()
        {
            Time.timeScale = 1f;

            SetState(GameState.Loading);
            SceneManager.LoadScene(mainMenuSceneName);
        }

        public void LoadGameplay()
        {
            Time.timeScale = 1f;

            SetState(GameState.Loading);
            GlorifiedBody.UI.LoadingScreen.Load(gameplaySceneName);
        }

        /// <summary>Load any level scene by name. The scene must be in Build Settings.</summary>
        public void LoadLevel(string sceneName)
        {
            Time.timeScale = 1f;

            SetState(GameState.Loading);
            RunTelemetry.Event("level_load", sceneName);
            GlorifiedBody.UI.LoadingScreen.Load(sceneName); // round 476: the load and the preloads behind the loading screen
        }

        /// <summary>A load of a save with the practice beach first (round 533: the menu's CONTINUE and LOAD).</summary>
        public void LoadLevelWithPractice(string sceneName)
        {
            Time.timeScale = 1f;
            SetState(GameState.Loading);
            RunTelemetry.Event("level_load", sceneName + " (practice)");
            GlorifiedBody.UI.LoadingScreen.LoadWithPractice(sceneName);
        }

        /// <summary>The switch from the practice beach to its level starts (round 558: by itself, no key): the game waits behind the black.</summary>
        public void EnterLoading() => SetState(GameState.Loading);

        public void RestartLevel()
        {
            Resume();
            Time.timeScale = 1f;

            SetState(GameState.Loading);
            GlorifiedBody.UI.LoadingScreen.Load(SceneManager.GetActiveScene().name);
        }

        /// <summary>
        /// Restart at the checkpoint of this game (SaveSystem: only a checkpoint point writes it, round 317). False
        /// when this game has none: the caller falls back to RestartLevel() ("Restart from the beginning", round 319).
        /// </summary>
        public bool RestartFromLatestCheckpoint()
        {
            Time.timeScale = 1f;
            return GlorifiedBody.Saving.SaveSystem.RestartFromCheckpoint();
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ── Gameplay Entry ─────────────────────────────────────────────

        public void OnGameplaySceneReady()
        {
            // Round 476: behind the loading screen the level waits for its preloads; the screen calls OnLoadingDone.
            if (GlorifiedBody.UI.LoadingScreen.Busy) { readyAfterLoading = true; return; }
            SetState(GameState.Playing);
        }

        private bool readyAfterLoading;

        /// <summary>The loading screen finished its preloads: the level that said it was ready starts.</summary>
        public void OnLoadingDone(bool underOpening = false)
        {
            if (!readyAfterLoading) return;
            readyAfterLoading = false;
            if (underOpening && GlorifiedBody.Story.CutscenePlayer.IsPlaying)
            {
                // The new game's opening still plays over the level (round 532): the game waits in the cutscene state, and its end
                // (EndCutscene) starts play.
                storedTimeScale = 1f;
                Time.timeScale = 0f;
                SetState(GameState.Cutscene);
                return;
            }
            SetState(GameState.Playing);
        }

        /// <summary>
        /// A new game (round 532): the level loads behind the menu's intro and the opening cutscene (LoadingScreen.LoadNewGame).
        /// introDone tells when the menu's intro ends on black; opening may be null (the tutorial has none).
        /// </summary>
        public void LoadNewGame(string sceneName, GlorifiedBody.Story.CutsceneAsset opening, System.Func<bool> introDone)
        {
            Time.timeScale = 1f;
            SetState(GameState.Loading);
            RunTelemetry.Event("level_load", sceneName);
            GlorifiedBody.UI.LoadingScreen.LoadNewGame(sceneName, opening, introDone);
        }

        public void OnMainMenuReady()
        {
            SetState(GameState.MainMenu);
        }

        // ── Internal ──────────────────────────────────────────────────

        private void ApplyStateSettings(GameState state)
        {
            switch (state)
            {
                case GameState.MainMenu:
                    SetCursor(true);
                    break;

                case GameState.Playing:
                    SetCursor(false);
                    break;

                case GameState.Paused:
                    SetCursor(true);
                    break;

                case GameState.Inventory:
                    SetCursor(false);
                    break;

                case GameState.GameOver:
                    SetCursor(true);
                    break;

                case GameState.Loading:
                    SetCursor(false);
                    break;

                case GameState.LevelComplete:
                    SetCursor(true);
                    break;

                case GameState.Cutscene:
                    SetCursor(false);
                    break;
            }
        }

        private void SetCursor(bool visible)
        {
            Cursor.visible = visible;
#if UNITY_WEBGL && !UNITY_EDITOR
            // The web build (2026-10-31): no pointer lock. The browser takes Escape to release a lock, so the pause key
            // would not reach the game. The mouse turn (2026-11-03) works while the hidden cursor moves in the page.
            Cursor.lockState = CursorLockMode.None;
#else
            Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
#endif
        }
    }
}
