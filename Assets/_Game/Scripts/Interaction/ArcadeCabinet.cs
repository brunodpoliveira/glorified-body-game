using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using GlorifiedBody.Audio;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Subtitles;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// The Machina Ex Deus arcade cabinet (P84a, RULINGS round 270: "interacting with the machine gives the player the chance
    /// to see its attract mode, and insert coin(s) below"; the video: T56, round 273, take B). The attract loop plays on the
    /// cabinet's screen all the time, with its sound in 3D near the cabinet. Interact shows the attract mode full screen,
    /// in its 4:3 frame, and the world stops as for a log (GameState.Reading). Interact or Back closes it. She has no money,
    /// so she cannot play. Her words (RULINGS round 275, from RFab): afterViews[0] after the first view closes (her comment
    /// on the game), afterViews[1] after the second (the quarters), and nothing after a later view (she does not repeat
    /// herself). After the second, she asks the attendant across the shop for free play (askCounter, subtitles), only when
    /// the room gives the cabinet its counter (R1: the attendant) and before cutscene 11 (mk_edgar_unlocked).
    /// The prefab PF_Machina_cabinet (ArcadeCabinetSetup) holds the cabinet, the screen face and this component.
    /// </summary>
    public sealed class ArcadeCabinet : Interactable
    {
        public const float MinViewSeconds = 0.3f;

        public VideoClip clip;
        [Tooltip("The face on the cabinet's CRT that shows the loop.")]
        public Renderer face;
        [Tooltip("The loop plays from the start of the room. Off: a dark screen, and Interact does nothing.")]
        public bool powered = true;
        [Range(0f, 1f)] public float attractVolume = 0.35f;
        [Range(0f, 1f)] public float viewVolume = 0.9f;
        [Tooltip("The words of the hint: \"look at the arcade cabinet\".")]
        public string thing = "the arcade cabinet";
        [Serializable]
        public sealed class Line
        {
            public string speaker = "LUCY";
            [TextArea] public string text = "";
        }

        [Tooltip("Her words after each view closes: the first entry after view 1, the second after view 2. A later view: nothing (round 275). The writers give the words.")]
        [TextArea] public string[] afterViews = new string[0];
        [Tooltip("After her words of the last entry of afterViews: she asks the counter for free play (round 275, beat 3), as subtitles.")]
        public Line[] askCounter = new Line[0];
        [Tooltip("The person at the counter (R1: the attendant). Null or inactive: no askCounter. The level builder sets it.")]
        public GameObject counter;
        [Tooltip("No askCounter once this flag is up (cutscene 11 raises it in both branches).")]
        public string askCounterUntilFlag = PsychicPowers.EdgarFlag;
        public const float AskGap = 0.35f; // s between two lines of the exchange

        private VideoPlayer video;
        private AudioSource sound;
        private RenderTexture texture;
        private Material shown;
        private Material idle;
        private bool held;
        private GameObject view;
        private RawImage viewImage;
        private Text viewKeys;
        private float viewStart;
        private int viewFrame = -1, closedFrame = -1;
        private Interactor viewer;

        public bool IsPlaying => video != null && video.isPlaying;
        public bool IsViewing => view != null && view.activeSelf;
        public int Views { get; private set; }
        /// <summary>The frame the loop shows (tests: it moves while the room plays, it holds while the world stops).</summary>
        public long Frame => video != null ? video.frame : -1;
        public bool ShowsClip => face != null && shown != null && face.sharedMaterial == shown;
        public Texture ViewTexture => viewImage != null ? viewImage.texture : null;
        public AudioSource Sound => sound;
        /// <summary>The lines of askCounter said so far (tests).</summary>
        public int Asked { get; private set; }
        public bool Asking => asking != null;
        private Coroutine asking;

        private void Awake()
        {
            if (face != null) idle = face.sharedMaterial;
            var soundObj = new GameObject("CabinetSound");
            soundObj.transform.SetParent(face != null ? face.transform : transform, false);
            sound = soundObj.AddComponent<AudioSource>();
            Bind(false);
            if (clip == null) return;
            video = gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            GlorifiedBody.Core.VideoClips.Assign(video, clip);
            video.isLooping = true;
            video.renderMode = VideoRenderMode.RenderTexture;
            // Real time: the loop goes on in the full-screen view while the world stops. Update pauses it with the world.
            video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            video.audioOutputMode = VideoAudioOutputMode.AudioSource;
            video.SetTargetAudioSource(0, sound);
            video.waitForFirstFrame = true;
            video.skipOnDrop = true;
            texture = new RenderTexture(960, 720, 0, RenderTextureFormat.ARGB32) { name = name + "_Attract" };
            texture.Create();
            video.targetTexture = texture;
            shown = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name + "_Attract" };
            shown.SetTexture("_BaseMap", texture);
            shown.SetColor("_BaseColor", new Color(1.3f, 1.3f, 1.3f)); // a screen glows over the room's light
        }

        private void Start()
        {
            if (powered) PowerOn();
        }

        /// <summary>Starts the loop on the screen.</summary>
        public void PowerOn()
        {
            powered = true;
            if (video == null) return;
            if (face != null) face.sharedMaterial = shown;
            video.Play();
            RunTelemetry.Event("arcade_on", name);
        }

        /// <summary>Stops the loop: the screen goes dark.</summary>
        public void PowerOff()
        {
            if (IsViewing) Close("power");
            powered = false;
            if (video != null) video.Stop();
            if (face != null) face.sharedMaterial = idle;
        }

        // The sound of the cabinet in the room (3D, low), or of the view (flat, full, past the pause of the world).
        private void Bind(bool viewing)
        {
            GameAudio.Bind(sound, SoundChannel.Sfx, viewing ? viewVolume : attractVolume, spatial: !viewing);
            sound.ignoreListenerPause = viewing;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (IsViewing) Close("disabled");
        }

        private void OnDestroy()
        {
            if (view != null) Destroy(view);
            if (texture != null) { texture.Release(); Destroy(texture); }
            if (shown != null) Destroy(shown);
        }

        private void Update()
        {
            if (video == null || !powered) return;
            GameManager gm = GameManager.Instance;
            if (IsViewing)
            {
                if (Time.frameCount == viewFrame || Time.unscaledTime - viewStart < MinViewSeconds) return;
                if (GameInput.GetActionDown(InputManager.GameAction.Interact, KeyCode.E)
                    || GameInput.GetActionDown(InputManager.GameAction.Back, KeyCode.S)) Close("closed");
                return;
            }
            // The loop stops with the world (a pause, the inventory, a log, a cutscene) and goes on after it.
            bool stopped = gm != null && !gm.IsPlaying;
            if (stopped == held) return;
            held = stopped;
            if (held) video.Pause(); else video.Play();
        }

        // ── The full-screen view ──────────────────────────────────────

        /// <summary>Shows the attract mode full screen. False when it is off or the world does not play.</summary>
        public bool Open(Interactor who)
        {
            if (IsViewing || !powered || video == null) return false;
            GameManager gm = GameManager.Instance;
            if (gm != null && !gm.BeginReading()) return false;
            if (view == null) BuildView();
            view.SetActive(true);
            viewKeys.text = $"{MenuStyle.KeyTag(Key(InputManager.GameAction.Interact))} / {MenuStyle.KeyTag(Key(InputManager.GameAction.Back))}  CLOSE";
            viewer = who;
            viewStart = Time.unscaledTime;
            viewFrame = Time.frameCount;
            held = false;
            if (!video.isPlaying) video.Play();
            Bind(true);
            Views++;
            RunTelemetry.Event("arcade_view", name);
            return true;
        }

        /// <summary>Closes the view: the world goes on, the loop stays on the cabinet.</summary>
        public void Close(string why)
        {
            if (!IsViewing) return;
            view.SetActive(false);
            closedFrame = Time.frameCount;
            Bind(false);
            GameManager.Instance?.EndReading();
            RunTelemetry.Event("arcade_view_end", $"{name} {why}");
            string said = AfterView(Views);
            if (!string.IsNullOrEmpty(said) && viewer != null
                && viewer.ShowMessage(said, Mathf.Max(Interactor.MessageSeconds, 1f + 0.055f * said.Length), "arcade_comment:" + name + ":" + Views)
                && Views == afterViews.Length && CanAskCounter && asking == null)
                asking = StartCoroutine(AskCounter(viewer, said));
            viewer = null;
        }

        /// <summary>Her words after the view of this number closes (1: the first). Null after a later view.</summary>
        public string AfterView(int view) => afterViews != null && view >= 1 && view <= afterViews.Length ? afterViews[view - 1] : null;

        public bool CanAskCounter => askCounter != null && askCounter.Length > 0 && counter != null && counter.activeInHierarchy
            && (string.IsNullOrEmpty(askCounterUntilFlag) || !StoryFlags.Has(askCounterUntilFlag));

        // Beat 3: when her last words leave the message box, the exchange across the shop, one line after the other, in
        // game time (a pause holds it). It stops if the counter goes (cutscene 11).
        private IEnumerator AskCounter(Interactor who, string after)
        {
            yield return new WaitUntil(() => who == null || who.Current != Interactor.State.Message || who.Text != after);
            RunTelemetry.Event("arcade_ask_counter", name);
            string owner = "arcade_ask:" + name;
            foreach (Line line in askCounter)
            {
                if (!CanAskCounter) break;
                SubtitleService.Say(owner, line.speaker, line.text, 0f);
                Asked++;
                yield return new WaitForSeconds(SubtitleService.ReadSeconds(line.text) + AskGap);
            }
            SubtitleService.Hide(owner);
            asking = null;
        }

        private void BuildView()
        {
            view = new GameObject("ArcadeView_" + name, typeof(RectTransform));
            var canvas = view.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80; // over the HUD and the hint (InteractionUI: 75)
            var scaler = view.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            var black = new GameObject("Black", typeof(RectTransform), typeof(Image));
            black.transform.SetParent(view.transform, false);
            MenuStyle.Fill((RectTransform)black.transform, 0f);
            black.GetComponent<Image>().color = Color.black;
            // The cabinet's 4:3 screen, as tall as the frame leaves room for the keys.
            var imageObj = new GameObject("Attract", typeof(RectTransform));
            imageObj.transform.SetParent(view.transform, false);
            MenuStyle.Place((RectTransform)imageObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 26f), new Vector2(1312f, 984f));
            viewImage = imageObj.AddComponent<RawImage>();
            viewImage.texture = texture;
            viewImage.raycastTarget = false;
            viewKeys = MenuStyle.Words(view.transform, "Keys", "", MenuStyle.Head, 28, MenuStyle.Silver, TextAnchor.MiddleCenter);
            MenuStyle.Place(viewKeys.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(900f, 44f));
            viewKeys.supportRichText = true;
        }

        private static string Key(InputManager.GameAction action)
        {
            KeyCode key = InputManager.Instance != null ? InputManager.Instance.GetKey(action) : KeyCode.None;
            return key == KeyCode.None ? action.ToString() : InputManager.GetKeyDisplayName(key);
        }

        // ── Interact ──────────────────────────────────────────────────

        // Not on the frame the view closed: the same key press must not open it again.
        public override bool Available => powered && video != null && Time.frameCount != closedFrame && base.Available;
        public override string Hint => "look at " + thing;
        public override InteractKind KindFor(Interactor who) => InteractKind.Act;
        public override string TextFor(Interactor who) => "";
        public override string Confirm(Interactor who) => Open(who) ? "arcade_view:" + name : "arcade_busy:" + name;
    }
}
