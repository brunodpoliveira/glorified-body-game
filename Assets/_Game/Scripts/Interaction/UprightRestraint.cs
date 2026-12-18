using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// The upright restraint of the cell H1 (round 118, CANON: "the player starts restrained and must press the interact
    /// button repeatedly to set themselves free"; round 119, CANON: the drain line in the neck empties every MK bar, the
    /// earthed wire cage over the Crown grounds it). The wake sequence holds her in it (StepKind.Restraint): her feet
    /// stop and every MK bar goes to zero. Each Interact press pulls against the straps; the straps give one by one
    /// (the writer's cutscene 01, "Breaking free": 12 presses, no time limit, PROPOSED). At the last press the line tears
    /// out, the cage falls, the free flag and the lockdown flag go up (the Hold seals by protocol, DEMO_PLAN §5.0).
    /// </summary>
    public sealed class UprightRestraint : Interactable
    {
        public const int PressesNeeded = 12; // PROPOSED (cutscene 01, version 3)
        /// <summary>Raised when a test, a bot or a start past the wake frees her at once (ForceBreak).</summary>
        public const string ForcedFlag = "hold_free_forced";

        public string freeFlag = "hold_free";
        public string lockdownFlag = "hold_lockdown";
        [Tooltip("The straps, in the order they give (the wrists, the chest, the hips). Round 752: bands round her body (Act1Round752).")]
        public GameObject[] straps = new GameObject[0];
        public GameObject drainLine;
        public Transform cage;
        [Tooltip("Where the cage lies after it falls.")]
        public Vector3 cageFallen;
        [Tooltip("The pull waits for this story flag. Empty: at once (round 752: the tableau of round 647 is cut, the pull is open at once).")]
        public string readyFlag = "";
        [Tooltip("The frame alarm (round 647: it sounds once when she is free; round 752: then the cell is quiet). A sound key of Sfx; empty: none.")]
        public string alarmSound = "";
        public float alarmVolume = 0.9f;
        [Tooltip("Round 752: the frame puts her root at herPlace (yaw herYaw) when it holds her: there her back is on the backboard and the straps fit her body (Act1Round752 fits them there).")]
        public bool placeHer;
        public Vector3 herPlace;
        public float herYaw;

        public bool Holding { get; private set; }
        /// <summary>The presses that free her this time: PressesNeeded at the wake.</summary>
        public int Needed { get; private set; } = PressesNeeded;
        public bool Broken { get; private set; }
        public int Presses { get; private set; }
        /// <summary>How far the hold moved her root to her place in the frame, in metres (the tests log it).</summary>
        public float PlacedBy { get; private set; }

        private TankController tank;

        public override int Priority => 10;
        public override bool Available => base.Available && Holding && Ready;
        /// <summary>The pull is open: no ready flag, or it is up.</summary>
        public bool Ready => string.IsNullOrEmpty(readyFlag) || StoryFlags.Has(readyFlag);
        public override string Hint => "pull against the straps";
        public override InteractKind KindFor(Interactor who) => InteractKind.Act;
        public override string TextFor(Interactor who) => "";

        private void Start()
        {
            if (StoryFlags.Has(freeFlag)) ShowBroken();
        }

        /// <summary>She is strapped in: her feet stop and the drain line empties every MK bar.</summary>
        public void Hold(GameObject her)
        {
            if (Holding || Broken || her == null) return;
            tank = her.GetComponent<TankController>();
            tank?.LockMovement(true);
            if (placeHer)
            {
                // Her place in the frame: the controller is off for the move, as TankController.Teleport does (no floor snap: the place is on the floor).
                var body = her.GetComponent<CharacterController>();
                bool on = body != null && body.enabled;
                if (body != null) body.enabled = false;
                PlacedBy = Vector3.Distance(her.transform.position, herPlace);
                her.transform.SetPositionAndRotation(herPlace, Quaternion.Euler(0f, herYaw, 0f));
                Physics.SyncTransforms();
                if (body != null) body.enabled = on;
            }
            her.GetComponent<PsychicStats>()?.EmptyMk();
            Holding = true;
            Presses = 0;
            RunTelemetry.Event("restraint_hold", $"{name}, placed by {PlacedBy:0.000} m");
        }

        public override string Confirm(Interactor who)
        {
            if (!Holding) return "restraint:free";
            Presses++;
            int given = Mathf.Min(straps.Length, Presses * straps.Length / Mathf.Max(1, Needed));
            for (int i = 0; i < straps.Length; i++) if (straps[i] != null) straps[i].SetActive(i >= given);
            Sfx.Play(Sfx.RestraintCreak, Point + Vector3.up * 0.4f, 0.35f + 0.03f * Presses); // the frame creaks
            RunTelemetry.Event("restraint_pull", Presses.ToString());
            if (Presses >= Needed) Break();
            return "restraint:" + Presses;
        }

        /// <summary>The last press: the line tears out, the cage falls, she steps down, the Hold seals.</summary>
        public void Break()
        {
            if (Broken) return;
            Holding = false;
            Broken = true;
            ShowBroken();
            tank?.LockMovement(false);
            Sfx.Play(Sfx.CageFall, Point + Vector3.up * 1.6f, 1f); // the cage rings on the floor
            if (!string.IsNullOrEmpty(alarmSound)) Sfx.Play(alarmSound, Point + Vector3.up * 2.4f, alarmVolume); // the frame alarm, once (round 647)
            StoryFlags.Raise(freeFlag);
            if (!string.IsNullOrEmpty(lockdownFlag)) StoryFlags.Raise(lockdownFlag);
            RunTelemetry.Event("restraint_broken", name);
        }

        /// <summary>Tests and bots: every restraint that holds her lets go, as after the last press.</summary>
        public static void FreeAll()
        {
            foreach (UprightRestraint r in FindObjectsByType<UprightRestraint>(FindObjectsSortMode.None))
                if (r.Holding) r.ForceBreak();
        }

        /// <summary>Tests and bots: she is free at once, as after the last press.</summary>
        public void ForceBreak()
        {
            if (Holding) StoryFlags.Raise(ForcedFlag);
            while (Holding && Presses < Needed - 1) Presses++;
            Break();
        }

        private void ShowBroken()
        {
            Broken = true;
            foreach (GameObject strap in straps) if (strap != null) strap.SetActive(false);
            if (drainLine != null) drainLine.SetActive(false);
            if (cage != null) cage.SetPositionAndRotation(cageFallen, Quaternion.Euler(0f, 20f, 80f));
        }
    }
}
