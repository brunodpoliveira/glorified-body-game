using UnityEngine;
using UnityEngine.AI;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// A steel roller shutter over a doorway (the Dining Hall G18, rounds 569 and 570: "steel shutters drop over the glass doors and the
    /// kitchen door when Lucy comes in"). It is down while downFlag is up and upFlag is not: the curtain rolls down out of its head box,
    /// its collider closes the doorway, and its NavMesh obstacle cuts the way, so no figure paths through. When upFlag goes up it rolls
    /// up into the box for good. A load sets it at once from the flags (a save keeps the flags). The transform stands on the floor at the
    /// middle of the doorway, +z into the room it locks, x along the doorway. The curtain's pivot is at its top, and it is built down:
    /// up is a scale of UpScale on y.
    /// </summary>
    public sealed class RollerShutter : MonoBehaviour
    {
        public string downFlag = "";
        public string upFlag = "";
        [Tooltip("The slats: the pivot at the top, built at the down size.")]
        public Transform curtain;
        [Tooltip("The solid in the doorway while it is down.")]
        public BoxCollider block;
        [Tooltip("The cut in the NavMesh while it is down.")]
        public NavMeshObstacle carve;
        [Min(0.05f)] public float dropSeconds = 0.9f;
        [Min(0.05f)] public float riseSeconds = 2.4f;
        public const float UpScale = 0.02f;

        public bool IsDown { get; private set; }
        /// <summary>How many times it moved (not at a load): the tests.</summary>
        public int Moves { get; private set; }
        /// <summary>The curtain is all the way down or all the way up.</summary>
        public bool Settled => Mathf.Approximately(shownScale, targetScale);
        /// <summary>The doorway's half width (m).</summary>
        public float HalfWidth => block != null ? block.size.x * 0.5f : 0.8f;

        public bool ShouldBeDown => !string.IsNullOrEmpty(downFlag) && StoryFlags.Has(downFlag) && (string.IsNullOrEmpty(upFlag) || !StoryFlags.Has(upFlag));

        private float shownScale = UpScale, targetScale = UpScale, speed = 1f;

        private void Awake()
        {
            IsDown = ShouldBeDown;
            targetScale = IsDown ? 1f : UpScale;
            Set(targetScale);
            Solid(IsDown);
        }

        private void OnEnable() => StoryFlags.OnChanged += OnFlag;
        private void OnDisable() => StoryFlags.OnChanged -= OnFlag;

        private void OnFlag(string changed)
        {
            if (changed != null && changed != downFlag && changed != upFlag) return;
            Apply(instant: changed == null);
        }

        /// <summary>Follows the flags: rolls down or up (instant at a load: no sound).</summary>
        public void Apply(bool instant)
        {
            bool down = ShouldBeDown;
            if (down == IsDown && !instant) return;
            IsDown = down;
            Solid(down);
            targetScale = down ? 1f : UpScale;
            if (instant) { Set(targetScale); return; }
            speed = (1f - UpScale) / (down ? dropSeconds : riseSeconds);
            Moves++;
            GlorifiedBody.Audio.Sfx.Play(GlorifiedBody.Audio.Sfx.ShutterRoll, transform.position + Vector3.up * 1.2f, 1f);
            RunTelemetry.Event(down ? "shutter_down" : "shutter_up", name);
        }

        private void Update()
        {
            if (Settled) return;
            Set(Mathf.MoveTowards(shownScale, targetScale, speed * Time.deltaTime));
        }

        private void Set(float s)
        {
            shownScale = s;
            if (curtain == null) return;
            Vector3 l = curtain.localScale;
            curtain.localScale = new Vector3(l.x, s, l.z);
            bool show = s > UpScale + 0.001f;
            foreach (Renderer r in curtain.GetComponentsInChildren<Renderer>(true)) r.enabled = show;
        }

        private void Solid(bool down)
        {
            if (block != null) block.enabled = down;
            if (carve != null) carve.enabled = down;
        }
    }
}
