using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;

namespace GlorifiedBody.UI
{
    /// <summary>
    /// The HUD, the Crown's readout (round 4), in the look of the Ace Combat 3 flight HUD (round 254): thin green lines
    /// and numbers, no panels, the round 129 fonts. The bars at the bottom left (HP, the MK of the selected power,
    /// SHORT, the level and the exp over them), the power list at the bottom right, the charge circle over the target,
    /// the telegraph, the SHORT warning. Built in code like the menus. A proposal for Bruno's concept.
    /// The hide rule (rounds 231 and 254): the readout fades out HideSeconds after the last reason to show (combat, a
    /// bar at its warning level, a bar change from an item, a power, damage, a feed or a level up).
    /// </summary>
    public static class PlayerHudFlags
    {
        public const string CrownGone = "demo_crown_gone", ReadoutOn = "demo_readout_on";
    }

    public sealed class PlayerHud : MonoBehaviour
    {
        private Canvas canvas;
        private RectTransform canvasRect;
        private Image hpFill;
        private Image mkFill;
        private Text mkLabel;
        private Text boostText;
        public bool BoostShown => boostText != null && boostText.enabled;
        /// <summary>The HUD is on screen, and its HP row (the tests).</summary>
        public bool Shown => canvas != null && canvas.enabled;
        public bool HpShown => hpFill != null && hpFill.transform.parent.gameObject.activeSelf;
        /// <summary>The charge circle on screen, and its place in the canvas (the tests).</summary>
        public bool ChargeShown => ringRect != null && ringRect.gameObject.activeSelf;
        public Vector2 ChargeAt => ringRect != null ? ringRect.anchoredPosition : Vector2.zero;
        /// <summary>A world point in the HUD canvas, as the charge circle places it (the tests).</summary>
        public bool CanvasPoint(Vector3 world, out Vector2 local)
        {
            local = Vector2.zero;
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 screen = cam.WorldToScreenPoint(world);
            return screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out local);
        }
        private Text hpLabel;
        private Image shortFill;
        private GameObject[] shortRow; // the SHORT label, track and number: hidden with mk_sargon (round 322)
        private GameObject[] mkRow; // the MK track and number: hidden for a power with no bar (mk_sargon, mk_estate)
        /// <summary>The MK bar of the selected power is on the HUD (the tests): not for mk_sargon or mk_estate.</summary>
        public bool MkBarShown => mkRow != null && mkRow[0].activeInHierarchy;
        /// <summary>The SHORT bar is on the HUD (the tests): not with mk_sargon.</summary>
        public bool ShortBarShown => shortRow != null && shortRow[0].activeInHierarchy;
        private Text hpValue, mkValue, shortValue;
        // The power symbols (round 257): one square symbol for each power, in its capsule's colour, at the bottom right.
        private sealed class PowerSlot
        {
            public RectTransform Root;
            public Image Plate;
            public RawImage Icon;
            public Text Key;
        }
        private readonly List<PowerSlot> powerSlots = new List<PowerSlot>();
        private RectTransform ruleRect; // the rule over the power list: four slots wide, five with mk_sargon
        private static readonly string[] PowerIconNames = { "warspite", "erebus", "orzabal", "edgar", "sargon", "estate" }; // by PowerKind
        public const string PowerIconFolder = "UI/Hud/UI_power_";
        private const float SymbolSelected = 56f;
        private const float SymbolOther = 44f;
        private const float SlotWidth = 66f;
        /// <summary>How many power symbols show now, and the power of the bright one (the tests).</summary>
        public int PowerSymbolsShown { get; private set; }
        public PowerKind SelectedSymbol { get; private set; }

        // The plates (round 257): a dark see-through plate behind each word of the HUD, so the scene does not hide it.
        public static readonly Color PlateColour = new Color(0f, 0f, 0f, 0.58f);
        private const float PlatePad = 6f;
        private readonly List<KeyValuePair<Text, RectTransform>> plates = new List<KeyValuePair<Text, RectTransform>>();
        /// <summary>The words on screen with a plate behind them now (the tests).</summary>
        public int PlatesShown { get; private set; }
        /// <summary>The words of the SHORT banner now, empty when it does not show (the tests).</summary>
        public string ShortBannerShown => shortText != null && shortText.gameObject.activeInHierarchy ? shortText.text : "";
        /// <summary>The words of the three warnings show now (the tests: no blink).</summary>
        public bool WarningWordsShown => hpWarningText != null && hpWarningText.isActiveAndEnabled && nalconWarningText.isActiveAndEnabled && shortWarningText.isActiveAndEnabled;
        private Text noticeText;
        private Text orderText;
        private Text shortText;
        private Image chargeRing;
        private RectTransform ringRect;
        private Sprite white;
        private Sprite ringSprite;
        private Sprite arrowSprite;

        // The enemy telegraph (Bruno, 2026-10-20): the circle is drawn here, over the locked aim point (her), so a
        // fixed camera that hides the shooter still shows the heads-up. An arrow at the screen edge points at a
        // shooter outside the frame while it aims or telegraphs.
        private const int MaxThreats = 8; // the dining hall: six soldiers and the armour (2026-11-16)
        private readonly List<RectTransform> threatRings = new List<RectTransform>();
        private readonly List<Image> threatRingImages = new List<Image>();
        private readonly List<RectTransform> threatArrows = new List<RectTransform>();
        private readonly List<Image> threatArrowImages = new List<Image>();

        // The attack icons (Bruno, 2026-10-24: "an ui symbol for the attack that will come", also when the enemy is
        // off-screen, so the player has time for a counterplay). One icon next to each circle (from the laser on),
        // one next to each edge arrow. Pistol, rifle with three dots (the burst), grenade, a starburst (melee), a
        // cloud (gas), a rocket.
        private const float IconSize = 44f;
        private readonly List<RectTransform> threatIcons = new List<RectTransform>();
        private readonly List<Image> threatIconImages = new List<Image>();
        private readonly List<RectTransform> arrowIcons = new List<RectTransform>();
        private readonly List<Image> arrowIconImages = new List<Image>();
        private readonly Dictionary<DummyShooter.Attack, Sprite> attackIcons = new Dictionary<DummyShooter.Attack, Sprite>();

        public int ActiveThreatRings { get; private set; }
        public int ActiveThreatArrows { get; private set; }
        public int ActiveThreatIcons { get; private set; }
        /// <summary>The attack kinds the HUD shows now, next to circles and arrows (tests read it).</summary>
        public readonly List<DummyShooter.Attack> ShownAttacks = new List<DummyShooter.Attack>();
        public static Sprite IconFor(PlayerHud hud, DummyShooter.Attack attack) => hud.attackIcons.TryGetValue(attack, out Sprite s) ? s : null;

        // The bar warnings (Bruno, 2026-10-20): low HP, low NALCON, high SHORT. Each one is an icon shape, an
        // exclamation mark and a word, so a colorblind player reads it, plus one series of three beeps when it
        // first triggers (DOOM 2016 style), not again until it clears and triggers again. Thresholds PROPOSED.
        public const float LowHpFraction = 0.25f;
        public const float LowNalconFraction = 0.25f;
        private const float RowHeight = 34f;

        // The flight look (round 254: "Bar colours, thin lines"): the lines, the labels and the numbers in green, HP red,
        // MK in the capsule's colour, SHORT yellow (red when full).
        private static Color LineColour => MenuStyle.Green;
        private static readonly Color LineDim = new Color(0.22f, 0.89f, 0.48f, 0.38f);
        /// <summary>The quarter ticks over the fill: off-white, so they show on red, white, yellow and the empty track.</summary>
        private static readonly Color TickColour = new Color(0.95f, 0.94f, 0.9f, 0.95f);
        private static readonly Color HpColour = new Color(0.92f, 0.2f, 0.18f);
        private static readonly Color ShortColour = new Color(1f, 0.85f, 0.2f);
        private static readonly Color ShortFullColour = new Color(1f, 0.3f, 0.2f);
        private const float LabelWidth = 124f;
        private const float TrackWidth = 300f;
        private const float ValueX = LabelWidth + TrackWidth + 10f;

