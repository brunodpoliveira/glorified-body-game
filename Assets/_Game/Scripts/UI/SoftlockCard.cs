using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Systems;

namespace GlorifiedBody.UI
{
    /// <summary>
    /// The hint card of the softlock of the Hold (DEMO_PLAN §10.6 item 2; CANON, rounds 314, 316 and 319): the lesson over the held
    /// frame, after the first softlock only. It looks like the hint of the death screen (DeathMenuUI: italic, off-white, a dark
    /// outline, low in the frame) on a dark band, with no title line. The world waits (GameManager's reading state) until the
    /// Interact key closes it. The key line at the lower right ("E  continue") is PROPOSED.
    /// </summary>
    public static class SoftlockHintCard
    {
        public const float GuardSeconds = 0.4f; // a key held from the cutscene does not close it at once

        private static GameObject root;
        private static Text words;

        public static bool IsShown => root != null && root.activeSelf;
        public static string Text => words != null ? words.text : "";
        public static int Shown { get; private set; }

        /// <summary>Hides the card at once (a scene change, tests). The world's state is the scene's business.</summary>
        public static void Close()
        {
            if (root != null) root.SetActive(false);
        }

        /// <summary>Shows the card and waits until Interact (or Enter) closes it. The world stops meanwhile.</summary>
        public static IEnumerator ShowUntilInteract(string text)
        {
            float waited = 0f;
            while (GameManager.Instance != null && !GameManager.Instance.IsPlaying && waited < 5f) { waited += Time.unscaledDeltaTime; yield return null; }
            bool stopped = GameManager.Instance != null && GameManager.Instance.BeginReading();
            Build();
            words.text = text;
            root.SetActive(true);
            Shown++;
            RunTelemetry.Event("softlock_card", "shown");
            if (OverlayShot.Enabled) GameManager.Instance?.StartCoroutine(OverlayShot.Capture(root.GetComponent<Canvas>(), "softlock_card.png", 0.5f));
            float t = 0f;
            while (root != null && root.activeSelf)
            {
                t += Time.unscaledDeltaTime;
                if (t > GuardSeconds && (GameInput.GetActionDown(InputManager.GameAction.Interact, KeyCode.E) || Input.GetKeyDown(KeyCode.Return))) break;
                yield return null;
            }
            if (root != null) root.SetActive(false);
            GlorifiedBody.Audio.Sfx.Ui(GlorifiedBody.Audio.Sfx.UiConfirm, 0.6f);
            RunTelemetry.Event("softlock_card", $"closed after {t:0.0}s");
            if (stopped) GameManager.Instance?.EndReading();
        }

        private static void Build()
        {
            if (root != null) return;
            root = Make(out words);
            if (Application.isPlaying) Object.DontDestroyOnLoad(root);
            root.SetActive(false);
        }

        /// <summary>A card of its own, shown, for a still (Act1Stills.Softlock): the caller destroys it.</summary>
        public static GameObject Preview(string text)
        {
            GameObject card = Make(out Text hint);
            hint.text = text;
            return card;
        }

        private static GameObject Make(out Text words)
        {
            GameObject root = new GameObject("[SoftlockHintCard]");
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 108; // over the HUD (60) and a cutscene (100), under the subtitles (112) and the fade (1000)
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Image band = Element("Band", root.transform, new Vector2(0f, 0.12f), new Vector2(1f, 0.36f)).AddComponent<Image>();
            band.color = new Color(0f, 0f, 0f, 0.62f);
            band.raycastTarget = false;

            words = Element("Hint", root.transform, new Vector2(0.1f, 0.14f), new Vector2(0.9f, 0.34f)).AddComponent<Text>();
            words.font = MenuStyle.Body;
            words.fontSize = 30;
            words.fontStyle = FontStyle.Italic;
            words.alignment = TextAnchor.MiddleCenter;
            words.color = MenuStyle.OffWhite;
            words.lineSpacing = 1.15f;
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            words.verticalOverflow = VerticalWrapMode.Overflow;
            words.raycastTarget = false;
            words.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);

            Text keys = Element("Keys", root.transform, new Vector2(0.6f, 0.02f), new Vector2(0.98f, 0.07f)).AddComponent<Text>();
            keys.font = MenuStyle.Body;
            keys.fontSize = 20;
            keys.alignment = TextAnchor.LowerRight;
            keys.color = MenuStyle.Green;
            keys.raycastTarget = false;
            KeyCode key = InputManager.Instance != null ? InputManager.Instance.GetKey(InputManager.GameAction.Interact) : KeyCode.E;
            keys.text = $"{InputManager.GetKeyDisplayName(key == KeyCode.None ? KeyCode.E : key).ToUpperInvariant()}  continue";
            return root;
        }

        private static GameObject Element(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return obj;
        }
    }

    /// <summary>
    /// The mk_orzabal bar flashes red with a mark at the cost of the ride (DEMO_PLAN §10.6 item 2, PROPOSED): drawn over the MK row
    /// of the HUD (PlayerHud builds it in code; the row's track is "WARSPITEBg", whatever power it shows). No HUD: nothing.
    /// </summary>
    public static class MkBarFlash
    {
        public const string TrackName = "WARSPITEBg";
        public static int Flashes { get; private set; }

        /// <summary>The flash for the seconds, the mark at the fraction of the bar (0.4 for 40 MK).</summary>
        public static void Show(float fraction, float seconds)
        {
            PlayerHud hud = Object.FindFirstObjectByType<PlayerHud>();
            if (hud == null) return;
            RectTransform track = FindDeep(hud.transform, TrackName) as RectTransform;
            if (track == null) return;
            Transform old = track.Find("Softlock_Flash");
            if (old != null) Object.Destroy(old.gameObject);
            var flash = new GameObject("Softlock_Flash", typeof(RectTransform));
            flash.transform.SetParent(track, false);
            RectTransform rect = flash.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0f, 2f);
            rect.offsetMax = new Vector2(0f, -2f);
            Image red = flash.AddComponent<Image>();
            red.color = new Color(1f, 0.12f, 0.08f, 0.5f);
            red.raycastTarget = false;
            var markObj = new GameObject("Softlock_Mark", typeof(RectTransform));
            markObj.transform.SetParent(flash.transform, false);
            RectTransform mark = markObj.GetComponent<RectTransform>();
            float width = track.rect.width;
            mark.anchorMin = mark.anchorMax = new Vector2(0f, 0.5f);
            mark.pivot = new Vector2(0.5f, 0.5f);
            mark.anchoredPosition = new Vector2(4f + (width - 8f) * Mathf.Clamp01(fraction), 0f);
            mark.sizeDelta = new Vector2(3f, track.rect.height + 8f);
            Image line = markObj.AddComponent<Image>();
            line.color = Color.white;
            line.raycastTarget = false;
            flash.AddComponent<Pulse>().Run(red, seconds);
            Flashes++;
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                Transform hit = FindDeep(c, name);
                if (hit != null) return hit;
            }
            return null;
        }

        private sealed class Pulse : MonoBehaviour
        {
            private Image image;
            private float seconds, t;

            public void Run(Image red, float forSeconds)
            {
                image = red;
                seconds = Mathf.Max(0.2f, forSeconds);
            }

            private void Update()
            {
                t += Time.unscaledDeltaTime;
                if (image != null) image.color = new Color(1f, 0.12f, 0.08f, 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(t * 9f)));
                if (t >= seconds) Destroy(gameObject);
            }
        }
    }
}
