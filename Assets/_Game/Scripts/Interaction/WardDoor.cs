using System.Collections;
using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.Cameras;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Saving;
using GlorifiedBody.Subtitles;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// The double door of the patient room W3 (Bruno, 2026-11-27: "a double sized door on the patient room that Lucy will open and play a
    /// cinematic of rows and rows of patient rooms. She'll close it and if the player tries to interact she'll say that there's nothing but
    /// patient beds ahead, exploring it is a waste of time"). The first Interact: the world stops, the two leaves swing out, the camera cuts
    /// to the ward beyond (a set far under the map, on only for the shot) and pushes in slowly, then it cuts back and the leaves close.
    /// Each later Interact: her line (game/lines/W3_ward_door.md, from the RFab scene engine). The wall behind the leaves stays solid: she
    /// never walks through. The Interact key skips the shot. The flag is in the saves. The seconds are PROPOSED.
    /// </summary>
    public sealed class WardDoor : Interactable
    {
        public const float OpenSeconds = 1.1f, ShotSeconds = 5.5f, CloseSeconds = 0.9f;

        [Tooltip("The hinge of each leaf, and the angle of the leaf when it is open (signed: out of the room).")]
        public Transform leftHinge, rightHinge;
        public float leftOpen = -100f, rightOpen = 100f;
        [Tooltip("The ward beyond: off except in the shot.")]
        public GameObject beyond;
        [Tooltip("The camera of the shot at its start and at its end (plain transforms).")]
        public Transform shotFrom, shotTo;
        [Tooltip("A camera in the room that faces the door: the leaves open and close in it (a plain transform).")]
        public Transform doorShot;
        public float doorFov = 50f;
        public float shotFov = 52f;
        public string seenFlag = "w3_ward_door_seen";
        [TextArea] public string line = "";

        public bool Playing { get; private set; }
        /// <summary>The shots played (the tests).</summary>
        public int Shots { get; private set; }
        /// <summary>True while the camera looks at the ward beyond (the tests and the bot).</summary>
        public bool InShot { get; private set; }

        public bool Seen => StoryFlags.Has(seenFlag);

        public override bool Available => base.Available && !Playing;

        public override string Hint => Seen ? "the double door" : "open the double door";

        public override InteractKind KindFor(Interactor who) => InteractKind.Act;

        public override string TextFor(Interactor who) => "";

        private void Start()
        {
            if (beyond != null) beyond.SetActive(false);
        }

        public override string Confirm(Interactor who)
        {
            if (Playing) return "busy:" + name;
            if (!Seen)
            {
                StartCoroutine(Cinematic(who != null ? who.gameObject : null));
                return "ward_shot:" + name;
            }
            if (!string.IsNullOrEmpty(line))
                Voice.Say(who != null ? who.gameObject : gameObject, "lucy.ward_door", line, VoiceMode.World, SubtitleService.ReadSeconds(line));
            RunTelemetry.Event("ward_door_line", name);
            return "ward_line:" + name;
        }

        private IEnumerator Cinematic(GameObject lucy)
        {
            Playing = true;
            GameManager gm = GameManager.Instance;
            bool stopped = gm != null && gm.BeginCutscene();
            RunTelemetry.Event("ward_door_shot", name);
            if (lucy != null)
            {
                // She faces the door.
                Vector3 to = Vector3.ProjectOnPlane(Point - lucy.transform.position, Vector3.up);
                if (to.sqrMagnitude > 0.01f) lucy.transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
            }
            FixedCamera atDoor = Cam(doorShot, "ward_door", doorFov);
            if (atDoor != null) FixedCameraDirector.Instance?.Override(atDoor);
            yield return Swing(0f, 1f, OpenSeconds, Sfx.DoorOpen);
            yield return Shot();
            if (atDoor != null) FixedCameraDirector.Instance?.Override(atDoor);
            yield return Swing(1f, 0f, CloseSeconds, Sfx.DoorClose);
            yield return new WaitForSecondsRealtime(0.3f);
            if (atDoor != null)
            {
                FixedCameraDirector.Instance?.Override(null);
                Destroy(atDoor.gameObject);
                GlorifiedBody.Rooms.RoomTracker.Instance?.Recull();
            }
            StoryFlags.Raise(seenFlag);
            Shots++;
            if (stopped) gm.EndCutscene();
            Playing = false;
        }

        /// <summary>A camera of the shot at a pose (made for the shot only: the camera tests of the rooms never see it).</summary>
        private static FixedCamera Cam(Transform pose, string name, float fov)
        {
            if (pose == null) return null;
            var holder = new GameObject("WardDoor_" + name);
            holder.transform.SetPositionAndRotation(pose.position, pose.rotation);
            FixedCamera cam = holder.AddComponent<FixedCamera>();
            cam.cameraName = name;
            cam.fieldOfView = fov;
            return cam;
        }

        private IEnumerator Swing(float from, float to, float seconds, string sound)
        {
            Sfx.Play(sound, Point, 0.9f);
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                Leaves(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)));
                yield return null;
            }
            Leaves(to);
        }

        private void Leaves(float open)
        {
            if (leftHinge != null) leftHinge.localRotation = Quaternion.Euler(0f, leftOpen * open, 0f);
            if (rightHinge != null) rightHinge.localRotation = Quaternion.Euler(0f, rightOpen * open, 0f);
        }

        private IEnumerator Shot()
        {
            FixedCameraDirector director = FixedCameraDirector.Instance;
            Camera main = Camera.main;
            if (beyond == null || shotFrom == null || shotTo == null || director == null || main == null) yield break;
            beyond.SetActive(true);
            FixedCamera shot = Cam(shotFrom, "ward_beyond", shotFov);
            GameObject holder = shot.gameObject;
            float far = main.farClipPlane;
            main.farClipPlane = Mathf.Max(far, 160f);
            director.Override(shot);
            InShot = true;
            yield return null; // the cut lands before the first key test
            for (float t = 0f; t < ShotSeconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / ShotSeconds);
                main.transform.SetPositionAndRotation(Vector3.Lerp(shotFrom.position, shotTo.position, k), Quaternion.Slerp(shotFrom.rotation, shotTo.rotation, k));
                if (t > 0.6f && GameInput.GetActionDown(InputManager.GameAction.Interact, KeyCode.E)) break; // skip
                yield return null;
            }
            InShot = false;
            director.Override(null);
            main.farClipPlane = far;
            Destroy(holder);
            beyond.SetActive(false);
            GlorifiedBody.Rooms.RoomTracker.Instance?.Recull();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (beyond != null) beyond.SetActive(false);
        }
    }
}
