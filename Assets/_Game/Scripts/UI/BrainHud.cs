using UnityEngine;
using UnityEngine.UI;
using GlorifiedBody.Boss;
using GlorifiedBody.Core;

namespace GlorifiedBody.UI
{
    /// <summary>
    /// What the screen shows in the brain fight (DEMO_SCRIPT, cutscene 09 note 3: "The brain fight has no HUD bars in the
    /// Crown style. The game agent decides what the player sees instead"). PROPOSED, 2026-11-08: the brain's own view. A lock
    /// frame on her that closes with its ring and turns red, and her vitals as it reads them (SUBJECT, a percentage). The
    /// Crown HUD is gone (PlayerHudFlags.CrownGone). BrainFight adds it. Its own life on a bar at the top (Bruno, 2026-11-08:
    /// "it also needs hp for the boss"), the sum of its nodes, PROPOSED.
    /// Round 254 ("Same flight look"): the AC3 flight look of PlayerHud in the red of the brain. Thin lines, corner
    /// brackets for the lock frame, the round 129 fonts (Roboto Condensed for the words, Arimo for the number).
    /// </summary>
    public sealed class BrainHud : MonoBehaviour
    {
        private RectTransform frame;
        private Image[] sides;
        private Text vitals;
        private RectTransform lifeFill;
        private Canvas canvas;
        /// <summary>The red of the brain: the lines and the words of this HUD.</summary>
        public static readonly Color BrainRed = new Color(1f, 0.25f, 0.2f);
        private const float BracketArm = 26f;

        /// <summary>The words of the vitals line now (the tests).</summary>
        public string VitalsShown => vitals != null && vitals.gameObject.activeInHierarchy ? vitals.text : "";
        public bool FrameShown => frame != null && frame.gameObject.activeSelf;
        /// <summary>The share of its life the bar shows (the tests).</summary>
        public float LifeShown => lifeFill != null ? lifeFill.anchorMax.x : -1f;

        private void Start() => Build();

        private void LateUpdate()
        {
            BrainFight fight = BrainFight.Instance;
            bool on = fight != null && fight.Current == BrainFight.Phase.Fighting;
            canvas.enabled = on;
            if (!on) return;
            GameObject lucy = GameObject.FindWithTag("Player");
            Camera cam = Camera.main;
            if (lucy == null || cam == null) return;
            Health h = lucy.GetComponentInChildren<Health>();
            vitals.text = h != null ? $"SUBJECT  {Mathf.CeilToInt(h.HealthPercent * 100f)}%" : "SUBJECT";
            lifeFill.anchorMax = new Vector2(Mathf.Clamp01(fight.LifeShare), 1f);
            // Viewport units: right for any size of the screen or of a shot's camera.
            Vector3 view = cam.WorldToViewportPoint(lucy.transform.position + Vector3.up * 1.0f);
            frame.gameObject.SetActive(view.z > 0f);
            frame.anchorMin = frame.anchorMax = new Vector2(view.x, view.y);
            frame.anchoredPosition = Vector2.zero;
            float progress = fight.RingProgress;
            float size = progress >= 0f ? Mathf.Lerp(260f, 70f, progress) : 150f;
            frame.sizeDelta = new Vector2(size, size * 1.3f);
            Color c = progress >= 0f ? new Color(1f, 0.15f, 0.12f, 0.95f) : new Color(BrainRed.r, BrainRed.g, BrainRed.b, 0.45f);
            foreach (Image s in sides) s.color = c;
        }

