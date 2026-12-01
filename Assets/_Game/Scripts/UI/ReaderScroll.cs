using UnityEngine;
using UnityEngine.UI;
using GlorifiedBody.Systems;

namespace GlorifiedBody.UI
{
    /// <summary>
    /// The scroll of a log reader (Bruno, round 553: the long log L26 ran past the top and the bottom of the panel). The body text
    /// sits in a viewport that clips it (RectMask2D). A text that fits keeps its old place and anchor, so a short log looks as before.
    /// A longer text starts at the top, anchored there, and the forward and back keys (W, S), the up and down arrows, the mouse wheel
    /// and the left stick of a pad move it, clamped to its height. The marks "^" and "v" at the right show that more text is above or
    /// under, as the category lists of the inventory do, with a thin track between them. Used by the inventory reader and the reader
    /// of a taken log (InventoryUI, InteractionUI).
    /// </summary>
    public sealed class ReaderScroll
    {
        /// <summary>Canvas units a second while a key is held (the 1080 frame).</summary>
        public const float KeySpeed = 900f;
        /// <summary>Canvas units for one notch of the mouse wheel.</summary>
        public const float WheelStep = 110f;
        /// <summary>The strip at the right of the text for the marks, only while the text scrolls.</summary>
        public const float Strip = 40f;

        /// <summary>The reader on screen whose text scrolls, or null. GameManager lets the forward key through while it is open.</summary>
        public static ReaderScroll Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Active = null;

        public RectTransform Viewport { get; private set; }
        public Text Body { get; private set; }
        /// <summary>How far the text moved up from the top (canvas units).</summary>
        public float Offset { get; private set; }
        /// <summary>The most it can move: the text height less the viewport height. Zero when the text fits.</summary>
        public float MaxOffset { get; private set; }
        public float TextHeight { get; private set; }
        public bool Scrolls => MaxOffset > 0.5f;
        public bool MoreAbove => Scrolls && Offset > 0.5f;
        public bool MoreBelow => Scrolls && Offset < MaxOffset - 0.5f;

        private readonly TextAnchor fitAnchor;
        private Text up, down;
        private RectTransform track, thumb;

        private ReaderScroll(TextAnchor fit) => fitAnchor = fit;

        /// <summary>
        /// Puts a viewport in the place of the body text (the same anchors, offsets and size) and the body inside it. The marks go in the
        /// right strip of the viewport. fit: the anchor of a text that fits (the old look).
        /// </summary>
        public static ReaderScroll Wrap(Text body, Color markColour)
        {
            var s = new ReaderScroll(body.alignment) { Body = body };
            RectTransform b = body.rectTransform;
            var view = new GameObject("Viewport", typeof(RectTransform));
            view.transform.SetParent(b.parent, false);
            view.transform.SetSiblingIndex(b.GetSiblingIndex());
            s.Viewport = (RectTransform)view.transform;
            s.Viewport.anchorMin = b.anchorMin;
            s.Viewport.anchorMax = b.anchorMax;
            s.Viewport.pivot = b.pivot;
            s.Viewport.anchoredPosition = b.anchoredPosition;
            s.Viewport.sizeDelta = b.sizeDelta;
            view.AddComponent<RectMask2D>();
            b.SetParent(s.Viewport, false);
            MenuStyle.Fill(b, 0f);
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var trackObj = new GameObject("ScrollTrack", typeof(RectTransform), typeof(Image));
            trackObj.transform.SetParent(s.Viewport, false);
            s.track = (RectTransform)trackObj.transform;
            s.track.anchorMin = new Vector2(1f, 0f); s.track.anchorMax = new Vector2(1f, 1f);
            s.track.pivot = new Vector2(0.5f, 0.5f);
            s.track.offsetMin = new Vector2(-Strip * 0.5f - 2f, 40f); s.track.offsetMax = new Vector2(-Strip * 0.5f + 2f, -40f);
            trackObj.GetComponent<Image>().color = MenuStyle.Track;
            trackObj.GetComponent<Image>().raycastTarget = false;
            var thumbObj = new GameObject("Thumb", typeof(RectTransform), typeof(Image));
            thumbObj.transform.SetParent(s.track, false);
            s.thumb = (RectTransform)thumbObj.transform;
            s.thumb.anchorMin = new Vector2(0f, 1f); s.thumb.anchorMax = new Vector2(1f, 1f);
            s.thumb.pivot = new Vector2(0.5f, 1f);
            s.thumb.offsetMin = new Vector2(-2f, 0f); s.thumb.offsetMax = new Vector2(2f, 0f);
            thumbObj.GetComponent<Image>().color = markColour;
            thumbObj.GetComponent<Image>().raycastTarget = false;
            s.up = Mark(s.Viewport, "MoreAbove", "^", markColour, new Vector2(1f, 1f));
            s.down = Mark(s.Viewport, "MoreBelow", "v", markColour, new Vector2(1f, 0f));
            s.Draw();
            return s;
        }

