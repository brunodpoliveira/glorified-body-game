using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.UI
{
    /// <summary>
    /// The challenge screens of the main menu (round 378; the look and the flow PROPOSED, DEMO_PLAN §13b): CHALLENGE on the main row
    /// opens them in the AC3 frame of the menu screens. Three steps: the MAP (one map now, ACT 1, THE HOSPITAL, with its best runs),
    /// the OUTFIT (bare, guard, heavy armour: the HP, the slots, the best run in it), the LOADOUT (what she carries at the start: the
    /// capsules and the pills, up to the slots of the outfit), then START. The keys: up and down pick a row, left and right take one
    /// less or one more of a drug, Enter takes the row, Escape goes back a step. Built at run time.
    /// </summary>
    public sealed class ChallengeMenuUI : MonoBehaviour
    {
        public enum Step { Map, Outfit, Loadout }

        private Canvas canvas;
        private MenuStyle.MenuFrame frame;
        private RectTransform page;
        private System.Action onClose;
        private Step step = Step.Map;
        private ChallengeMode.Setup setup;
        private readonly List<Button> rows = new List<Button>();
        private readonly Dictionary<Button, DrugType> drugRows = new Dictionary<Button, DrugType>();
        private readonly Dictionary<DrugType, Text> countTexts = new Dictionary<DrugType, Text>();
        private Text slotsText;
        private Button startButton;

        public bool IsVisible => canvas != null && canvas.gameObject.activeSelf;
        public Step Current => step;
        public ChallengeMode.Setup Setup => setup;
        public Canvas Canvas => canvas;
        public int Slots => setup != null ? ChallengeMode.Slots(setup.outfit) : 0;
        /// <summary>A run is loading (START was taken).</summary>
        public bool Starting { get; private set; }

        public void Show(System.Action closed = null)
        {
            onClose = closed;
            if (canvas == null) Build();
            setup = ChallengeMode.Pick.Clone();
            canvas.gameObject.SetActive(true);
            ShowStep(Step.Map);
        }

        public void Close()
        {
            if (canvas != null) canvas.gameObject.SetActive(false);
            System.Action closed = onClose;
            onClose = null;
            closed?.Invoke();
        }

        /// <summary>Escape: one step back; from the map, the main menu.</summary>
        public void Back()
        {
            if (step == Step.Loadout) ShowStep(Step.Outfit);
            else if (step == Step.Outfit) ShowStep(Step.Map);
            else Close();
        }

        public void PickMap(string map)
        {
            setup.map = map;
            ShowStep(Step.Outfit);
        }

        /// <summary>The outfit, then the loadout step. A new outfit starts from its default loadout (the slots full, PROPOSED).</summary>
        public void PickOutfit(string outfitId)
        {
            if (setup.outfit != outfitId || setup.Total > ChallengeMode.Slots(outfitId) || setup.Total == 0)
            {
                setup.outfit = outfitId;
                setup.loadout = ChallengeMode.DefaultLoadout(outfitId);
            }
            ShowStep(Step.Loadout);
        }

        /// <summary>One more (delta 1) or one less (-1) of a drug. False when the slots are full or the count is 0.</summary>
        public bool Change(DrugType type, int delta)
        {
            int now = setup.Count(type);
            if (delta > 0 && setup.Total + delta > Slots) return false;
            if (now + delta < 0) return false;
            setup.loadout[(int)type] = now + delta;
            RefreshLoadout();
            return true;
        }

        /// <summary>START: the run loads (Act1 in the challenge mode).</summary>
        public void StartRun()
        {
            if (Starting) return;
            Starting = true;
            ChallengeMode.Chosen = setup.Clone();
            ChallengeMode.Requested = true;
            Debug.Log($"[ChallengeMenu] START: {setup.map} {setup.outfit} '{setup.Words()}'");
            GameManager.Instance?.LoadLevel(ChallengeMode.Scene);
        }

        private void Update()
        {
            if (!IsVisible || Starting) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Back(); return; }
            EventSystem es = EventSystem.current;
            if (es == null) return;
            if (es.currentSelectedGameObject == null && rows.Count > 0) es.SetSelectedGameObject(rows[0].gameObject);
            GameObject sel = es.currentSelectedGameObject;
            if (step == Step.Loadout && sel != null && sel.TryGetComponent(out Button b) && drugRows.TryGetValue(b, out DrugType type))
            {
                if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Change(type, -1);
                if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Change(type, 1);
            }
        }

        // ── The frame ──────────────────────────────────────────────────────────────────────────────────

        private void Build()
        {
            var canvasObj = new GameObject("ChallengeMenuCanvas");
            canvasObj.transform.SetParent(transform, false);
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            // The Memorial of the main menu under the shade (so a shot of this canvas alone shows the menu as the player sees it).
            Texture2D bgTex = Resources.Load<Texture2D>(MainMenuUI.ArtFolder + "UI_menu_background");
            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(canvasObj.transform, false);
            MenuStyle.Fill((RectTransform)bg.transform, 0f);
            bg.GetComponent<Image>().color = Color.black;
            if (bgTex != null)
            {
                var pic = new GameObject("Picture", typeof(RectTransform), typeof(RawImage));
                pic.transform.SetParent(bg.transform, false);
                MenuStyle.Fill((RectTransform)pic.transform, 0f);
                var raw = pic.GetComponent<RawImage>();
                raw.texture = bgTex;
                raw.raycastTarget = false;
                var fit = pic.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = (float)bgTex.width / bgTex.height;
            }
            var scrim = new GameObject("Overlay", typeof(RectTransform), typeof(Image));
            scrim.transform.SetParent(canvasObj.transform, false);
            MenuStyle.Fill((RectTransform)scrim.transform, 0f);
            scrim.GetComponent<Image>().color = MenuStyle.Scrim;

            Transform safe = RuntimeUIRootUtility.CreateSafeAreaRoot(canvasObj.transform);
            frame = MenuStyle.Frame(safe, "CHALLENGE", "", "COMBAT", "challenge", "");
            canvas.gameObject.SetActive(false);
        }

        private void ShowStep(Step next)
        {
            step = next;
            rows.Clear();
            drugRows.Clear();
            countTexts.Clear();
            startButton = null;
            if (page != null) Destroy(page.gameObject);
            var obj = new GameObject("Step_" + next, typeof(RectTransform));
            obj.transform.SetParent(frame.Content, false);
            page = (RectTransform)obj.transform;
            page.anchorMin = new Vector2(0.5f, 0f);
            page.anchorMax = new Vector2(0.5f, 1f);
            page.pivot = new Vector2(0.5f, 0.5f);
            page.sizeDelta = new Vector2(1260f, 0f);
            var layout = obj.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10;
            layout.padding = new RectOffset(10, 10, 10, 10);
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            switch (next)
            {
                case Step.Map: BuildMap(); break;
                case Step.Outfit: BuildOutfit(); break;
                case Step.Loadout: BuildLoadout(); break;
            }
            WireRows();
            if (EventSystem.current != null && rows.Count > 0) EventSystem.current.SetSelectedGameObject(rows[0].gameObject);
        }

        // ── The steps ──────────────────────────────────────────────────────────────────────────────────

        private void BuildMap()
        {
            frame.Subtitle.text = "1   THE MAP";
            frame.Figure.text = "01";
            frame.Status.text = "ENTER  PICK      ESC  BACK";
            Button act1 = Row(page, 230f, () => PickMap(ChallengeMode.MapId), out RectTransform r);
            Line(r, ChallengeMode.MapName, MenuStyle.Head, 58, MenuStyle.OffWhite, 18f, 70f);
            Line(r, "The whole of act 1: the Hold, the ward, the public floor. Pure combat: every power, no SHORT, every door open.", MenuStyle.Body, 22, MenuStyle.Silver, 96f, 34f);
            Line(r, "The enemies at their posts, the response team in three waves. The clock starts at her first move.", MenuStyle.Body, 22, MenuStyle.Silver, 130f, 34f);
            Line(r, BestLine(ChallengeMode.MapId), MenuStyle.Body, 24, MenuStyle.Green, 176f, 34f);
            rows.Add(act1);
            Spacer(page, 12f);
            rows.Add(Plain(page, "BACK", Close));
        }

        private void BuildOutfit()
        {
            frame.Subtitle.text = $"2   THE OUTFIT   /   {ChallengeMode.MapName}";
            frame.Figure.text = "02";
            frame.Status.text = "ENTER  PICK      ESC  BACK";
            foreach (string id in ChallengeMode.Outfits)
            {
                string outfitId = id;
                OutfitProfile o = OutfitChange.Load(outfitId);
                Button b = Row(page, 128f, () => PickOutfit(outfitId), out RectTransform r);
                Line(r, ChallengeMode.OutfitName(outfitId), MenuStyle.Head, 48, MenuStyle.OffWhite, 12f, 58f);
                string stats = o == null ? "" : $"HP {o.maxHp:0}      SLOTS {o.itemSlots}      SPEED x{o.moveSpeedScale.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}"
                    + (o.armourHp > 0f ? $"      PLATES {o.armourHp:0}" : "") + (o.staggerProof ? "      NO STAGGER" : "");
                Line(r, stats, MenuStyle.Body, 24, MenuStyle.Silver, 66f, 30f);
                ChallengeResult best = ChallengeRecords.Best(setup.map, outfitId);
                Line(r, best != null ? $"BEST   {ChallengeRecords.Clock(best.seconds)}   {best.kills} KILLS   {best.grade}" : "BEST   --", MenuStyle.Body, 22, MenuStyle.Green, 94f, 28f);
                rows.Add(b);
            }
            Spacer(page, 8f);
            rows.Add(Plain(page, "BACK", Back));
        }

        private void BuildLoadout()
        {
            frame.Subtitle.text = $"3   THE LOADOUT   /   {ChallengeMode.OutfitName(setup.outfit)}";
            frame.Status.text = "LEFT RIGHT  LESS / MORE      ENTER  ONE MORE      ESC  BACK";
            slotsText = Words(page, "", 26, MenuStyle.Green, 40f);
            foreach (DrugType type in ChallengeMode.LoadoutTypes)
            {
                DrugType t = type;
                Button b = Row(page, 74f, () => Change(t, 1), out RectTransform r);
                ItemDefinition item = Resources.Load<ItemDefinition>("Items/item_" + t.ToString().ToLowerInvariant());
                Text name = MenuStyle.Words(r, "Name", item != null ? item.displayName : t.ToString().ToUpperInvariant(), MenuStyle.Head, 34, MenuStyle.OffWhite, TextAnchor.MiddleLeft);
                MenuStyle.Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(380f, 60f));
                Text what = MenuStyle.Words(r, "What", DrugLine(t), MenuStyle.Body, 22, MenuStyle.Silver, TextAnchor.MiddleLeft);
                MenuStyle.Place(what.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(420f, 0f), new Vector2(480f, 60f));
                Small(r, "-", new Vector2(-250f, 0f), () => Change(t, -1));
                Text count = MenuStyle.Words(r, "Count", "", MenuStyle.Head, 44, MenuStyle.OffWhite, TextAnchor.MiddleCenter);
                MenuStyle.Place(count.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-130f, 0f), new Vector2(100f, 60f));
                Small(r, "+", new Vector2(-30f, 0f), () => Change(t, 1));
                countTexts[t] = count;
                drugRows[b] = t;
                rows.Add(b);
            }
            Spacer(page, 8f);
            var bar = new GameObject("StartRow", typeof(RectTransform));
            bar.transform.SetParent(page, false);
            LayoutElement barSize = bar.AddComponent<LayoutElement>();
            barSize.preferredHeight = 66f;
            barSize.flexibleHeight = 0f; // a row group that expands its children asks for the free height of the page
            var h = bar.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 24;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            startButton = Plain(bar.transform, "START", StartRun, primary: true);
            Button back = Plain(bar.transform, "BACK", Back);
            rows.Add(startButton);
            rows.Add(back);
            RefreshLoadout();
        }

        private static string DrugLine(DrugType t)
        {
            switch (t)
            {
                case DrugType.Nalcon: return "Fills the BLAST bar (mk_warspite).";
                case DrugType.NalconFire: return "Fills the FIRE bar (mk_erebus).";
                case DrugType.NalconLift: return "Fills the TELEKINESIS bar (mk_orzabal).";
                case DrugType.NalconMind: return "Fills the DOMINATION bar (mk_edgar).";
                case DrugType.DFelon: return "Gives the second wind back.";
                default: return "";
            }
        }

        private void RefreshLoadout()
        {
            if (step != Step.Loadout || slotsText == null) return;
            slotsText.text = $"SLOTS   {setup.Total} / {Slots}          {ChallengeMode.OutfitName(setup.outfit)}";
            frame.Figure.text = $"{setup.Total}/{Slots}";
            foreach (KeyValuePair<DrugType, Text> kv in countTexts)
            {
                int n = setup.Count(kv.Key);
                kv.Value.text = n.ToString();
                kv.Value.color = n > 0 ? MenuStyle.OffWhite : MenuStyle.Dim;
            }
        }

        private static string BestLine(string map)
        {
            var parts = new List<string>();
            foreach (string id in ChallengeMode.Outfits)
            {
                ChallengeResult best = ChallengeRecords.Best(map, id);
                parts.Add($"{ChallengeMode.OutfitName(id)}  {(best != null ? $"{ChallengeRecords.Clock(best.seconds)} {best.grade}" : "--")}");
            }
            return "BEST     " + string.Join("        ", parts);
        }

        // ── The parts ──────────────────────────────────────────────────────────────────────────────────

        /// <summary>A row the player takes: the orange wash when it is selected, its words placed by the caller.</summary>
        private static Button Row(Transform parent, float height, UnityEngine.Events.UnityAction onClick, out RectTransform rect)
        {
            var obj = new GameObject("Row", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            obj.AddComponent<LayoutElement>().preferredHeight = height;
            var b = obj.AddComponent<Button>();
            b.targetGraphic = obj.GetComponent<Image>();
            MenuStyle.Style(b);
            b.onClick.AddListener(onClick);
            rect = (RectTransform)obj.transform;
            return b;
        }

        /// <summary>A line of words in a row, from its top.</summary>
        private static Text Line(RectTransform row, string words, Font font, int size, Color colour, float top, float height)
        {
            Text t = MenuStyle.Words(row, "Line", words, font, size, colour, TextAnchor.MiddleLeft);
            RectTransform r = t.rectTransform;
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.offsetMin = new Vector2(30f, -top - height);
            r.offsetMax = new Vector2(-30f, -top);
            return t;
        }

        private static Text Words(Transform parent, string words, int size, Color colour, float height)
        {
            Text t = MenuStyle.Words(parent, "Words", words, MenuStyle.Head, size, colour, TextAnchor.MiddleCenter);
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            return t;
        }

        private static void Spacer(Transform parent, float height)
        {
            var obj = new GameObject("Spacer", typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            obj.AddComponent<LayoutElement>().preferredHeight = height;
        }

        /// <summary>A plain button (BACK, START): START in deep orange.</summary>
        private static Button Plain(Transform parent, string label, UnityEngine.Events.UnityAction onClick, bool primary = false)
        {
            var obj = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            var le = obj.AddComponent<LayoutElement>();
            le.preferredHeight = 58f;
            le.preferredWidth = 360f;
            var b = obj.AddComponent<Button>();
            b.targetGraphic = obj.GetComponent<Image>();
            MenuStyle.Style(b);
            if (primary)
            {
                ColorBlock c = b.colors;
                c.normalColor = MenuStyle.OrangeDeep;
                c.highlightedColor = MenuStyle.Orange;
                c.selectedColor = MenuStyle.Orange;
                b.colors = c;
            }
            b.onClick.AddListener(onClick);
            Text t = MenuStyle.Words(obj.transform, "Text", label, MenuStyle.Head, 30, MenuStyle.OffWhite, TextAnchor.MiddleCenter);
            MenuStyle.Fill(t.rectTransform, 0f);
            return b;
        }

        /// <summary>A small - or + for the mouse, at the right end of a loadout row (the keys use left and right).</summary>
        private static void Small(RectTransform row, string label, Vector2 at, UnityEngine.Events.UnityAction onClick)
        {
            var obj = new GameObject("Btn_" + (label == "+" ? "More" : "Less"), typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(row, false);
            MenuStyle.Place((RectTransform)obj.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), at, new Vector2(64f, 52f));
            var b = obj.AddComponent<Button>();
            b.targetGraphic = obj.GetComponent<Image>();
            MenuStyle.Style(b);
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(onClick);
            Text t = MenuStyle.Words(obj.transform, "Text", label, MenuStyle.Head, 40, MenuStyle.OffWhite, TextAnchor.MiddleCenter);
            MenuStyle.Fill(t.rectTransform, 0f);
        }

        /// <summary>Up and down go through the rows (it wraps). START and BACK sit side by side: left and right between them.</summary>
        private void WireRows()
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var nav = new Navigation { mode = Navigation.Mode.Explicit };
                nav.selectOnUp = rows[(i + rows.Count - 1) % rows.Count];
                nav.selectOnDown = rows[(i + 1) % rows.Count];
                if (startButton != null && (rows[i] == startButton || i == rows.Count - 1))
                {
                    Button other = rows[i] == startButton ? rows[rows.Count - 1] : startButton;
                    nav.selectOnLeft = other;
                    nav.selectOnRight = other;
                }
                rows[i].navigation = nav;
            }
        }
    }
}