        // The hide rule (round 254): 10 s, a 0.3 s fade (PROPOSED).
        public const float HideSeconds = 10f;
        public const float FadeSeconds = 0.3f;
        public const string NoMapInCombat = "NO MAP IN COMBAT";
        private CanvasGroup readout;
        private float showUntil = -1f;
        private bool primed;
        private float lastHp, lastShort;
        private readonly float[] lastMk = new float[4];
        private int lastExp, lastLevel, lastDrugs;
        private PowerKind lastSelected;
        /// <summary>The readout should be on screen now (it fades to it). The tests read it.</summary>
        public bool ReadoutShown { get; private set; } = true;
        /// <summary>The alpha of the readout now (0 hidden, 1 shown).</summary>
        public float ReadoutAlpha => readout != null ? readout.alpha : 0f;
        /// <summary>The last reason the readout showed: combat, short, low_hp, low_mk, high_short, brain, charge, hp, mk, short_bar, exp, power, item, start, wake.</summary>
        public string ShowReason { get; private set; } = "";
        /// <summary>Seconds of the readout left before it starts to fade.</summary>
        public float ShowSecondsLeft => Mathf.Max(0f, showUntil - Time.time);

        /// <summary>Shows the readout again for HideSeconds (the bot before a shot, a script).</summary>
        public void Wake(string why = "wake")
        {
            showUntil = Time.time + HideSeconds;
            ShowReason = why;
        }

        /// <summary>Hides the readout now, as if its time ran out (the bot's shot of the hidden state). A reason to show brings it back.</summary>
        public void Sleep()
        {
            showUntil = Time.time - 1f;
            ReadoutShown = false;
            if (readout != null) readout.alpha = 0f;
        }

        private static string sayWords = "";
        private static float sayAt = -100f;

        /// <summary>A refusal from outside the powers, in the notice line for NoticeSeconds ("NO MAP IN COMBAT").</summary>
        public static void Say(string words)
        {
            sayWords = words;
            sayAt = Time.time;
        }
        private const int ShortRow = 2;
        private static readonly string[] MkNames = { "WARSPITE", "EREBUS", "ORZABAL", "EDGAR", "SARGON", "ESTATE" }; // by PowerKind
        // The colours of the capsules (ItemAssets). mk_sargon has no capsule: the yellow of the SHORT bar (round 322). mk_estate:
        // light red #FF5A5A (round 331).
        private static readonly Color[] MkColours = { new Color(0.92f, 0.92f, 0.95f), new Color(1f, 0.6f, 0.15f), new Color(0.3f, 0.85f, 1f), new Color(0.72f, 0.42f, 1f), new Color(1f, 0.85f, 0.2f), new Color(1f, 0.353f, 0.353f) };
        public const float HighShortFraction = 0.75f;
        private GameObject hpWarning;
        private GameObject nalconWarning;
        private GameObject shortWarning;
        private Text hpWarningText;
        private Text nalconWarningText;
        private Text shortWarningText;
        private AudioSource beepSource;
        private AudioClip hpBeep;
        private AudioClip nalconBeep;
        private AudioClip shortBeep;
        private float beepTimer;
        private readonly Queue<AudioClip> beepQueue = new Queue<AudioClip>();
        private bool hpWarned;
        private bool nalconWarned;
        private bool shortWarned;
        private const int BeepsPerTrigger = 3;
        private const float BeepSpacing = 0.15f;
        private Text secondWindText;
        // The exp level (design §11.2): "LV n" and a thin exp bar over the bars, "LEVEL n" for a moment at a level up.
        private Text levelText;
        private Image expFill;
        private Text levelUpText;
        private float levelUpUntil = -1f;
        private AudioClip levelUpLow;
        private AudioClip levelUpHigh;
        private bool levelUpHighPending;
        private float levelUpHighAt;
        public const float LevelUpSeconds = 2.5f;
        public string LevelShown => levelText != null ? levelText.text : "";
        public bool LevelUpShown => levelUpText != null && levelUpText.gameObject.activeSelf;

        public bool LowHpWarning { get; private set; }
        public bool LowNalconWarning { get; private set; }
        public bool HighShortWarning { get; private set; }
        public int WarningBeeps { get; private set; }
        public bool SecondWindShown => secondWindText != null && secondWindText.gameObject.activeSelf;

        private Transform player;
        private Health health;
        private PsychicStats stats;
        private PsychicPowers powers;
        private DrugInventory drugs;
        private ShortController shortController;
        private LockOnController lockOn;

        public Canvas Canvas => canvas;

        private void Start()
        {
            white = MakeWhiteSprite();
            ringSprite = MakeRingSprite();
            arrowSprite = MakeArrowSprite();
            attackIcons[DummyShooter.Attack.Shot] = MakeShapeSprite(PistolIcon, 64);
            attackIcons[DummyShooter.Attack.Burst] = MakeShapeSprite(RifleIcon, 64);
            attackIcons[DummyShooter.Attack.Grenade] = MakeShapeSprite(GrenadeIcon, 64);
            attackIcons[DummyShooter.Attack.Melee] = MakeShapeSprite(MeleeIcon, 64);
            attackIcons[DummyShooter.Attack.Gas] = MakeShapeSprite(GasIcon, 64);
            attackIcons[DummyShooter.Attack.Rocket] = MakeShapeSprite(RocketIcon, 64);
            BuildUi();
        }

