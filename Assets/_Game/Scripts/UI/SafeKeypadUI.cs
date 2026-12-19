using UnityEngine;
using UnityEngine.UI;
using GlorifiedBody.Interaction;
using GlorifiedBody.Systems;

namespace GlorifiedBody.UI
{
    /// <summary>
    /// The keypad of the desk safe (DeskSafe; DEMO_PLAN §5.2b, CANON rounds 766 to 770 and 783): nine round brass keys,
    /// three by three, each with its digit (1 2 3 on the top row, 7 8 9 on the bottom row; round 783: no digit plate).
    /// It stops the world as a log does (GameState.Reading). The walk and turn keys move the cursor on the grid, the
    /// Interact key presses the key under the cursor. After four presses the safe tries the code: the right one opens it
    /// and the keypad closes, a wrong one buzzes and the presses clear. Backspace clears. The Inventory key or Escape
    /// closes it. The number keys of the keyboard do nothing.
    /// </summary>
    public sealed class SafeKeypadUI : MonoBehaviour
    {
        public const float CloseAfterSeconds = 1.2f;

        public static SafeKeypadUI Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.open;

        public DeskSafe Safe { get; private set; }
        /// <summary>The key under the cursor: 0 to 8, row by row from the top left.</summary>
        public int Cursor { get; private set; } = 4;
        /// <summary>The digits pressed so far.</summary>
        public string Pressed { get; private set; } = "";
        public string Message { get; private set; } = "";

        private bool open, closeRequested;
        private int openFrame;
        private float closeAt = -1f;
        private GameObject panel;
        private readonly Image[] keys = new Image[9];
        private Text pressedText, messageText, hintText;

        private static readonly Color Brass = new Color(0.72f, 0.6f, 0.32f), BrassLit = new Color(1f, 0.9f, 0.55f), BrassDark = new Color(0.3f, 0.24f, 0.12f);

        /// <summary>The digit of a key place: 1 2 3 on the top row, 7 8 9 on the bottom row.</summary>
        public static int DigitAt(int place) => place + 1;

        /// <summary>Opens the keypad on the safe. False when the game is not playing.</summary>
        public static bool Open(DeskSafe safe)
        {
            GameManager gm = GameManager.Instance;
            if (safe == null || gm == null || IsOpen || !gm.BeginReading()) return false;
            if (Instance == null) Instance = new GameObject("[SafeKeypad]").AddComponent<SafeKeypadUI>();
            Instance.Show(safe);
            return true;
        }

        private void Show(DeskSafe safe)
        {
            if (panel == null) Build();
            Safe = safe;
            Cursor = 4;
            Pressed = "";
            Message = "";
            closeAt = -1f;
            closeRequested = false;
            open = true;
            openFrame = Time.frameCount;
            panel.SetActive(true);
            GlorifiedBody.Audio.Sfx.Ui(GlorifiedBody.Audio.Sfx.UiOpen);
            Draw();
        }

        /// <summary>Closes the keypad and lets the world run again.</summary>
        public void Close()
        {
            if (!open) return;
            open = false;
            Safe = null;
            if (panel != null) panel.SetActive(false);
            GameManager.Instance?.EndReading();
        }

        /// <summary>Presses the key at a place (0 to 8). The fourth press tries the code. True when the safe opened.</summary>
        public bool Press(int place)
        {
            if (Safe == null || closeAt > 0f) return false;
            Cursor = Mathf.Clamp(place, 0, 8);
            Pressed += (char)('0' + DigitAt(Cursor));
            Message = "";
            bool opened = false;
            if (Pressed.Length >= Safe.code.Length)
            {
                opened = Safe.TryCode(Pressed);
                Message = opened ? "The bolt draws back." : "A dull buzz. Nothing else.";
                if (opened) closeAt = Time.realtimeSinceStartup + CloseAfterSeconds;
                else Pressed = "";
            }
            else GlorifiedBody.Audio.Sfx.Ui(GlorifiedBody.Audio.Sfx.UiMove);
            Draw();
            return opened;
        }

