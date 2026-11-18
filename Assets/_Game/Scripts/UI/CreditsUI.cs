using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GlorifiedBody.UI
{
    /// <summary>
    /// The credits (Bruno, 2026-11-17): pages in the AC3 frame. STAFF (the team and the thanks), MODELS (the artists of
    /// the stock models), REFERENCES (Lusso's reference photographs), AI (the AI tools, for the Steam AI disclosure),
    /// TOOLS (the other tools and assets). Each page is a text file of Resources/Credits, written by
    /// tools/credits_build.py. A/D, the arrow keys or PREV and NEXT turn the pages; W/S, the arrows or the wheel scroll a
    /// long page; Escape closes. Usable from the main menu and the pause menu.
    /// </summary>
    public class CreditsUI : MonoBehaviour
    {
        public const string Folder = "Credits/";
        private static readonly string[] PageFiles = { "1_staff", "2_models", "3_references", "4_ai", "5_tools" };
        private static readonly string[] PageNames = { "STAFF", "MODELS", "REFERENCES", "AI", "TOOLS" };

        private Canvas canvas;
        private bool isBuilt;
        private Action onCloseCallback;
        private Button backBtn, prevBtn, nextBtn;
        private MenuStyle.MenuFrame frame;
        private ScrollRect scroll;
        private RectTransform content;
        private Text pageLabel;
        private int page;
        private readonly List<string>[] pages = new List<string>[PageFiles.Length];

        public bool IsVisible => canvas != null && canvas.gameObject.activeSelf;
        public Canvas Canvas => canvas;
        public int PageCount => PageFiles.Length;
        public int Page => page;
        public string PageName => PageNames[page];
        /// <summary>The words of the page shown (for the tests).</summary>
        public string PageText => pages[page] == null ? "" : string.Join("\n", pages[page]);

        void Start()
        {
            BuildUI();
            Hide();
        }

        public void Show(Action onClose = null)
        {
            if (!isBuilt) BuildUI();
            onCloseCallback = onClose;
            canvas.gameObject.SetActive(true);
            ShowPage(0);
            var es = EventSystem.current;
            if (es != null && nextBtn != null) es.SetSelectedGameObject(nextBtn.gameObject);
        }

        public void Hide()
        {
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        private void OnBackClicked()
        {
            Hide();
            onCloseCallback?.Invoke();
            onCloseCallback = null;
        }

        void Update()
        {
            if (!IsVisible) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { OnBackClicked(); return; }
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) Turn(1);
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) Turn(-1);
            float s = 0f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) s += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) s -= 1f;
            if (s != 0f && scroll != null && content.rect.height > 1f)
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + s * Time.unscaledDeltaTime * 900f / content.rect.height);
        }

        public void Turn(int step) => ShowPage((page + step + PageFiles.Length) % PageFiles.Length);

        /// <summary>Shows page i (0 to PageCount - 1) from its top.</summary>
        public void ShowPage(int i)
        {
            if (!isBuilt) BuildUI();
            page = Mathf.Clamp(i, 0, PageFiles.Length - 1);
            pages[page] ??= Load(PageFiles[page]);
            for (int c = content.childCount - 1; c >= 0; c--) Destroy(content.GetChild(c).gameObject);
            content.DetachChildren();
            foreach (string line in pages[page]) AddLine(line);
            frame.Subtitle.text = "GLORIFIED  /  " + PageNames[page];
            frame.Caption.text = PageNames[page];
            pageLabel.text = $"{page + 1} / {PageFiles.Length}   {PageNames[page]}";
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            scroll.verticalNormalizedPosition = 1f;
        }

        private static List<string> Load(string file)
        {
            var t = Resources.Load<TextAsset>(Folder + file);
            var lines = new List<string>(t != null ? t.text.Replace("\r", "").Split('\n') : new[] { "# MISSING", "Run tools/credits_build.py." });
            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            for (int i = 0; i < lines.Count; i++) lines[i] = lines[i].Replace("{version}", Application.version);
            return lines;
        }

        // ── The markup: "# TITLE", "## title", "* name", "- line", "" a gap, else prose ──

        private void AddLine(string line)
        {
            if (line.Length == 0) { Spacer(6); return; }
            if (line.StartsWith("## ")) { Label(line.Substring(3).ToUpperInvariant(), MenuStyle.Head, 19, MenuStyle.Silver, TextAnchor.MiddleLeft, 24); return; }
            if (line.StartsWith("# "))
            {
                Spacer(2);
                MenuStyle.HeadText(Label(line.Substring(2), MenuStyle.Head, 24, MenuStyle.Blue, TextAnchor.MiddleLeft, 30), MenuStyle.Blue);
                return;
            }
            if (line.StartsWith("* ")) { Label(line.Substring(2), MenuStyle.Names, 22, MenuStyle.OffWhite, TextAnchor.MiddleLeft, 26); return; }
            if (line.StartsWith("- ")) { Label(line.Substring(2), MenuStyle.Body, 18, MenuStyle.OffWhite, TextAnchor.UpperLeft, -1); return; }
            Label(line, MenuStyle.Prose, 21, MenuStyle.Silver, TextAnchor.UpperLeft, -1);
        }

        private Text Label(string words, Font font, int size, Color colour, TextAnchor anchor, float height)
        {
            var obj = new GameObject("Line", typeof(RectTransform));
            obj.transform.SetParent(content, false);
            var le = obj.AddComponent<LayoutElement>();
            le.preferredHeight = height; // -1: the wrapped text sets its own height
            var t = obj.AddComponent<Text>();
            t.text = words;
            t.font = font;
            t.fontSize = size;
            t.color = colour;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private void Spacer(float h)
        {
            var obj = new GameObject("Gap", typeof(RectTransform));
            obj.transform.SetParent(content, false);
            obj.AddComponent<LayoutElement>().preferredHeight = h;
        }

        // ── Construction ──

        private void BuildUI()
        {
            if (isBuilt) return;
            GameObject canvasObj = new GameObject("CreditsCanvas");
            canvasObj.transform.SetParent(transform);
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 115;
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var esObj = new GameObject("EventSystem");
                esObj.AddComponent<EventSystem>();
                esObj.AddComponent<StandaloneInputModule>();
            }

            var overlay = Element("Overlay", canvasObj.transform);
            MenuStyle.Fill(overlay, 0f);
            overlay.gameObject.AddComponent<Image>().color = MenuStyle.Scrim;

            Transform safeAreaRoot = RuntimeUIRootUtility.CreateSafeAreaRoot(canvasObj.transform);
            frame = MenuStyle.Frame(safeAreaRoot, "CREDITS", "GLORIFIED  /  STAFF", "CREDITS", "credits", "A / D  PAGE    W / S  SCROLL    ESC  BACK");

            // The scrolling page: a viewport over the content, which grows with its lines.
            var view = Element("Viewport", frame.Content);
            MenuStyle.Fill(view, 0f);
            view.offsetMin = new Vector2(40f, 84f);
            view.offsetMax = new Vector2(-40f, -16f);
            view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f); // takes the wheel
            content = Element("Page", view);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 2f;
            layout.padding = new RectOffset(8, 24, 4, 24);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            // The page row: PREV, the page, NEXT, BACK.
            var row = Element("PageRow", frame.Content);
            row.anchorMin = new Vector2(0f, 0f);
            row.anchorMax = new Vector2(1f, 0f);
            row.pivot = new Vector2(0.5f, 0f);
            row.offsetMin = new Vector2(40f, 16f);
            row.offsetMax = new Vector2(-40f, 72f);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 16f;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            prevBtn = MakeButton(row, "PREV", () => Turn(-1), 200f);
            pageLabel = MakePageLabel(row);
            nextBtn = MakeButton(row, "NEXT", () => Turn(1), 200f);
            backBtn = MakeButton(row, "BACK", OnBackClicked, 200f);
            var nav = new Navigation { mode = Navigation.Mode.Horizontal };
            prevBtn.navigation = nav;
            nextBtn.navigation = nav;
            backBtn.navigation = nav;
            isBuilt = true;
        }

        private static Text MakePageLabel(RectTransform row)
        {
            var obj = Element("PageLabel", row);
            obj.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var t = obj.gameObject.AddComponent<Text>();
            t.font = MenuStyle.Head;
            t.fontSize = 26;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = MenuStyle.Silver;
            t.raycastTarget = false;
            return t;
        }

        private static Button MakeButton(RectTransform parent, string label, UnityEngine.Events.UnityAction onClick, float width)
        {
            var obj = Element("Btn_" + label, parent);
            obj.gameObject.AddComponent<LayoutElement>().preferredWidth = width;
            obj.gameObject.AddComponent<Image>();
            var btn = obj.gameObject.AddComponent<Button>();
            MenuStyle.Style(btn);
            btn.onClick.AddListener(onClick);
            var txt = Element("Text", obj).gameObject.AddComponent<Text>();
            MenuStyle.Fill(txt.rectTransform, 0f);
            txt.text = label;
            txt.fontSize = 26;
            txt.alignment = TextAnchor.MiddleCenter;
            MenuStyle.HeadText(txt, MenuStyle.OffWhite);
            return btn;
        }

        private static RectTransform Element(string name, Transform parent)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            return (RectTransform)obj.transform;
        }
    }
}
