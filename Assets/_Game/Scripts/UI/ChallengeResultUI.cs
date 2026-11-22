using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.UI
{
    /// <summary>
    /// The result of a challenge run (round 378, the look PROPOSED): the AC3 frame of the menu screens, CLEAR or DOWN on the header
    /// plate, the grade as its big figure. The body: the time, the kills, the damage taken, the MK used, the grade, and the best of
    /// the map in this outfit. RETRY runs it again (the same outfit and loadout), QUIT goes back to the challenge screens. It shows
    /// when the run ended and the game stopped (the death beat, or the last kill).
    /// </summary>
    public sealed class ChallengeResultUI : MonoBehaviour
    {
        private Canvas canvas;
        private Button retry;
        private readonly Dictionary<string, Text> values = new Dictionary<string, Text>();

        public bool IsVisible => canvas != null && canvas.gameObject.activeSelf;
        public Canvas Canvas => canvas;

        /// <summary>The value of a row on screen (tests): "TIME", "KILLS", "DAMAGE TAKEN", "MK USED", "GRADE", "BEST".</summary>
        public string Value(string row) => values.TryGetValue(row, out Text t) ? t.text : "";

        private void Update()
        {
            ChallengeRun run = ChallengeRun.Instance;
            GameManager gm = GameManager.Instance;
            bool show = run != null && run.Finished && run.Result != null && gm != null && (gm.IsGameOver || gm.IsLevelComplete);
            if (show && !IsVisible) Show(run);
            else if (!show && IsVisible) canvas.gameObject.SetActive(false);
            if (!IsVisible) return;
            if (Input.GetKeyDown(KeyCode.Escape)) ChallengeRun.Quit();
            EventSystem es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject == null && retry != null) es.SetSelectedGameObject(retry.gameObject);
        }

        private void Show(ChallengeRun run)
        {
            if (canvas != null) Destroy(canvas.gameObject);
            values.Clear();
            Build(run);
            canvas.gameObject.SetActive(true);
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(retry.gameObject);
        }

        private void Build(ChallengeRun run)
        {
            ChallengeResult r = run.Result;
            var canvasObj = new GameObject("ChallengeResultCanvas");
            canvasObj.transform.SetParent(transform, false);
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;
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

            var scrim = new GameObject("Overlay", typeof(RectTransform), typeof(Image));
            scrim.transform.SetParent(canvasObj.transform, false);
            MenuStyle.Fill((RectTransform)scrim.transform, 0f);
            scrim.GetComponent<Image>().color = MenuStyle.Scrim;

            Transform safe = RuntimeUIRootUtility.CreateSafeAreaRoot(canvasObj.transform);
            string subtitle = $"{ChallengeMode.MapName}   /   {ChallengeMode.OutfitName(r.outfit)}";
            MenuStyle.MenuFrame frame = MenuStyle.Frame(safe, r.cleared ? "CLEAR" : "DOWN", subtitle, "RESULT", "challenge", "ENTER  RETRY      ESC  QUIT");
            frame.Figure.text = r.grade;
            frame.Caption.text = "CHALLENGE";

            var panel = new GameObject("ResultPanel", typeof(RectTransform));
            panel.transform.SetParent(frame.Content, false);
            var panelRect = (RectTransform)panel.transform;
            panelRect.anchorMin = new Vector2(0.5f, 0f);
            panelRect.anchorMax = new Vector2(0.5f, 1f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(1100f, 0f);
            var layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8;
            layout.padding = new RectOffset(10, 10, 14, 10);
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            Row(panel.transform, "TIME", ChallengeRecords.Clock(r.seconds), MenuStyle.OffWhite);
            Row(panel.transform, "KILLS", $"{r.kills} / {r.enemies}", MenuStyle.OffWhite);
            Row(panel.transform, "DAMAGE TAKEN", $"{r.damage:0} HP", MenuStyle.OffWhite);
            Row(panel.transform, "MK USED", $"{r.mk:0}", MenuStyle.OffWhite);
            Row(panel.transform, "GRADE", r.grade, r.cleared ? MenuStyle.Green : MenuStyle.Orange);
            ChallengeResult best = run.NewBest ? r : run.PreviousBest;
            string bestWords = run.NewBest ? "NEW BEST" : best != null ? $"{ChallengeRecords.Clock(best.seconds)}   {best.kills} KILLS   {best.grade}{(best.cleared ? "" : "   (DOWN)")}" : "--";
            Row(panel.transform, "BEST", bestWords, run.NewBest ? MenuStyle.Green : MenuStyle.Silver);

            var gap = new GameObject("Gap", typeof(RectTransform));
            gap.transform.SetParent(panel.transform, false);
            gap.AddComponent<LayoutElement>().preferredHeight = 14f;
            var buttons = new GameObject("Buttons", typeof(RectTransform));
            buttons.transform.SetParent(panel.transform, false);
            LayoutElement buttonsSize = buttons.AddComponent<LayoutElement>();
            buttonsSize.preferredHeight = 64f;
            buttonsSize.flexibleHeight = 0f; // a row group that expands its children asks for the free height of the panel
            var row = buttons.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 24;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            retry = Button(buttons.transform, "RETRY", ChallengeRun.Retry, true);
            Button quit = Button(buttons.transform, "QUIT", ChallengeRun.Quit, false);
            var nav = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = quit, selectOnLeft = quit };
            retry.navigation = nav;
            quit.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = retry, selectOnLeft = retry };
        }

        private void Row(Transform parent, string name, string value, Color colour)
        {
            var obj = new GameObject("Row_" + name.Replace(" ", "_"), typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            obj.AddComponent<LayoutElement>().preferredHeight = 62f;
            Image back = obj.GetComponent<Image>();
            back.sprite = MenuStyle.RoundFill;
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 2.5f;
            back.color = MenuStyle.Well;
            back.raycastTarget = false;
            Text label = MenuStyle.Words(obj.transform, "Label", name, MenuStyle.Head, 34, MenuStyle.Silver, TextAnchor.MiddleLeft);
            MenuStyle.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(420f, 56f));
            Text v = MenuStyle.Words(obj.transform, "Value", value, MenuStyle.Head, 40, colour, TextAnchor.MiddleRight);
            MenuStyle.Place(v.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-30f, 0f), new Vector2(640f, 56f));
            values[name] = v;
        }

        private static Button Button(Transform parent, string label, UnityEngine.Events.UnityAction onClick, bool primary)
        {
            var obj = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            var le = obj.AddComponent<LayoutElement>();
            le.preferredWidth = 360f;
            le.preferredHeight = 60f;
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
    }
}