        private void BuildUi()
        {
            var canvasObj = new GameObject("PlayerHudCanvas");
            canvasObj.transform.SetParent(transform, false);
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect = canvasObj.GetComponent<RectTransform>();

            // The readout: the part that hides (round 254). The charge circle, the telegraph, the notices and the banners
            // stay outside it: they show only in a fight or for a moment.
            var readoutObj = Element("Readout", canvasObj.transform);
            var readoutRect = readoutObj.GetComponent<RectTransform>();
            readoutRect.anchorMin = Vector2.zero;
            readoutRect.anchorMax = Vector2.one;
            readoutRect.offsetMin = readoutRect.offsetMax = Vector2.zero;
            readout = readoutObj.AddComponent<CanvasGroup>();
            readout.interactable = false;
            readout.blocksRaycasts = false;

            // Bars, bottom-left, in the AC3 flight look: a green label, a thin track with ticks, the fill, a number.
            var bars = Element("Bars", readoutObj.transform);
            var barsRect = bars.GetComponent<RectTransform>();
            barsRect.anchorMin = new Vector2(0f, 0f);
            barsRect.anchorMax = new Vector2(0f, 0f);
            barsRect.pivot = new Vector2(0f, 0f);
            barsRect.anchoredPosition = new Vector2(48f, 40f);
            barsRect.sizeDelta = new Vector2(620f, 2f * RowHeight + 26f);
            hpFill = Bar(bars.transform, "HP", 0, HpColour, out hpValue);
            foreach (Text t in bars.GetComponentsInChildren<Text>(true)) if (t.text == "HP") hpLabel = t;
            // Each power has its own MK bar (Bruno, 2026-11-06), and "only the bar of the power that it activated is visible": one
            // row, in the colour of the capsule of the selected power, with its name.
            mkFill = Bar(bars.transform, MkNames[0], 1, MkColours[0], out mkValue);
            mkLabel = bars.transform.Find(MkNames[0]).GetComponent<Text>();
            mkRow = new[] { bars.transform.Find(MkNames[0] + "Bg").gameObject, mkValue.gameObject };
            shortFill = Bar(bars.transform, "SHORT", ShortRow, ShortColour, out shortValue);
            shortRow = new[] { bars.transform.Find("SHORT").gameObject, bars.transform.Find("SHORTBg").gameObject, shortValue.gameObject };

            // The ladder: a thin green line left of the rows, from the SHORT row up to the level, with a cap at each end.
            float ladderTop = RowHeight + 6f;
            float ladderBottom = -ShortRow * RowHeight - 26f;
            Line(bars.transform, "Ladder", new Vector2(-14f, ladderBottom), new Vector2(2f, ladderTop - ladderBottom), LineDim);
            Line(bars.transform, "LadderCapTop", new Vector2(-14f, ladderTop - 2f), new Vector2(10f, 2f), LineDim);
            Line(bars.transform, "LadderCapBottom", new Vector2(-14f, ladderBottom), new Vector2(10f, 2f), LineDim);

            // The MK boost (Bruno, 2026-10-22): a tick at half the MK bar, and "x2" next to its number while the bar is
            // at or over the tick (2x damage, 2x charge speed).
            var tick = Line(bars.transform, "BoostTick", new Vector2(LabelWidth + TrackWidth * 0.5f - 1f, -RowHeight - 26f), new Vector2(2f, 26f), new Color(1f, 1f, 1f, 0.9f));
            tick.transform.SetAsLastSibling();
            mkRow = new[] { mkRow[0], mkRow[1], tick }; // the boost tick goes with its row
            boostText = Label(bars.transform, "Boost", 20, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(ValueX + 58f, -RowHeight), new Vector2(44f, 26f), MenuStyle.Head);
            boostText.color = Color.white;
            boostText.text = "x2";

            // The warnings, right of each bar: a heart, a drop, a bolt, and the word. None of them blinks (round 257).
            hpWarning = WarningBadge(bars.transform, "HpWarning", 0, MakeShapeSprite(Heart), "LOW", new Color(1f, 0.35f, 0.3f), out hpWarningText);
            nalconWarning = WarningBadge(bars.transform, "NalconWarning", 1, MakeShapeSprite(Drop), "LOW", new Color(0.45f, 0.7f, 1f), out nalconWarningText);
            shortWarning = WarningBadge(bars.transform, "ShortWarning", ShortRow, MakeShapeSprite(Bolt), "HIGH", ShortColour, out shortWarningText);
            beepSource = canvasObj.AddComponent<AudioSource>();
            beepSource.playOnAwake = false;
            beepSource.spatialBlend = 0f;
            beepSource.ignoreListenerPause = true;
            // The T50 picks (sweep item 4), else the code tones.
            hpBeep = GlorifiedBody.Audio.Sfx.First(GlorifiedBody.Audio.Sfx.HudHpWarning) ?? MakeBeep("hp_warning", 880f, 0.09f);
            nalconBeep = GlorifiedBody.Audio.Sfx.First(GlorifiedBody.Audio.Sfx.HudNalconWarning) ?? MakeBeep("nalcon_warning", 620f, 0.09f);
            shortBeep = GlorifiedBody.Audio.Sfx.First(GlorifiedBody.Audio.Sfx.HudShortWarning) ?? MakeBeep("short_warning", 1180f, 0.07f);

            // The second wind cue (Bruno): the first lethal hit leaves her at 1 HP, invulnerable for 2.5 s, once.
            secondWindText = Label(canvasObj.transform, "SecondWind", 44, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(800f, 54f), MenuStyle.Head);
            secondWindText.color = new Color(1f, 0.95f, 0.6f);
            secondWindText.gameObject.SetActive(false);

            // The level and the exp to the next one, over the HP row: "LV n", a thin green line that fills.
            levelText = Label(bars.transform, "Level", 20, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, RowHeight - 4f), new Vector2(LabelWidth - 6f, 24f), MenuStyle.Head);
            levelText.color = LineColour;
            var expBg = Line(bars.transform, "ExpBg", new Vector2(LabelWidth, RowHeight - 18f), new Vector2(TrackWidth, 2f), LineDim);
            var expObj = Line(bars.transform, "ExpFill", new Vector2(LabelWidth, RowHeight - 19f), new Vector2(TrackWidth, 4f), LineColour);
            expFill = expObj.GetComponent<Image>();
            expFill.type = Image.Type.Filled;
            expFill.fillMethod = Image.FillMethod.Horizontal;
            expFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            levelUpText = Label(canvasObj.transform, "LevelUp", 44, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(800f, 54f), MenuStyle.Head);
            levelUpText.color = LineColour;
            levelUpText.gameObject.SetActive(false);
            levelUpLow = GlorifiedBody.Audio.Sfx.First(GlorifiedBody.Audio.Sfx.HudLevelUp) ?? MakeBeep("level_up_low", 660f, 0.12f);
            levelUpHigh = GlorifiedBody.Audio.Sfx.Has(GlorifiedBody.Audio.Sfx.HudLevelUp) ? null : MakeBeep("level_up_high", 990f, 0.18f); // the T50 pick is one sound

            // The power list, bottom-right, under a thin green rule: one square symbol for each power (round 257), the
            // selected one large and bright, the key number under each.
            var powerList = Element("Powers", readoutObj.transform);
            var powerListRect = powerList.GetComponent<RectTransform>();
            powerListRect.anchorMin = powerListRect.anchorMax = powerListRect.pivot = new Vector2(1f, 0f);
            powerListRect.anchoredPosition = new Vector2(-48f, 36f);
            powerListRect.sizeDelta = new Vector2(4f * SlotWidth, 90f);
            for (int i = 0; i < PowerIconNames.Length; i++) powerSlots.Add(MakePowerSlot(powerList.transform, i));
            var rule = Element("PowerRule", readoutObj.transform);
            ruleRect = rule.GetComponent<RectTransform>();
            ruleRect.anchorMin = ruleRect.anchorMax = ruleRect.pivot = new Vector2(1f, 0f);
            ruleRect.anchoredPosition = new Vector2(-48f, 124f);
            ruleRect.sizeDelta = new Vector2(4f * SlotWidth, 2f);
            var ruleImage = rule.AddComponent<Image>();
            ruleImage.sprite = white;
            ruleImage.color = LineDim;
            ruleImage.raycastTarget = false;
            // A refusal for a moment over the power list: "TOO HEAVY" (a lift on a heavy target), "NOT ENOUGH MK", "NO MAP IN COMBAT".
            noticeText = Label(canvasObj.transform, "Notice", 24, TextAnchor.LowerRight, new Vector2(1f, 0f), new Vector2(-48f, 136f), new Vector2(760f, 32f), MenuStyle.Body);
            noticeText.color = MenuStyle.Orange;
            // An order she can give now: the mind she holds and a switch it can reach.
            orderText = Label(canvasObj.transform, "Order", 24, TextAnchor.LowerRight, new Vector2(1f, 0f), new Vector2(-48f, 176f), new Vector2(760f, 32f), MenuStyle.Body);
            orderText.color = new Color(0.78f, 0.55f, 1f);

            // The SHORT warning, top-centre.
            shortText = Label(canvasObj.transform, "Short", 56, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(800f, 66f), MenuStyle.Head);
            shortText.color = ShortFullColour;
            shortText.gameObject.SetActive(false);

            // A plate behind every word (round 257). The labels made after this point have none: the HUD has none.
            foreach (Text t in canvasObj.GetComponentsInChildren<Text>(true)) AddPlate(t);

            // The charge circle, over the target.
            var ringObj = Element("ChargeRing", canvasObj.transform);
            ringRect = ringObj.GetComponent<RectTransform>();
            ringRect.anchorMin = new Vector2(0.5f, 0.5f);
            ringRect.anchorMax = new Vector2(0.5f, 0.5f);
            ringRect.sizeDelta = new Vector2(180f, 180f);
            chargeRing = ringObj.AddComponent<Image>();
            chargeRing.sprite = ringSprite;
            chargeRing.type = Image.Type.Filled;
            chargeRing.fillMethod = Image.FillMethod.Radial360;
            chargeRing.fillOrigin = (int)Image.Origin360.Top;
            chargeRing.fillClockwise = true;
            chargeRing.raycastTarget = false;
            ringObj.SetActive(false);

