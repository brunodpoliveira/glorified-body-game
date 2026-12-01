using UnityEngine;
using UnityEngine.UI;
using GlorifiedBody.Core;
using GlorifiedBody.Player;
using GlorifiedBody.UI;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The practice room of a load (round 533, Bruno: "a quick black beach room where the player can pratice their powers on
    /// dummies"; "it should be the black beach, with only one camera and tight invisible walls"). CONTINUE, LOAD and the test rooms
    /// open it (LoadingScreen.LoadWithPractice). She has the powers of the save (its story flags), her bars stay full and nothing
    /// hurts her. Nothing here goes into the save.
    /// Round 558 (Bruno: "the beach is a disguise to the loading ... transition to the level (it wasn't even supposed to be a key
    /// press) when loading is complete"): the whole load runs while she plays here, and the game goes into the level by itself.
    /// No READY, no key. The corner line shows LOADING and the share of the load.
    /// </summary>
    public sealed class PracticeBeach : MonoBehaviour
    {
        public const string SceneName = "PracticeBeach";
        private const float RefillSeconds = 0.5f;

        /// <summary>The share of the whole load done, 0 to 1 (the loading screen sets it).</summary>
        public static float Progress;
        /// <summary>Tests and bots: while true, the level waits on the beach after its load (the switch does not start).</summary>
        public static bool Hold;

        private Text line;
        private float refill;
        private int shown = -1;
        private PsychicStats stats;
        private Health health;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Progress = 0f;
            Hold = false;
        }

        private void Awake() => BuildLine();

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
            int percent = Mathf.FloorToInt(Mathf.Clamp01(Progress) * 100f);
            if (line != null && percent != shown)
            {
                shown = percent; // a new string only when the share changes
                line.text = $"LOADING  {percent} %";
            }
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
            line = MenuStyle.Words(canvasObj.transform, "Line", "LOADING  0 %", MenuStyle.Head, 30, MenuStyle.OffWhite, TextAnchor.LowerRight);
            MenuStyle.Place(line.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-80f, 64f), new Vector2(700f, 40f));
        }
    }
}
