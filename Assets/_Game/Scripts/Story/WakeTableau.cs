using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Cameras;
using GlorifiedBody.Characters;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Interaction;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The tableau of the wake (round 647, CANON: "she pulls first"). She hangs in the frame of the cell H1, and through the clear
    /// walls of the box she sees the Theater H4, bright: the nurse in red comes out of the booth, lays out a tray by the table under
    /// the steel arms, sets the arms, checks a clipboard, and goes back into the booth with the lights left on. Nobody speaks. Then
    /// the pull: the frame takes the Interact key only after the tableau (UprightRestraint.readyFlag = doneFlag).
    /// The nurse of the tableau is a figure of the catalog model with no game code (the same model as the booth nurse of round 633),
    /// so the booth nurse and her card logic (rounds 633 to 640) never move: she is hidden while the figure walks, and the figure
    /// ends at her place, where she shows again. A camera of the tableau (made here, not saved: the frame rule and the coverage
    /// tests do not see it) holds the view while it plays. The tests and bots free her at once (UprightRestraint.FreeAll): a broken
    /// frame ends the tableau in its last state.
    /// </summary>
    public sealed class WakeTableau : MonoBehaviour
    {
        [Serializable]
        public struct Stop
        {
            public Vector3 at;
            public float yaw;
            [Tooltip("The time she stands at the stop, in seconds.")]
            public float hold;
            [Tooltip("What she does there: door_open, door_close, tray, arm0, arm1, clipboard, or empty.")]
            public string act;
        }

        public UprightRestraint restraint;
        [Tooltip("Raised at the end: the frame takes the Interact key (UprightRestraint.readyFlag).")]
        public string doneFlag = "hold_h1_tableau";
        public string catalogId = "nurse";
        [Tooltip("The booth nurse of H4 (EnemySpawn Nurse_Booth): hidden while the tableau figure walks.")]
        public string boothNurse = "Nurse_Booth";
        public GlassDoor boothDoor;
        public Stop[] stops = new Stop[0];
        [Tooltip("The tray she lays out: hidden until she puts it down, then it stays.")]
        public GameObject tray;
        [Tooltip("The steel arms she sets: the machine turns about its column (armPivot) by armDegrees at each act arm0 and arm1.")]
        public Transform[] arms = new Transform[0];
        public Vector3 armPivot;
        public float armDegrees = 22f;
        public float armSeconds = 1.4f;
        [Tooltip("The clipboard in her hand at the check (a child of her right hand while she reads, then it lies on the table).")]
        public GameObject clipboard;
        public Vector3 clipboardRest;
        public Vector3 clipboardRestEuler;
        public float walkSpeed = 1.15f;
        [Header("The view while it plays")]
        public Vector3 viewAt;
        public Vector3 viewLook;
        public float viewFov = 34f;
        public string[] viewSees = new string[0];

        public static WakeTableau Instance { get; private set; }
        public bool Running { get; private set; }
        /// <summary>The acts done, in order (the tests read it).</summary>
        public readonly List<string> Done = new List<string>();
        public GameObject Figure { get; private set; }
        public FixedCamera View { get; private set; }

        private Animator animator;
        private readonly List<Renderer> hiddenNurse = new List<Renderer>();
        private bool handWas = true, handPaused;
        private Vector3 restScale = Vector3.one;
        private Vector3 leafShut;
        private int turns;
        private const int TurnsNeeded = 2;
        private Transform restParent;

        private void Awake() => Instance = this;
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (handPaused) { BuildingHand.Enabled = handWas; handPaused = false; }
        }

        private IEnumerator Start()
        {
            if (restraint != null && string.IsNullOrEmpty(restraint.readyFlag)) restraint.readyFlag = doneFlag;
            if (StoryFlags.Has(doneFlag) || (restraint != null && restraint.Broken)) { EndState(); yield break; }
            while (restraint != null && !restraint.Holding && !restraint.Broken) yield return null;
            if (restraint == null || restraint.Broken) { EndState(); yield break; }
            yield return Play();
        }

        private IEnumerator Play()
        {
            Running = true;
            RunTelemetry.Event("tableau_start", name);
            if (tray != null) tray.SetActive(false);
            if (boothDoor != null && boothDoor.leaf != null) leafShut = boothDoor.leaf.position;
            HideBoothNurse(true);
            Figure = MakeFigure();
            MakeView();
            // The building's hand waits: she is held in the frame and watches, she does not linger (its 20 s nudge flickered a lamp
            // over the door to H2 in the middle of the tableau).
            handWas = BuildingHand.Enabled;
            BuildingHand.Enabled = false;
            handPaused = true;
            for (int i = 0; i < stops.Length && !Stopped; i++)
            {
                Stop s = stops[i];
                if (Figure != null)
                    while (!Stopped && Flat(s.at - Figure.transform.position).magnitude > 0.05f)
                    {
                        Vector3 to = Flat(s.at - Figure.transform.position);
                        float step = walkSpeed * Time.deltaTime;
                        Figure.transform.position = to.magnitude <= step ? new Vector3(s.at.x, Figure.transform.position.y, s.at.z) : Figure.transform.position + to.normalized * step;
                        Figure.transform.rotation = Quaternion.RotateTowards(Figure.transform.rotation, Quaternion.LookRotation(to.normalized), 360f * Time.deltaTime);
                        Speed(0.5f);
                        yield return null;
                    }
                Speed(0f);
                float t = 0f;
                bool acted = false;
                Quaternion face = Quaternion.Euler(0f, s.yaw, 0f);
                while (!Stopped && t < s.hold)
                {
                    if (Figure != null) Figure.transform.rotation = Quaternion.RotateTowards(Figure.transform.rotation, face, 240f * Time.deltaTime);
                    if (!acted && t >= Mathf.Min(0.5f, s.hold * 0.4f)) { acted = true; Act(s.act); }
                    t += Time.deltaTime;
                    yield return null;
                }
                if (!acted && !Stopped) Act(s.act);
            }
            Finish();
        }

        /// <summary>The frame let go (a test or a bot freed her), or the figure is gone.</summary>
        private bool Stopped => restraint == null || restraint.Broken;

        private void Act(string act)
        {
            if (string.IsNullOrEmpty(act)) return;
            Done.Add(act);
            RunTelemetry.Event("tableau_act", act);
            switch (act)
            {
                case "door_open": Leaf(true); break;
                case "door_close": Leaf(false); break;
                case "tray": if (tray != null) tray.SetActive(true); break;
                case "arm0":
                case "arm1": Arm(false); break;
                case "clipboard": Hold(true); break;
                case "clipboard_down": Hold(false); break;
            }
        }

        /// <summary>One setting of the arms: the machine turns about its column, slowly (instant: at once, for the end state).</summary>
        private void Arm(bool instant)
        {
            if (turns >= TurnsNeeded) return;
            turns++;
            if (instant) { Turn(armDegrees); return; }
            StartCoroutine(TurnSlowly());
        }

        private IEnumerator TurnSlowly()
        {
            float done = 0f, t = 0f;
            while (t < armSeconds)
            {
                t += Time.deltaTime;
                float want = armDegrees * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / armSeconds));
                Turn(want - done);
                done = want;
                yield return null;
            }
        }

        private void Turn(float degrees)
        {
            foreach (Transform a in arms) if (a != null) a.RotateAround(armPivot, Vector3.up, degrees);
        }

        private void Leaf(bool open)
        {
            if (boothDoor == null || boothDoor.leaf == null || boothDoor.IsOpen || boothDoor.IsBroken) return;
            boothDoor.leaf.position = open ? leafShut + boothDoor.openOffset : leafShut;
        }

        private void Hold(bool inHand)
        {
            if (clipboard == null) return;
            if (restParent == null) { restParent = clipboard.transform.parent; restScale = clipboard.transform.localScale; }
            clipboard.SetActive(true);
            Transform hand = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (inHand && hand != null)
            {
                // World space: the bones of the model carry the import scale (a local offset or scale under the hand made the
                // clipboard metres wide, a wall over the view of the tableau).
                clipboard.transform.SetParent(hand, true);
                clipboard.transform.SetPositionAndRotation(hand.position + hand.rotation * new Vector3(0f, 0.08f, 0.06f), hand.rotation * Quaternion.Euler(0f, 0f, 90f));
            }
            else
            {
                clipboard.transform.SetParent(restParent != null ? restParent : transform, false);
                clipboard.transform.localScale = restScale;
                clipboard.transform.SetPositionAndRotation(clipboardRest, Quaternion.Euler(clipboardRestEuler));
            }
        }

        private void Finish()
        {
            // The end state whatever happened on the way: the tray out, the arms set, the clipboard down, the door shut, the booth nurse back.
            if (tray != null) tray.SetActive(true);
            while (turns < TurnsNeeded) Arm(true);
            Hold(false);
            Leaf(false);
            if (Figure != null) Destroy(Figure);
            Figure = null;
            HideBoothNurse(false);
            if (handPaused) { BuildingHand.Enabled = handWas; handPaused = false; }
            if (View != null)
            {
                if (FixedCameraDirector.Instance != null) FixedCameraDirector.Instance.Override(null);
                Destroy(View.gameObject);
                View = null;
            }
            Running = false;
            StoryFlags.Raise(doneFlag);
            RunTelemetry.Event("tableau_done", string.Join(",", Done));
        }

        /// <summary>A load or a start past the tableau: the theater as she left it.</summary>
        private void EndState()
        {
            if (tray != null) tray.SetActive(true);
            while (turns < TurnsNeeded) Arm(true);
            Hold(false);
            if (!StoryFlags.Has(doneFlag)) StoryFlags.Raise(doneFlag);
        }

        private GameObject MakeFigure()
        {
            CharacterCatalog catalog = CharacterCatalog.Load();
            CharacterEntry entry = catalog != null ? catalog.Find(catalogId) : null;
            if (entry == null || entry.prefab == null || stops.Length == 0) { Debug.LogWarning($"[WakeTableau] no catalog model '{catalogId}': the tableau has no figure"); return null; }
            GameObject fig = Instantiate(entry.prefab, stops[0].at, Quaternion.Euler(0f, stops[0].yaw, 0f));
            fig.name = "Tableau_Nurse";
            // A model and its animator: no game code, no physics (as the death stage).
            foreach (MonoBehaviour b in fig.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(b);
            foreach (Collider c in fig.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (Rigidbody r in fig.GetComponentsInChildren<Rigidbody>(true)) r.isKinematic = true;
            animator = fig.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            return fig;
        }

        private void Speed(float v)
        {
            if (animator != null && animator.runtimeAnimatorController != null) animator.SetFloat("Speed", v);
        }

        private void MakeView()
        {
            if (FixedCameraDirector.Instance == null || viewLook == viewAt) return;
            var go = new GameObject("Cam_H1_tableau");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(viewAt, Quaternion.LookRotation(viewLook - viewAt));
            View = go.AddComponent<FixedCamera>();
            View.cameraName = "Cam_H1_tableau";
            View.fieldOfView = viewFov;
            View.sees = viewSees;
            FixedCameraDirector.Instance.Override(View);
        }

        private void HideBoothNurse(bool hide)
        {
            if (hide)
            {
                hiddenNurse.Clear();
                foreach (GameObject g in GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                {
                    if (g.name != boothNurse || g.GetComponentInChildren<Animator>() == null) continue;
                    // forceRenderingOff, not enabled: the room cull turns enabled on and off by itself (RoomTracker.Show).
                    foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
                        if (!r.forceRenderingOff) { r.forceRenderingOff = true; hiddenNurse.Add(r); }
                }
            }
            else
            {
                foreach (Renderer r in hiddenNurse) if (r != null) r.forceRenderingOff = false;
                hiddenNurse.Clear();
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