        private void Build()
        {
            var root = new GameObject("BrainHudCanvas", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 55;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var frameObj = new GameObject("LockFrame", typeof(RectTransform));
            frameObj.transform.SetParent(root.transform, false);
            frame = frameObj.GetComponent<RectTransform>();
            frame.anchorMin = frame.anchorMax = Vector2.zero;
            frame.pivot = new Vector2(0.5f, 0.5f);
            // Four corner brackets, each two thin arms of BracketArm px (the flight look), in place of four full sides.
            sides = new Image[8];
            for (int corner = 0; corner < 4; corner++)
            {
                Vector2 at = new Vector2(corner % 2, corner / 2);
                for (int arm = 0; arm < 2; arm++)
                {
                    var side = new GameObject("Corner_" + corner + "_" + arm, typeof(RectTransform));
                    side.transform.SetParent(frameObj.transform, false);
                    var r = side.GetComponent<RectTransform>();
                    r.anchorMin = r.anchorMax = at;
                    r.pivot = at;
                    r.anchoredPosition = Vector2.zero;
                    r.sizeDelta = arm == 0 ? new Vector2(BracketArm, 3f) : new Vector2(3f, BracketArm);
                    Image img = side.AddComponent<Image>();
                    img.raycastTarget = false;
                    sides[corner * 2 + arm] = img;
                }
            }

            var textObj = new GameObject("Vitals", typeof(RectTransform));
            textObj.transform.SetParent(root.transform, false);
            var tr = textObj.GetComponent<RectTransform>();
            tr.anchorMin = tr.anchorMax = new Vector2(0f, 1f);
            tr.pivot = new Vector2(0f, 1f);
            tr.anchoredPosition = new Vector2(40f, -70f); // under the dev line of a dev build
            tr.sizeDelta = new Vector2(600f, 50f);
            vitals = textObj.AddComponent<Text>();
            vitals.font = MenuStyle.Head != null ? MenuStyle.Head : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            vitals.fontSize = 32;
            vitals.color = BrainRed;
            vitals.raycastTarget = false;
            vitals.alignment = TextAnchor.UpperLeft;
            // Its life at the top middle, the name over it: a thin red track (a baseline, ticks at each quarter, end caps)
            // and the fill over it, as the rows of the HUD.
            var barObj = new GameObject("BrainLife", typeof(RectTransform));
            barObj.transform.SetParent(root.transform, false);
            var bar = barObj.GetComponent<RectTransform>();
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.anchoredPosition = new Vector2(0f, -70f);
            bar.sizeDelta = new Vector2(760f, 22f);
            Image shade = barObj.AddComponent<Image>();
            shade.color = new Color(0f, 0f, 0f, 0.35f);
            shade.raycastTarget = false;
            Rule(barObj.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 2f), BrainRed);
            Rule(barObj.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(2f, 22f), BrainRed);
            Rule(barObj.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(2f, 22f), BrainRed);
            var fillObj = new GameObject("Fill", typeof(RectTransform));
            fillObj.transform.SetParent(barObj.transform, false);
            lifeFill = fillObj.GetComponent<RectTransform>();
            lifeFill.anchorMin = Vector2.zero;
            lifeFill.anchorMax = Vector2.one;
            lifeFill.offsetMin = new Vector2(4f, 5f);
            lifeFill.offsetMax = new Vector2(-4f, -5f);
            Image fillImage = fillObj.AddComponent<Image>();
            fillImage.color = new Color(0.82f, 0.14f, 0.16f);
            fillImage.raycastTarget = false;
            // The quarter ticks over the fill, as on the HUD bars: a light line on a dark line.
            for (int q = 1; q <= 3; q++)
            {
                Tick(barObj.transform, q / 4f, 4f, new Color(0f, 0f, 0f, 0.8f));
                Tick(barObj.transform, q / 4f, 2f, new Color(0.95f, 0.94f, 0.9f, 0.95f));
            }
            var nameObj = new GameObject("BrainName", typeof(RectTransform));
            nameObj.transform.SetParent(barObj.transform, false);
            var nr = nameObj.GetComponent<RectTransform>();
            nr.anchorMin = nr.anchorMax = new Vector2(0.5f, 1f);
            nr.pivot = new Vector2(0.5f, 0f);
            nr.anchoredPosition = new Vector2(0f, 4f);
            nr.sizeDelta = new Vector2(760f, 30f);
            var name = nameObj.AddComponent<Text>();
            name.font = vitals.font;
            name.fontSize = 24;
            name.color = BrainRed;
            name.raycastTarget = false;
            name.alignment = TextAnchor.LowerCenter;
            name.text = "THE BRAIN";
            canvas.enabled = false;
        }

        /// <summary>A tick across the middle of the life bar at a share of its width (3 px from the top and the bottom).</summary>
        private static void Tick(Transform parent, float at, float width, Color colour)
        {
            var obj = new GameObject("Tick", typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var r = obj.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(at, 0f);
            r.anchorMax = new Vector2(at, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(width, -6f);
            Image img = obj.AddComponent<Image>();
            img.color = colour;
            img.raycastTarget = false;
        }

        /// <summary>A thin line in a parent, by its anchor (min and max) and its size. The pivot is the anchor's centre at the bottom.</summary>
        private static void Rule(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Color colour)
        {
            var obj = new GameObject("Rule", typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var r = obj.GetComponent<RectTransform>();
            r.anchorMin = anchorMin;
            r.anchorMax = anchorMax;
            r.pivot = new Vector2(anchorMin.x >= 1f ? 1f : anchorMin.x <= 0f ? 0f : 0.5f, 0f);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = size;
            Image img = obj.AddComponent<Image>();
            img.color = colour;
            img.raycastTarget = false;
        }
    }
}