            // The enemy telegraph rings and the edge arrows, a small pool of each.
            for (int i = 0; i < MaxThreats; i++)
            {
                var threatObj = Element("ThreatRing" + i, canvasObj.transform);
                var threatRect = threatObj.GetComponent<RectTransform>();
                threatRect.anchorMin = new Vector2(0.5f, 0.5f);
                threatRect.anchorMax = new Vector2(0.5f, 0.5f);
                threatRect.sizeDelta = new Vector2(280f, 280f);
                var threatImage = threatObj.AddComponent<Image>();
                threatImage.sprite = ringSprite;
                threatImage.type = Image.Type.Filled;
                threatImage.fillMethod = Image.FillMethod.Radial360;
                threatImage.fillOrigin = (int)Image.Origin360.Top;
                threatImage.fillAmount = 0.75f; // the gap makes the spin visible
                threatImage.raycastTarget = false;
                threatObj.SetActive(false);
                threatRings.Add(threatRect);
                threatRingImages.Add(threatImage);

                var arrowObj = Element("ThreatArrow" + i, canvasObj.transform);
                var arrowRect = arrowObj.GetComponent<RectTransform>();
                arrowRect.anchorMin = new Vector2(0.5f, 0.5f);
                arrowRect.anchorMax = new Vector2(0.5f, 0.5f);
                arrowRect.sizeDelta = new Vector2(64f, 64f);
                var arrowImage = arrowObj.AddComponent<Image>();
                arrowImage.sprite = arrowSprite;
                arrowImage.raycastTarget = false;
                arrowObj.SetActive(false);
                threatArrows.Add(arrowRect);
                threatArrowImages.Add(arrowImage);

                threatIcons.Add(IconElement("ThreatIcon" + i, canvasObj.transform, threatIconImages));
                arrowIcons.Add(IconElement("ArrowIcon" + i, canvasObj.transform, arrowIconImages));
            }
        }

        private RectTransform IconElement(string name, Transform parent, List<Image> images)
        {
            var obj = Element(name, parent);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(IconSize, IconSize);
            var image = obj.AddComponent<Image>();
            image.raycastTarget = false;
            image.preserveAspect = true;
            var outline = obj.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);
            obj.SetActive(false);
            images.Add(image);
            return rect;
        }

        /// <summary>
        /// One row of the flight look: the label in green (Roboto Condensed), a thin track (a baseline, ticks at each
        /// quarter, end caps), the fill in the bar's colour, and the number (Arimo) after it.
        /// </summary>
        private Image Bar(Transform parent, string label, int row, Color color, out Text value)
        {
            float y = -row * RowHeight;
            Text text = Label(parent, label, 22, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, y), new Vector2(LabelWidth - 6f, 26f), MenuStyle.Head);
            text.color = LineColour;

            var bg = Element(label + "Bg", parent);
            var bgRect = bg.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0f, 1f);
            bgRect.anchorMax = new Vector2(0f, 1f);
            bgRect.pivot = new Vector2(0f, 1f);
            bgRect.anchoredPosition = new Vector2(LabelWidth, y);
            bgRect.sizeDelta = new Vector2(TrackWidth, 26f);
            // A faint shade under the fill, so a light floor does not hide it.
            Line(bg.transform, "Shade", new Vector2(0f, -24f), new Vector2(TrackWidth, 22f), PlateColour);
            Line(bg.transform, "Base", new Vector2(0f, -26f), new Vector2(TrackWidth, 2f), LineColour);
            Line(bg.transform, "Tick0", new Vector2(0f, -26f), new Vector2(2f, 26f), LineColour);
            Line(bg.transform, "Tick4", new Vector2(TrackWidth - 2f, -26f), new Vector2(2f, 26f), LineColour);

            var fill = Line(bg.transform, label + "Fill", new Vector2(4f, -21f), new Vector2(TrackWidth - 8f, 12f), color);
            var fillImage = fill.GetComponent<Image>();
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;

            // The quarter ticks go over the fill (Bruno, 2026-11-17: "they should be in front so player can judge at a glance
            // how much left"): a light line on a dark line, so it shows on every fill colour and on the empty track.
            for (int q = 1; q <= 3; q++)
            {
                float x = q * TrackWidth / 4f;
                Line(bg.transform, "TickEdge" + q, new Vector2(x - 2f, -24f), new Vector2(4f, 18f), new Color(0f, 0f, 0f, 0.8f));
                Line(bg.transform, "Tick" + q, new Vector2(x - 1f, -24f), new Vector2(2f, 18f), TickColour);
            }

            value = Label(parent, label + "Value", 22, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(ValueX, y), new Vector2(56f, 26f), MenuStyle.Body);
            value.color = LineColour;
            value.text = "100";
            return fillImage;
        }

        /// <summary>A thin solid rectangle. at: its bottom-left corner, from the top left of its parent (down is negative).</summary>
        private GameObject Line(Transform parent, string name, Vector2 at, Vector2 size, Color colour)
        {
            var obj = Element(name, parent);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
            var image = obj.AddComponent<Image>();
            image.sprite = white;
            image.color = colour;
            image.raycastTarget = false;
            return obj;
        }

        public const float NoticeSeconds = 1.5f;

        /// <summary>The words of a refused power for NoticeSeconds after it, else empty.</summary>
        public static string Notice(string result, float age)
        {
            if (age > NoticeSeconds) return "";
            switch (result)
            {
                case "too_heavy": return "TOO HEAVY";
                case "carry_none": return "NOTHING TO CARRY"; // the carry key with no light prop in reach in front of her (PROPOSED words)
                case "no_nalcon": return "NOT ENOUGH MK";
                case "lift_refused": return "NOT ENOUGH MK"; // a TelekinesisLift.Refusals check (the low-MK lift of the Hold)
                case "cancel": return "CANCELLED";
                case "dom_boss": return "IT RESISTS";
                case "dom_not_hurt": return "NOT WEAK ENOUGH";
                case "dom_far": return "TOO FAR";
                case "dom_none": return "NO MIND TO TAKE";
                case "dom_broken": return "BROKEN";
                case "dom_no_switch": return "NOTHING TO SEND IT TO";
                case "blocked": return "BLOCKED";
                case "sargon_boss": return "IT RESISTS"; // mk_sargon at a boss: no bolt, no HP (PROPOSED words)
                case "sargon_far": return "TOO FAR"; // mk_sargon: the lock is out of the bolt's reach
                case "sargon_none": return "NOTHING IN REACH"; // mk_sargon: no enemy, lamp or thing in reach
                case "hp_too_low": return "HP TOO LOW"; // mk_sargon at low HP (round 339, PROPOSED words)
                case "estate_none": return "NO DEAD TO DRAIN"; // mk_estate in a room with no undrained body (PROPOSED words)
                default: return "";
            }
        }

        // Round 549 (a G18 fight: 0.7 KB of new strings a frame from the HUD): each number, key and line is made once, and again only
        // when it changes.
        private static readonly string[] Numbers = new string[1000];
        private static readonly string[] SlotKeys = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        private int shownLevel = int.MinValue, shownShortTenths = int.MinValue;
        private KeyCode orderKey = (KeyCode)(-1);
        private string orderWords;

        private string OrderWords()
        {
            KeyCode key = InputManager.Instance != null ? InputManager.Instance.GetKey(InputManager.GameAction.Defend) : KeyCode.None;
            if (key != orderKey || orderWords == null) { orderKey = key; orderWords = $"{DefendKeyName}: SEND TO THE SWITCH"; }
            return orderWords;
        }

        private static string DefendKeyName
        {
            get
            {
                KeyCode key = InputManager.Instance != null ? InputManager.Instance.GetKey(InputManager.GameAction.Defend) : KeyCode.None;
                return key == KeyCode.None ? "DEFEND" : InputManager.GetKeyDisplayName(key).ToUpperInvariant();
            }
        }

        /// <summary>The order on screen now (tests read it).</summary>
        public string OrderShown => orderText != null ? orderText.text : "";

        /// <summary>The notice on screen now (tests read it).</summary>
        public string NoticeShown => noticeText != null ? noticeText.text : "";

        private Text Label(Transform parent, string name, int size, TextAnchor anchor, Vector2 anchorPoint, Vector2 position, Vector2 sizeDelta, Font font = null)
        {
            var obj = Element(name, parent);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = anchorPoint;
            rect.anchorMax = anchorPoint;
            rect.pivot = anchorPoint;
            rect.anchoredPosition = position;
            rect.sizeDelta = sizeDelta;
            var text = obj.AddComponent<Text>();
            text.font = font != null ? font : MenuStyle.Body;
            if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.alignment = anchor;
            text.color = new Color(0.92f, 0.92f, 0.88f);
            text.supportRichText = true;
            text.raycastTarget = false;
            text.text = name;
            return text;
        }

        private static GameObject Element(string name, Transform parent)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            return obj;
        }

        private static Sprite MakeWhiteSprite()
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        }

        private static Sprite MakeRingSprite()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    bool ring = r >= 51f && r <= 59f; // thin, the flight look (round 254)
                    px[y * size + x] = ring ? new Color32(255, 255, 255, 230) : new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        }

        private bool Bind()
        {
            if (player != null) return true;
            GameObject playerObject = GameObject.FindWithTag("Player");
            if (playerObject == null) return false;
            player = playerObject.transform;
            health = playerObject.GetComponentInChildren<Health>();
            stats = playerObject.GetComponent<PsychicStats>();
            powers = playerObject.GetComponent<PsychicPowers>();
            drugs = playerObject.GetComponent<DrugInventory>();
            shortController = playerObject.GetComponent<ShortController>();
            lockOn = playerObject.GetComponent<LockOnController>();
            if (stats != null) stats.OnLevelUp += ShowLevelUp;
            return true;
        }

        private void OnDestroy()
        {
            if (stats != null) stats.OnLevelUp -= ShowLevelUp;
        }

        private void ShowLevelUp(int level)
        {
            if (levelUpText == null) return;
            levelUpText.text = $"LEVEL {level}";
            levelUpText.gameObject.SetActive(true);
            levelUpUntil = Time.unscaledTime + LevelUpSeconds;
            // A placeholder rising pair of tones, like the warning beeps.
            if (beepSource != null && levelUpLow != null) beepSource.PlayOneShot(levelUpLow, 0.5f * GlorifiedBody.Audio.GameAudio.Volume(GlorifiedBody.Audio.SoundChannel.Ui));
            levelUpHighPending = true;
            levelUpHighAt = Time.unscaledTime + 0.14f;
        }

        private void UpdateLevel()
        {
            if (stats == null || levelText == null) return;
            int level = stats.Level;
            if (level != shownLevel) { shownLevel = level; levelText.text = $"LV {level}"; }
            int from = ExperienceRules.Threshold(level);
            int to = ExperienceRules.Threshold(level + 1);
            expFill.fillAmount = level >= ExperienceRules.MaxLevel || to <= from ? 1f : Mathf.Clamp01((stats.Exp - from) / (float)(to - from));
            if (levelUpText.gameObject.activeSelf && Time.unscaledTime >= levelUpUntil) levelUpText.gameObject.SetActive(false);
            if (levelUpHighPending && Time.unscaledTime >= levelUpHighAt)
            {
                levelUpHighPending = false;
                if (beepSource != null && levelUpHigh != null) beepSource.PlayOneShot(levelUpHigh, 0.5f * GlorifiedBody.Audio.GameAudio.Volume(GlorifiedBody.Audio.SoundChannel.Ui));
            }
        }

        private void Update()
        {
            if (canvas == null || !Bind()) return;
            // The Crown is gone and no sunglasses yet (the coda): no readout at all. In the brain fight the MK bars, SHORT and
            // the charge circle stay (Bruno, 2026-11-08: "have the mk bars present and the circle charge ui"); her HP is the
            // brain's reading of her ("SUBJECT n%", BrainHud), so the HP row goes.
            GlorifiedBody.Boss.BrainFight brain = GlorifiedBody.Boss.BrainFight.Instance;
            bool inBrain = brain != null && brain.Current == GlorifiedBody.Boss.BrainFight.Phase.Fighting;
            bool hidden = GlorifiedBody.Saving.StoryFlags.Has(PlayerHudFlags.CrownGone) && !GlorifiedBody.Saving.StoryFlags.Has(PlayerHudFlags.ReadoutOn) && !inBrain;
            if (canvas.enabled == hidden) canvas.enabled = !hidden;
            GameObject hpRow = hpFill.transform.parent.gameObject;
            if (hpRow.activeSelf == inBrain)
            {
                hpRow.SetActive(!inBrain);
                if (hpLabel != null) hpLabel.gameObject.SetActive(!inBrain);
                if (hpValue != null) hpValue.gameObject.SetActive(!inBrain);
            }

            if (health != null)
            {
                hpFill.fillAmount = health.MaxHealth > 0f ? health.CurrentHealth / health.MaxHealth : 0f;
                SetNumber(hpValue, health.CurrentHealth);
            }
            if (stats != null)
            {
                mkFill.fillAmount = stats.Nalcon / PsychicStats.MaxNalcon;
                int selectedKind = Mathf.Clamp((int)stats.Selected, 0, MkNames.Length - 1);
                Color capsule = MkColours[selectedKind];
                mkFill.color = capsule;
                mkLabel.text = MkNames[selectedKind];
                // mk_sargon and mk_estate have no MK bar (rounds 320 and 334): the row hides; the power's name stays.
                bool hasBar = stats.HasBar(stats.Selected);
                if (mkRow != null && mkRow[0].activeSelf != hasBar) foreach (GameObject part in mkRow) part.SetActive(hasBar);
                if (hasBar) SetNumber(mkValue, stats.Nalcon);
                if (boostText != null) boostText.enabled = powers != null && powers.IsBoosted && stats.Selected != PowerKind.Domination && stats.HasBar(stats.Selected); // the boost does not help mk_edgar or mk_sargon
                // With mk_sargon the SHORT bar is gone (round 322).
                bool shortRowShown = !PsychicPowers.SargonUnlocked;
                if (shortRow != null && shortRow[0].activeSelf != shortRowShown) foreach (GameObject part in shortRow) part.SetActive(shortRowShown);
                shortFill.fillAmount = stats.Short / PsychicStats.MaxShort;
                shortFill.color = stats.IsShortFull ? ShortFullColour : ShortColour;
                SetNumber(shortValue, stats.Short);
            }

            if (powers != null && powers.Powers != null)
            {
                UpdatePowerSymbols();
                string notice = Notice(powers.LastResult, Time.time - powers.LastResultTime);
                noticeText.text = notice.Length == 0 && Time.time - sayAt <= NoticeSeconds ? sayWords : notice;
                orderText.text = powers.OfferedSwitch != null ? OrderWords() : "";
            }

            bool shortActive = shortController != null && shortController.IsActive;
            if (shortText.gameObject.activeSelf != shortActive) shortText.gameObject.SetActive(shortActive);
            // No blink (round 257: "storbing is no bueno for epileptics"): the countdown stays on screen.
            if (shortActive)
            {
                int tenths = Mathf.RoundToInt(shortController.Remaining * 10f);
                if (tenths != shownShortTenths) { shownShortTenths = tenths; shortText.text = $"SHORT   {shortController.Remaining:0.0}"; }
            }

            bool charging = powers != null && powers.ShownCharge > 0f;
            if (ringRect.gameObject.activeSelf != charging) ringRect.gameObject.SetActive(charging);
            if (charging)
            {
                chargeRing.fillAmount = powers.ShownCharge;
                chargeRing.color = Color.Lerp(Color.white, new Color(1f, 0.25f, 0.2f), powers.ShownCharge);
                Vector3 world = lockOn != null && lockOn.CurrentTarget != null ? lockOn.CurrentTarget.GetDisplayPoint() : player.position + Vector3.up * 1.2f;
                Camera cam = Camera.main;
                if (cam != null)
                {
                    Vector3 screen = cam.WorldToScreenPoint(world);
                    // A target off the screen (the brain at its own eye, behind the camera, 2026-11-08): the circle goes
                    // over her, so the charge always shows.
                    if (screen.z <= 0f || screen.x < 0f || screen.x > Screen.width || screen.y < 0f || screen.y > Screen.height)
                        screen = cam.WorldToScreenPoint(player.position + Vector3.up * 1.2f);
                    if (screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local))
                    {
                        ringRect.anchoredPosition = local;
                    }
                }
            }

            UpdateThreats(Camera.main);
            UpdateWarnings();
            UpdateLevel();
            UpdateReadout(inBrain, shortActive, charging);
            UpdatePlates();
        }

        private PowerSlot MakePowerSlot(Transform parent, int index)
        {
            var root = Element("Power_" + PowerIconNames[index], parent);
            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.sizeDelta = new Vector2(SlotWidth, 90f);
            var slot = new PowerSlot { Root = rect };
            // The plate behind the symbol, then the symbol, then the key number under it.
            var plate = Element("Plate", root.transform);
            var plateRect = plate.GetComponent<RectTransform>();
            plateRect.anchorMin = plateRect.anchorMax = plateRect.pivot = new Vector2(0.5f, 0f);
            slot.Plate = plate.AddComponent<Image>();
            slot.Plate.sprite = white;
            slot.Plate.raycastTarget = false;
            var icon = Element("Symbol", root.transform);
            var iconRect = icon.GetComponent<RectTransform>();
            iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0f);
            iconRect.anchoredPosition = new Vector2(0f, 24f);
            slot.Icon = icon.AddComponent<RawImage>();
            slot.Icon.texture = Resources.Load<Texture2D>(PowerIconFolder + PowerIconNames[index]);
            slot.Icon.raycastTarget = false;
            slot.Key = Label(root.transform, "Key", 16, TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(SlotWidth, 20f), MenuStyle.Body);
            slot.Key.color = LineColour;
            return slot;
        }

        /// <summary>The power symbols (round 257): the selected one large, bright, on a plate in its colour; the others small and dim.</summary>
        private void UpdatePowerSymbols()
        {
            int shown = 0;
            for (int i = 0; i < powers.Powers.Count && shown < powerSlots.Count; i++)
            {
                PowerDefinition p = powers.Powers[i];
                if (p.kind == PowerKind.Domination && !PsychicPowers.EdgarUnlocked) continue;
                if (p.kind == PowerKind.Sargon && !PsychicPowers.SargonUnlocked) continue;
                if (p.kind == PowerKind.Estate && !PsychicPowers.EstateUnlocked) continue;
                PowerSlot slot = powerSlots[shown];
                int kind = Mathf.Clamp((int)p.kind, 0, PowerIconNames.Length - 1);
                bool selected = i == powers.SelectedIndex;
                if (!slot.Root.gameObject.activeSelf) slot.Root.gameObject.SetActive(true);
                Texture2D tex = Resources.Load<Texture2D>(PowerIconFolder + PowerIconNames[kind]);
                if (slot.Icon.texture != tex) slot.Icon.texture = tex;
                float size = selected ? SymbolSelected : SymbolOther;
                Color colour = MkColours[kind];
                slot.Icon.rectTransform.sizeDelta = new Vector2(size, size);
                slot.Icon.color = selected ? colour : new Color(colour.r, colour.g, colour.b, 0.5f);
                RectTransform plate = slot.Plate.rectTransform;
                plate.anchoredPosition = new Vector2(0f, 24f - 5f);
                plate.sizeDelta = new Vector2(size + 10f, size + 10f);
                slot.Plate.color = selected ? new Color(colour.r * 0.25f, colour.g * 0.25f, colour.b * 0.25f, 0.75f) : PlateColour;
                string key = i + 1 < SlotKeys.Length ? SlotKeys[i + 1] : (i + 1).ToString();
                if (slot.Key.text != key) slot.Key.text = key;
                slot.Key.color = selected ? colour : LineDim;
                if (selected) SelectedSymbol = p.kind;
                shown++;
            }
            for (int i = shown; i < powerSlots.Count; i++) if (powerSlots[i].Root.gameObject.activeSelf) powerSlots[i].Root.gameObject.SetActive(false);
            // Right-aligned: the last symbol at the right edge.
            for (int i = 0; i < shown; i++) powerSlots[i].Root.anchoredPosition = new Vector2(-(shown - 1 - i) * SlotWidth, 0f);
            PowerSymbolsShown = shown;
            if (ruleRect != null) ruleRect.sizeDelta = new Vector2(Mathf.Max(4, shown) * SlotWidth, 2f);
        }

        /// <summary>A dark plate behind a Text, as its sibling just before it, with the Text's anchor and pivot.</summary>
        private void AddPlate(Text text)
        {
            if (text == null || text.name == "Key") return; // the key numbers sit on the symbol plates
            RectTransform t = text.rectTransform;
            var plate = Element(text.name + "Plate", t.parent);
            plate.transform.SetSiblingIndex(t.GetSiblingIndex());
            var rect = plate.GetComponent<RectTransform>();
            rect.anchorMin = t.anchorMin;
            rect.anchorMax = t.anchorMax;
            rect.pivot = t.pivot;
            var image = plate.AddComponent<Image>();
            image.sprite = white;
            image.color = PlateColour;
            image.raycastTarget = false;
            plates.Add(new KeyValuePair<Text, RectTransform>(text, rect));
        }

        /// <summary>Each plate fits its words, and shows only while they show.</summary>
        private void UpdatePlates()
        {
            int count = 0;
            foreach (KeyValuePair<Text, RectTransform> pair in plates)
            {
                Text text = pair.Key;
                RectTransform plate = pair.Value;
                bool on = text.isActiveAndEnabled && !string.IsNullOrEmpty(text.text);
                if (plate.gameObject.activeSelf != on) plate.gameObject.SetActive(on);
                if (!on) continue;
                count++;
                RectTransform t = text.rectTransform;
                float width = Mathf.Min(text.preferredWidth, t.sizeDelta.x) + 2f * PlatePad;
                float height = Mathf.Min(text.preferredHeight, t.sizeDelta.y) + 4f;
                Vector2 pivot = t.pivot;
                // The words sit at the aligned edge of their box: the plate goes there, PlatePad out.
                Vector2 offset = new Vector2((pivot.x - 0.5f) * 2f * PlatePad, (pivot.y - 0.5f) * 4f); // left-aligned: PlatePad to the left
                // A box taller than its words (a MiddleLeft label): the plate stays on the middle of the box.
                if (Mathf.Approximately(pivot.y, 1f) && t.sizeDelta.y > height) offset.y -= (t.sizeDelta.y - height) * 0.5f + 2f;
                plate.anchoredPosition = t.anchoredPosition + offset;
                plate.sizeDelta = new Vector2(width, height);
            }
            PlatesShown = count;
        }

        private static void SetNumber(Text text, float value)
        {
            if (text == null) return;
            int n = Mathf.CeilToInt(Mathf.Max(0f, value));
            string words = n < Numbers.Length ? (Numbers[n] ??= n.ToString("000")) : n.ToString("000");
            if (text.text != words) text.text = words;
        }

        /// <summary>
        /// The hide rule (rounds 231 and 254). A held reason keeps the readout on: combat (CombatState), a short, the brain
        /// fight, a charge, or a bar at its warning level. A change starts HideSeconds again: HP (damage, a feed), an MK bar
        /// (a power, a capsule), SHORT that rises or drops in one step (a power, a hit, the capsule), the exp (a kill, a
        /// level up), a power switch, a drug used. The SHORT bar that falls by itself does not count.
        /// </summary>
        private void UpdateReadout(bool inBrain, bool shortActive, bool charging)
        {
            if (readout == null) return;
            float hp = health != null ? health.CurrentHealth : 0f;
            float shortBar = stats != null ? stats.Short : 0f;
            int exp = stats != null ? stats.Exp : 0;
            int level = stats != null ? stats.Level : 1;
            PowerKind selected = stats != null ? stats.Selected : PowerKind.Blast;
            int drugCount = drugs != null ? drugs.Total : 0;
            if (!primed)
            {
                primed = true;
                Wake("start"); // a level starts with the readout on, then the rule takes over (PROPOSED)
            }
            else
            {
                // The cause names the reason: a hit also raises SHORT, a kill also gives exp, so those come first.
                float shortDelta = shortBar - lastShort;
                if (shortDelta > 0.01f || shortDelta < -1f) Wake("short_bar");
                for (int i = 0; stats != null && i < lastMk.Length; i++)
                {
                    float mk = stats.Mk((PowerKind)i);
                    float delta = mk - lastMk[i];
                    if (delta < -0.01f || delta > 0.5f) Wake("mk"); // a power or a capsule (a slow refill, if an outfit has one, does not)
                }
                if (exp != lastExp || level != lastLevel) Wake("exp");
                if (Mathf.Abs(hp - lastHp) > 0.01f) Wake("hp");
                if (selected != lastSelected) Wake("power");
                if (drugCount < lastDrugs) Wake("item");
            }
            lastHp = hp;
            lastShort = shortBar;
            lastExp = exp;
            lastLevel = level;
            lastSelected = selected;
            lastDrugs = drugCount;
            for (int i = 0; stats != null && i < lastMk.Length; i++) lastMk[i] = stats.Mk((PowerKind)i);

            string held = CombatState.Now ? "combat" : shortActive ? "short" : inBrain ? "brain" : charging ? "charge"
                : LowHpWarning ? "low_hp" : LowNalconWarning ? "low_mk" : HighShortWarning ? "high_short" : null;
            if (held != null) Wake(held);

            ReadoutShown = Time.time < showUntil;
            float target = ReadoutShown ? 1f : 0f;
            if (!Mathf.Approximately(readout.alpha, target))
                readout.alpha = Mathf.MoveTowards(readout.alpha, target, Time.unscaledDeltaTime / FadeSeconds);
        }

        private void UpdateWarnings()
        {
            LowHpWarning = health != null && !health.IsDead && health.MaxHealth > 0f && health.CurrentHealth / health.MaxHealth <= LowHpFraction;
            LowNalconWarning = stats != null && stats.HasBar(stats.Selected) && stats.Nalcon / PsychicStats.MaxNalcon <= LowNalconFraction;
            HighShortWarning = stats != null && !PsychicPowers.SargonUnlocked && stats.Short / PsychicStats.MaxShort >= HighShortFraction;
            // No blink (round 257): the icon and the word stay on while the warning holds. The three beeps still mark its start.
            SetBadge(hpWarning, LowHpWarning);
            SetBadge(nalconWarning, LowNalconWarning);
            SetBadge(shortWarning, HighShortWarning);

            // Three beeps when a warning first triggers, with that bar's pitch. Two triggers at once queue up.
            if (LowHpWarning && !hpWarned) QueueBeeps(hpBeep);
            if (LowNalconWarning && !nalconWarned) QueueBeeps(nalconBeep);
            if (HighShortWarning && !shortWarned) QueueBeeps(shortBeep);
            hpWarned = LowHpWarning;
            nalconWarned = LowNalconWarning;
            shortWarned = HighShortWarning;
            beepTimer -= Time.unscaledDeltaTime;
            if (beepQueue.Count > 0 && beepTimer <= 0f)
            {
                beepTimer = BeepSpacing;
                Beep(beepQueue.Dequeue());
            }

            bool secondWind = health != null && health.IsSecondWindInvulnerable;
            if (secondWindText.gameObject.activeSelf != secondWind) secondWindText.gameObject.SetActive(secondWind);
            if (secondWind) secondWindText.text = "SECOND WIND"; // no blink (round 257)
        }

        private static void SetBadge(GameObject badge, bool on)
        {
            if (badge.activeSelf != on) badge.SetActive(on);
        }

        private void QueueBeeps(AudioClip clip)
        {
            for (int i = 0; i < BeepsPerTrigger; i++) beepQueue.Enqueue(clip);
        }

        private void Beep(AudioClip clip)
        {
            WarningBeeps++;
            if (beepSource == null || clip == null) return;
            // The UI channel: the listener's volume is Master already (it was applied twice before 2026-10-26).
            beepSource.PlayOneShot(clip, 0.5f * GlorifiedBody.Audio.GameAudio.Volume(GlorifiedBody.Audio.SoundChannel.Ui));
        }

        private GameObject WarningBadge(Transform parent, string name, int row, Sprite icon, string word, Color color, out Text text)
        {
            var badge = Element(name, parent);
            var rect = badge.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(ValueX + 108f, -row * RowHeight);
            rect.sizeDelta = new Vector2(160f, 26f);

            var iconObj = Element("Icon", badge.transform);
            var iconRect = iconObj.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(24f, 24f);
            var iconImage = iconObj.AddComponent<Image>();
            iconImage.sprite = icon;
            iconImage.color = color;
            iconImage.raycastTarget = false;

            text = Label(badge.transform, "Text", 20, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(130f, 26f), MenuStyle.Head);
            text.text = "! " + word;
            text.color = color;
            badge.SetActive(false);
            return badge;
        }

        /// <summary>A short sine beep with 10 ms ramps, the placeholder warning sound.</summary>
        private static AudioClip MakeBeep(string name, float frequency, float seconds)
        {
            const int rate = 22050;
            int samples = Mathf.CeilToInt(rate * seconds);
            var data = new float[samples];
            float ramp = rate * 0.01f;
            for (int i = 0; i < samples; i++)
            {
                float env = Mathf.Min(1f, Mathf.Min(i, samples - 1 - i) / ramp);
                data[i] = Mathf.Sin(2f * Mathf.PI * frequency * i / rate) * env * 0.6f;
            }
            var clip = AudioClip.Create(name, samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // The icon shapes, in 0..1 coordinates with y up.
        private static bool Heart(float x, float y)
        {
            bool lobes = InCircle(x, y, 0.32f, 0.62f, 0.24f) || InCircle(x, y, 0.68f, 0.62f, 0.24f);
            bool tip = InPolygon(x, y, new[] { new Vector2(0.1f, 0.58f), new Vector2(0.9f, 0.58f), new Vector2(0.5f, 0.06f) });
            return lobes || tip;
        }

        private static bool Drop(float x, float y)
        {
            return InCircle(x, y, 0.5f, 0.36f, 0.28f) || InPolygon(x, y, new[] { new Vector2(0.24f, 0.44f), new Vector2(0.76f, 0.44f), new Vector2(0.5f, 0.96f) });
        }

        private static bool Bolt(float x, float y)
        {
            return InPolygon(x, y, new[] { new Vector2(0.58f, 0.98f), new Vector2(0.18f, 0.48f), new Vector2(0.44f, 0.48f), new Vector2(0.34f, 0.02f), new Vector2(0.82f, 0.55f), new Vector2(0.56f, 0.55f) });
        }

        private static bool InCircle(float x, float y, float cx, float cy, float r) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;

        private static bool InRect(float x, float y, float x0, float y0, float x1, float y1) => x >= x0 && x <= x1 && y >= y0 && y <= y1;

        /// <summary>A pistol, the barrel to the right.</summary>
        private static bool PistolIcon(float x, float y) =>
            InRect(x, y, 0.12f, 0.56f, 0.9f, 0.76f) ||
            InPolygon(x, y, new[] { new Vector2(0.16f, 0.6f), new Vector2(0.42f, 0.6f), new Vector2(0.36f, 0.18f), new Vector2(0.12f, 0.18f) }) ||
            InRect(x, y, 0.42f, 0.48f, 0.5f, 0.56f);

        /// <summary>A rifle over three dots: the 3-round burst.</summary>
        private static bool RifleIcon(float x, float y) =>
            InRect(x, y, 0.06f, 0.66f, 0.96f, 0.78f) ||
            InPolygon(x, y, new[] { new Vector2(0.04f, 0.6f), new Vector2(0.22f, 0.66f), new Vector2(0.22f, 0.78f), new Vector2(0.04f, 0.82f) }) ||
            InRect(x, y, 0.3f, 0.48f, 0.38f, 0.66f) || InRect(x, y, 0.5f, 0.5f, 0.58f, 0.66f) ||
            InCircle(x, y, 0.28f, 0.24f, 0.08f) || InCircle(x, y, 0.5f, 0.24f, 0.08f) || InCircle(x, y, 0.72f, 0.24f, 0.08f);

        /// <summary>A grenade: the body, the cap and the lever.</summary>
        private static bool GrenadeIcon(float x, float y) =>
            InCircle(x, y, 0.5f, 0.4f, 0.3f) ||
            InRect(x, y, 0.4f, 0.66f, 0.6f, 0.8f) ||
            InPolygon(x, y, new[] { new Vector2(0.58f, 0.74f), new Vector2(0.8f, 0.62f), new Vector2(0.84f, 0.68f), new Vector2(0.6f, 0.82f) });

        /// <summary>A cloud of three puffs on a flat base: the poison gas.</summary>
        private static bool GasIcon(float x, float y) =>
            InCircle(x, y, 0.3f, 0.42f, 0.2f) || InCircle(x, y, 0.55f, 0.55f, 0.26f) || InCircle(x, y, 0.75f, 0.4f, 0.18f) ||
            InRect(x, y, 0.12f, 0.22f, 0.9f, 0.4f);

        /// <summary>A rocket flying right: the body, the nose, two fins.</summary>
        private static bool RocketIcon(float x, float y) =>
            InRect(x, y, 0.18f, 0.42f, 0.72f, 0.58f) ||
            InPolygon(x, y, new[] { new Vector2(0.72f, 0.4f), new Vector2(0.95f, 0.5f), new Vector2(0.72f, 0.6f) }) ||
            InPolygon(x, y, new[] { new Vector2(0.06f, 0.24f), new Vector2(0.3f, 0.42f), new Vector2(0.18f, 0.42f) }) ||
            InPolygon(x, y, new[] { new Vector2(0.06f, 0.76f), new Vector2(0.18f, 0.58f), new Vector2(0.3f, 0.58f) });

        /// <summary>A starburst: a strike at close range.</summary>
        private static bool MeleeIcon(float x, float y)
        {
            const int spikes = 8;
            var p = new Vector2[spikes * 2];
            for (int i = 0; i < p.Length; i++)
            {
                float a = i * Mathf.PI / spikes + Mathf.PI / 2f;
                float r = i % 2 == 0 ? 0.48f : 0.2f;
                p[i] = new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r);
            }
            return InPolygon(x, y, p);
        }

        private static bool InPolygon(float x, float y, Vector2[] p)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            {
                if ((p[i].y > y) != (p[j].y > y) && x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
            }
            return inside;
        }

        private static Sprite MakeShapeSprite(Func<float, float, bool> inside) => MakeShapeSprite(inside, 32);

        private static Sprite MakeShapeSprite(Func<float, float, bool> inside, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool on = inside((x + 0.5f) / size, (y + 0.5f) / size);
                    px[y * size + x] = on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            tex.filterMode = FilterMode.Bilinear;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        /// <summary>
        /// One ring per shooter in its telegraph, over the locked aim point (her chest), 280 to 60 px as it closes,
        /// one turn per second. One edge arrow per shooter outside the frame while it aims or telegraphs, and, pale, while it is
        /// alerted and knows where she is (Bruno, 2026-11-16: "it should be visible always, when they're in alert ... enemies
        /// that are huning and unaware do not have the indicator"). No arrow for an enemy who has not seen her, searches for her,
        /// or whose team lost her (AlertedOnHer), so a surprise stays a surprise.
        /// </summary>
        private void UpdateThreats(Camera cam)
        {
            int rings = 0;
            int arrows = 0;
            int icons = 0;
            ShownAttacks.Clear();
            if (cam != null)
            {
                foreach (DummyShooter shooter in DummyShooter.AllSet) // round 474: the list the shooters keep, not a scene search
                {
                    if (shooter == null || !shooter.isActiveAndEnabled) continue;
                    // Suppression aims at a place, not at her: its laser is the warning, and it counts only as alerted.
                    bool telegraph = shooter.AimsAtHer && shooter.Current == DummyShooter.State.Telegraph;
                    bool aiming = shooter.AimsAtHer && shooter.Current == DummyShooter.State.Aiming;
                    bool alerted = AlertedOnHer(shooter);
                    if (!telegraph && !aiming && !alerted) continue;
                    Color threatColour = telegraph ? Color.Lerp(new Color(1f, 0.6f, 0.2f), new Color(1f, 0.15f, 0.1f), shooter.TelegraphProgress) : new Color(1f, 0.6f, 0.2f);
                    attackIcons.TryGetValue(shooter.CurrentAttack, out Sprite icon);

                    // The icon next to the circle, from the laser on: the circle's upper right, on its edge.
                    if (!telegraph && !aiming) icon = null; // alerted only: an arrow, no attack yet
                    if (icon != null && icons < MaxThreats && ToCanvas(cam, shooter.AimPoint, out Vector2 iconAt))
                    {
                        float ringSize = telegraph ? Mathf.Lerp(280f, 60f, shooter.TelegraphProgress) : 280f;
                        float reachOut = ringSize * 0.5f * 0.75f + IconSize * 0.5f;
                        RectTransform iconRect = threatIcons[icons];
                        if (!iconRect.gameObject.activeSelf) iconRect.gameObject.SetActive(true);
                        iconRect.anchoredPosition = iconAt + new Vector2(reachOut, reachOut);
                        threatIconImages[icons].sprite = icon;
                        threatIconImages[icons].color = threatColour;
                        ShownAttacks.Add(shooter.CurrentAttack);
                        icons++;
                    }

                    if (telegraph && rings < MaxThreats && ToCanvas(cam, shooter.AimPoint, out Vector2 at))
                    {
                        RectTransform rect = threatRings[rings];
                        if (!rect.gameObject.activeSelf) rect.gameObject.SetActive(true);
                        rect.anchoredPosition = at;
                        float size = Mathf.Lerp(280f, 60f, shooter.TelegraphProgress);
                        rect.sizeDelta = new Vector2(size, size);
                        rect.localEulerAngles = new Vector3(0f, 0f, -(Time.time * 360f) % 360f);
                        threatRingImages[rings].color = Color.Lerp(new Color(1f, 0.6f, 0.2f), new Color(1f, 0.15f, 0.1f), shooter.TelegraphProgress);
                        rings++;
                    }

                    Vector3 screen = cam.WorldToScreenPoint(shooter.transform.position + Vector3.up);
                    bool onScreen = screen.z > 0f && screen.x >= 0f && screen.x <= Screen.width && screen.y >= 0f && screen.y <= Screen.height;
                    if (onScreen || arrows >= MaxThreats) continue;

                    // The direction from the screen centre to the shooter. Behind the camera the projection flips.
                    Vector2 centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                    Vector2 dir = new Vector2(screen.x, screen.y) - centre;
                    if (screen.z < 0f) dir = -dir;
                    if (dir.sqrMagnitude < 1f) dir = Vector2.up;
                    dir.Normalize();
                    const float margin = 60f;
                    float halfW = Screen.width * 0.5f - margin;
                    float halfH = Screen.height * 0.5f - margin;
                    float reach = Mathf.Min(halfW / Mathf.Max(Mathf.Abs(dir.x), 0.0001f), halfH / Mathf.Max(Mathf.Abs(dir.y), 0.0001f));
                    Vector2 edge = centre + dir * reach;
                    if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, edge, null, out Vector2 local)) continue;
                    RectTransform arrow = threatArrows[arrows];
                    if (!arrow.gameObject.activeSelf) arrow.gameObject.SetActive(true);
                    arrow.anchoredPosition = local;
                    arrow.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f); // the sprite points up
                    threatArrowImages[arrows].color = telegraph ? new Color(1f, 0.15f, 0.1f) : aiming ? new Color(1f, 0.6f, 0.2f) : AlertArrow;
                    // The attack icon on the inner side of the arrow, upright.
                    RectTransform arrowIcon = arrowIcons[arrows];
                    arrowIconImages[arrows].enabled = icon != null;
                    if (!arrowIcon.gameObject.activeSelf) arrowIcon.gameObject.SetActive(true);
                    arrowIcon.anchoredPosition = local - dir * (32f + IconSize * 0.6f);
                    arrowIconImages[arrows].sprite = icon;
                    arrowIconImages[arrows].color = threatColour;
                    if (icon != null) ShownAttacks.Add(shooter.CurrentAttack);
                    arrows++;
                }
            }

            for (int i = rings; i < MaxThreats; i++) if (threatRings[i].gameObject.activeSelf) threatRings[i].gameObject.SetActive(false);
            for (int i = arrows; i < MaxThreats; i++) if (threatArrows[i].gameObject.activeSelf) threatArrows[i].gameObject.SetActive(false);
            for (int i = icons; i < MaxThreats; i++) if (threatIcons[i].gameObject.activeSelf) threatIcons[i].gameObject.SetActive(false);
            for (int i = arrows; i < MaxThreats; i++) if (arrowIcons[i].gameObject.activeSelf) arrowIcons[i].gameObject.SetActive(false);
            ActiveThreatIcons = icons;
            ActiveThreatRings = rings;
            ActiveThreatArrows = arrows;
        }

        /// <summary>The colour of an arrow for an alerted enemy that does not aim yet: pale, under the orange of an aim.</summary>
        public static readonly Color AlertArrow = new Color(1f, 0.85f, 0.45f, 0.6f);

        /// <summary>
        /// The enemy fights her and knows where she is: alerted, not dead, not cowering, not searching, and his fire team has
        /// not lost her. A training dummy (no brain) never counts.
        /// </summary>
        public static bool AlertedOnHer(DummyShooter shooter)
        {
            SoldierBrain brain = shooter.GetComponent<SoldierBrain>();
            if (brain == null || !brain.Alerted) return false;
            if (brain.Current == SoldierBrain.Phase.Dead || brain.Current == SoldierBrain.Phase.Cower || brain.Current == SoldierBrain.Phase.Search) return false;
            return brain.Team == null || !brain.Team.HerHidden;
        }

        private bool ToCanvas(Camera cam, Vector3 world, out Vector2 local)
        {
            Vector3 screen = cam.WorldToScreenPoint(world);
            local = Vector2.zero;
            return screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out local);
        }

        /// <summary>A triangle that points up. The arrow rotates to point at the shooter.</summary>
        private static Sprite MakeArrowSprite()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float t = y / (float)(size - 1); // 0 at the base, 1 at the tip
                float halfWidth = (1f - t) * (size * 0.5f - 2f);
                for (int x = 0; x < size; x++)
                {
                    bool inside = y >= 4 && Mathf.Abs(x - (size * 0.5f - 0.5f)) <= halfWidth;
                    px[y * size + x] = inside ? new Color32(255, 255, 255, 240) : new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            tex.filterMode = FilterMode.Bilinear;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