        private void Update()
        {
            if (!open || Time.frameCount == openFrame) return;
            if (closeAt > 0f)
            {
                if (Time.realtimeSinceStartup >= closeAt) Close();
                return;
            }
            GameManager gm = GameManager.Instance;
            if (gm == null || !gm.IsReading) { Close(); return; }

            if (GameInput.GetActionDown(InputManager.GameAction.Forward, KeyCode.W)) Move(0, -1);
            if (GameInput.GetActionDown(InputManager.GameAction.Back, KeyCode.S)) Move(0, 1);
            if (GameInput.GetActionDown(InputManager.GameAction.TurnLeft, KeyCode.A)) Move(-1, 0);
            if (GameInput.GetActionDown(InputManager.GameAction.TurnRight, KeyCode.D)) Move(1, 0);
            if (Input.GetKeyDown(KeyCode.Backspace)) { Pressed = ""; Message = ""; Draw(); }
            if (GameInput.GetActionDown(InputManager.GameAction.Interact, KeyCode.E)) Press(Cursor);
            else if (GameInput.GetActionDown(InputManager.GameAction.Inventory, KeyCode.I) || Input.GetKeyDown(KeyCode.Escape))
            {
                GlorifiedBody.Audio.Sfx.Ui(GlorifiedBody.Audio.Sfx.UiClose);
                closeRequested = true;
            }
        }

        // The close waits for the end of the frame: the inventory screen and the pause read the same key in this frame.
        private void LateUpdate()
        {
            if (!closeRequested) return;
            closeRequested = false;
            Close();
        }

        private void Move(int dx, int dy)
        {
            int x = Mathf.Clamp(Cursor % 3 + dx, 0, 2), y = Mathf.Clamp(Cursor / 3 + dy, 0, 2);
            Cursor = y * 3 + x;
            Draw();
        }

        private void Draw()
        {
            if (pressedText == null) return;
            for (int i = 0; i < 9; i++) keys[i].color = i == Cursor ? BrassLit : Brass;
            int length = Safe != null ? Safe.code.Length : 4;
            var line = new System.Text.StringBuilder();
            for (int i = 0; i < length; i++) line.Append(i < Pressed.Length ? "● " : "○ ");
            pressedText.text = line.ToString().TrimEnd();
            messageText.text = Message;
            hintText.text = $"{Key(InputManager.GameAction.Forward)} {Key(InputManager.GameAction.TurnLeft)} {Key(InputManager.GameAction.Back)} {Key(InputManager.GameAction.TurnRight)}  move      {Key(InputManager.GameAction.Interact)}  press      Backspace  clear      {Key(InputManager.GameAction.Inventory)}  close";
        }

        private static string Key(InputManager.GameAction action)
        {
            KeyCode key = InputManager.Instance != null ? InputManager.Instance.GetKey(action) : KeyCode.None;
            return key == KeyCode.None ? action.ToString() : InputManager.GetKeyDisplayName(key);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (open) GameManager.Instance?.EndReading();
        }

        // ── Build ─────────────────────────────────────────────────────

        private void Build()
        {
            var root = new GameObject("SafeKeypadCanvas", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            // A device in the world, as the terminal keypad: a dark plate with a brass edge. GREYBOX: squares for the keys.
            Image plate = MenuStyle.Plate(root.transform, "Panel", new Color(0.04f, 0.035f, 0.03f, 0.96f), new Color(Brass.r, Brass.g, Brass.b, 0.9f));
            panel = plate.gameObject;
            RectTransform rect = plate.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(620f, 820f);

            pressedText = MakeText(panel.transform, "Pressed", 54, BrassLit, new Vector2(0f, 330f), new Vector2(560f, 70f));
            const float size = 130f, gap = 22f;
            for (int i = 0; i < 9; i++)
            {
                int x = i % 3, y = i / 3;
                Image key = MenuStyle.Plate(panel.transform, "Key_" + i, Brass, BrassDark, 2f);
                RectTransform k = key.rectTransform;
                k.anchorMin = k.anchorMax = k.pivot = new Vector2(0.5f, 0.5f);
                k.sizeDelta = new Vector2(size, size);
                k.anchoredPosition = new Vector2((x - 1) * (size + gap), 190f - y * (size + gap));
                keys[i] = key;
                // Round 783: the digit on its key.
                MakeText(key.transform, "Digit", 64, new Color(0.1f, 0.075f, 0.03f), Vector2.zero, new Vector2(size, size)).text = DigitAt(i).ToString();
            }
            messageText = MakeText(panel.transform, "Message", 26, MenuStyle.OffWhite, new Vector2(0f, -335f), new Vector2(580f, 40f));
            messageText.font = MenuStyle.Body;
            hintText = MakeText(panel.transform, "Keys", 18, new Color(Brass.r, Brass.g, Brass.b, 0.85f), new Vector2(0f, -380f), new Vector2(600f, 30f));
            hintText.font = MenuStyle.Body;
            panel.SetActive(false);
        }

        private static Text MakeText(Transform parent, string name, int size, Color colour, Vector2 position, Vector2 box)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = box;
            var text = obj.AddComponent<Text>();
            text.font = MenuStyle.Head;
            text.fontSize = size;
            text.fontStyle = FontStyle.Normal;
            text.color = colour;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }
    }
}
