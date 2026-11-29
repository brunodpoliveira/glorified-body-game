using UnityEngine;
using UnityEngine.UI;
using GlorifiedBody.Core;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The practice room of a load (round 533, Bruno: "a quick black beach room where the player can pratice their powers on
    /// dummies"; "it should be the black beach, with only one camera and tight invisible walls"). CONTINUE and LOAD open it
    /// (LoadingScreen.LoadWithPractice) while the saved level reads in the background. She has the powers of the save (its story
    /// flags), her bars stay full and nothing hurts her. The corner line says LOADING, then READY with the key: she leaves when the
    /// player presses it, and the loading screen shows the rest of the load. Nothing here goes into the save.
    /// </summary>
    public sealed class PracticeBeach : MonoBehaviour
    {
        public const string SceneName = "PracticeBeach";
        private const float RefillSeconds = 0.5f;

        /// <summary>The level is read (the loading screen sets it): the READY line shows, and the key leaves.</summary>
        public static bool Ready;
        /// <summary>The player pressed the key with the level ready (the loading screen reads it).</summary>
        public static bool ContinuePressed { get; private set; }
        /// <summary>The share of the level read, 0 to 1 (the loading screen sets it).</summary>
        public static float Progress;

        private Text line;
        private float refill;
        private PsychicStats stats;
        private Health health;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Ready = false;
            ContinuePressed = false;
            Progress = 0f;
        }

        private void Awake()
        {
            ContinuePressed = false;
            BuildLine();
        }

        private void Start()
        {
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            if (lucy != null)
            {
                stats = lucy.GetComponent<PsychicStats>();
                health = lucy.GetComponentInChildren<Health>();
                if (health != null) health.SetInvulnerable(true);
            }
        }

        private void Update()
        {
            refill -= Time.unscaledDeltaTime;
            if (refill <= 0f)
            {
                refill = RefillSeconds;
                if (stats != null) stats.RefillAll(); // practice costs nothing
            }
            if (line != null)
                line.text = Ready
                    ? $"READY     {KeyName(InputManager.GameAction.Interact)}  CONTINUE"
                    : $"LOADING  {Mathf.RoundToInt(Mathf.Clamp01(Progress) * 100f)} %";
            if (Ready && !ContinuePressed && InputManager.Instance != null && InputManager.Instance.GetActionDown(InputManager.GameAction.Interact))
                ContinuePressed = true;
        }

        /// <summary>The key, for tests and bots: it leaves only when the level is ready.</summary>
        public static void Continue()
        {
            if (Ready) ContinuePressed = true;
        }

        private void BuildLine()
        {
            var canvasObj = new GameObject("[PracticeLine]", typeof(RectTransform));
            canvasObj.transform.SetParent(transform, false);
            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70; // over the HUD (60), under the cutscenes and the fades
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            Text head = MenuStyle.Words(canvasObj.transform, "Head", "PRACTICE", MenuStyle.Head, 30, MenuStyle.Orange, TextAnchor.LowerRight);
            MenuStyle.Place(head.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-80f, 104f), new Vector2(700f, 40f));
            line = MenuStyle.Words(canvasObj.transform, "Line", "LOADING", MenuStyle.Head, 30, MenuStyle.OffWhite, TextAnchor.LowerRight);
            MenuStyle.Place(line.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-80f, 64f), new Vector2(700f, 40f));
        }

        private static string KeyName(InputManager.GameAction action)
        {
            KeyCode key = InputManager.Instance != null ? InputManager.Instance.GetKey(action) : KeyCode.None;
            return key == KeyCode.None ? action.ToString().ToUpperInvariant() : InputManager.GetKeyDisplayName(key).ToUpperInvariant();
        }
    }
}
