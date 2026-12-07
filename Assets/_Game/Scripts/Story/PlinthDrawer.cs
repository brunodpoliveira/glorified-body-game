using System.Collections;
using GlorifiedBody.Audio;
using GlorifiedBody.Saving;
using UnityEngine;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The reward drawer of the art puzzle (round 586, item 4): the brass plate on the base of the giant Modesty ("MODESTY. AFTER
    /// ANTONIO CORRADINI, 1752.") slides out as a pharmacy dispensing drawer, with a click and a green light. It holds the second
    /// wind pill and one capsule of each power. PlinthReward opens it after the memory. A load with the flag up opens it at once.
    /// The contents stay inactive while the drawer is shut, so the Interact key cannot reach them through the stone.
    /// </summary>
    public sealed class PlinthDrawer : MonoBehaviour
    {
        public const string ClickSound = "drawer_click";

        [Tooltip("The story flag of the sorted plinths (DemoPublic.PlinthsFlag).")]
        public string flag = "";
        [Tooltip("The part that slides: the plate, the tray and the contents.")]
        public Transform slider;
        [Tooltip("The slide, in the local space of this object.")]
        public Vector3 slide = new Vector3(0f, 0f, 0.42f);
        [Min(0.05f)] public float seconds = 0.7f;
        [Tooltip("The pickups on the tray: shown only when the drawer is open.")]
        public GameObject contents;
        [Tooltip("The green lamp of the drawer: on when it is open.")]
        public Light lamp;
        [Tooltip("The lens of the lamp: shown only when the drawer is open.")]
        public GameObject lens;

        public bool IsOpen { get; private set; }
        /// <summary>How many times the drawer opened with its sound (the tests).</summary>
        public int Opens { get; private set; }

        private Vector3 shutAt;
        private bool started;

        private void Awake()
        {
            if (slider != null) shutAt = slider.localPosition;
            Show(false);
        }

        private void OnEnable() => StoryFlags.OnChanged += OnFlag;
        private void OnDisable() => StoryFlags.OnChanged -= OnFlag;

        private void Start()
        {
            started = true;
            if (!string.IsNullOrEmpty(flag) && StoryFlags.Has(flag) && !IsOpen) Open(false);
        }

        /// <summary>A load (changed null) puts the drawer where the flag says. A live raise waits for PlinthReward.</summary>
        private void OnFlag(string changed)
        {
            if (changed != null || !started) return;
            bool up = !string.IsNullOrEmpty(flag) && StoryFlags.Has(flag);
            if (up && !IsOpen) Open(false);
            else if (!up && IsOpen) Shut();
        }

        /// <summary>The drawer slides out, the click, the green light; the pills are on the tray.</summary>
        public void Open(bool animate)
        {
            if (IsOpen) return;
            IsOpen = true;
            StopAllCoroutines();
            Show(true);
            if (!animate || slider == null)
            {
                if (slider != null) slider.localPosition = shutAt + slide;
                return;
            }
            Opens++;
            StartCoroutine(Slide());
        }

        private IEnumerator Slide()
        {
            Sfx.Play(ClickSound, transform.position, 0.9f, 0.02f);
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / seconds);
                slider.localPosition = shutAt + slide * Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }
        }

        /// <summary>Back in (a load of a save before the puzzle, the tests).</summary>
        public void Shut()
        {
            StopAllCoroutines();
            IsOpen = false;
            if (slider != null) slider.localPosition = shutAt;
            Show(false);
        }

        private void Show(bool open)
        {
            if (contents != null) contents.SetActive(open);
            if (lamp != null) lamp.enabled = open;
            if (lens != null) lens.SetActive(open);
        }
    }
}