        private static Text Mark(RectTransform parent, string name, string sign, Color colour, Vector2 corner)
        {
            Text t = MenuStyle.Words(parent, name, sign, MenuStyle.Head, 40, colour, TextAnchor.MiddleCenter);
            MenuStyle.Place(t.rectTransform, corner, new Vector2(1f, corner.y), Vector2.zero, new Vector2(Strip, 38f));
            return t;
        }

        /// <summary>A new text, from its top. It measures the text at the viewport width; a text taller than the viewport scrolls.</summary>
        public void Show(string text)
        {
            Body.text = text ?? "";
            RectTransform b = Body.rectTransform;
            MenuStyle.Fill(b, 0f);
            Body.alignment = fitAnchor;
            float view = Viewport.rect.height;
            float tall = Measure(Viewport.rect.width);
            if (tall > view + 1f)
            {
                // Too tall: the strip for the marks, the text anchored at the top at its own height.
                float width = Viewport.rect.width - Strip;
                tall = Measure(width);
                b.anchorMin = new Vector2(0f, 1f);
                b.anchorMax = new Vector2(1f, 1f);
                b.pivot = new Vector2(0.5f, 1f);
                b.offsetMin = new Vector2(0f, -tall);
                b.offsetMax = new Vector2(-Strip, 0f);
                Body.alignment = Horizontal(fitAnchor) == 2 ? TextAnchor.UpperRight : Horizontal(fitAnchor) == 1 ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
                MaxOffset = Mathf.Max(0f, tall - view);
            }
            else MaxOffset = 0f;
            TextHeight = tall;
            Offset = 0f;
            Active = Scrolls ? this : (Active == this ? null : Active);
            Draw();
        }

        /// <summary>The reader closed: nothing scrolls any more.</summary>
        public void Hide()
        {
            if (Active == this) Active = null;
        }

        /// <summary>Moves the text by this much (plus: down the page), clamped. True when it moved.</summary>
        public bool ScrollBy(float amount)
        {
            if (!Scrolls || Mathf.Approximately(amount, 0f)) return false;
            float before = Offset;
            Offset = Mathf.Clamp(Offset + amount, 0f, MaxOffset);
            if (Mathf.Approximately(before, Offset)) return false;
            Draw();
            return true;
        }

        /// <summary>The keys of this frame: forward / up arrow / wheel up / stick up go to the top, back / down arrow / wheel down / stick down to the bottom.</summary>
        public bool Tick()
        {
            if (!Scrolls) return false;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float move = 0f;
            if (GameInput.GetAction(InputManager.GameAction.Forward, KeyCode.W) || GameInput.GetKey(KeyCode.UpArrow)) move -= KeySpeed * dt;
            if (GameInput.GetAction(InputManager.GameAction.Back, KeyCode.S) || GameInput.GetKey(KeyCode.DownArrow)) move += KeySpeed * dt;
            float wheel = GameInput.GetAxis(GameInput.AxisScroll); // about 0.1 a notch (sensitivity 0.1)
            move -= wheel * 10f * WheelStep;
            float stick = GameInput.GetAxis(GameInput.AxisMoveY); // a pad: up is plus
            if (Mathf.Abs(stick) > 0.3f) move -= stick * KeySpeed * dt;
            return ScrollBy(move);
        }

        private float Measure(float width)
        {
            TextGenerationSettings settings = Body.GetGenerationSettings(new Vector2(width, 0f));
            return Body.cachedTextGeneratorForLayout.GetPreferredHeight(Body.text, settings) / Body.pixelsPerUnit;
        }

        private static int Horizontal(TextAnchor a) => (int)a % 3;

        private void Draw()
        {
            RectTransform b = Body.rectTransform;
            if (Scrolls) b.anchoredPosition = new Vector2(b.anchoredPosition.x, Offset);
            up.gameObject.SetActive(MoreAbove);
            down.gameObject.SetActive(MoreBelow);
            track.gameObject.SetActive(Scrolls);
            if (!Scrolls) return;
            float length = Mathf.Max(0f, Viewport.rect.height - 80f);
            float share = Mathf.Clamp01(Viewport.rect.height / Mathf.Max(1f, TextHeight));
            float size = Mathf.Max(24f, length * share);
            float at = MaxOffset > 0f ? Offset / MaxOffset : 0f;
            thumb.sizeDelta = new Vector2(thumb.sizeDelta.x, size);
            thumb.anchoredPosition = new Vector2(0f, -(length - size) * at);
        }
    }
}
