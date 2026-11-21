using System.Collections;
using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// The softlock of the Hold (DEMO_PLAN §10.6 item 2; CANON, rounds 296, 297, 303, 307, 313, 314, 316 and 319). On the steel
    /// gurney. Two things start it:
    /// - the gurney falls into the gap before EXTEND while she is on the Hold's side (LostProp finds the fall and calls Begin);
    /// - in the airlock, with the glass door open and the tube not out, she lifts the gurney with mk_orzabal while its bar holds
    ///   less than rideMk (40, the cost of the ride, round 313) and no ORZABAL capsule is left to her: none carried, and the spare
    ///   capsule of the airlock taken (round 314). While a capsule is left, the lift only warns. A lift in any other room (the
    ///   Theater) never starts it.
    /// It is not a death: no death screen. Cutscene 02c plays (an alarm, the gas, the guards, the night nurse, then the rewind),
    /// and while its picture hides the room only she and the gurney go back to the airlock (round 314, option A: the world stays
    /// as it is): she at herSpot, the gurney by her at the edge of the gap (gurneySpot), the glass door open, her mk_orzabal bar
    /// filled up to rideMk (a bar above it stays, PROPOSED). After the first softlock only, the hint card shows over the held
    /// frame and Interact closes it (SoftlockHintCard). The checkpoint of the airlock saves when the card opens the glass door
    /// (a CheckpointPoint under a FlagGate, DemoHold.H5; PROPOSED moment): a death after it loads it, and then Start puts the
    /// gurney by her too.
    /// PROPOSED: the gurney shakes on the tile for shakeSeconds before the low-MK cut (warnSeconds for a warning), with the
    /// mk_orzabal bar flashing red with a mark at 40 MK (MkBarFlash) and the HUD warning beep.
    /// </summary>
    [DefaultExecutionOrder(-200)] // the bars are read before PsychicPowers spends them this frame (the refund of a refused lift)
    public sealed class HoldSoftlock : MonoBehaviour
    {
        public enum Cause { None, Fall, LowMk }

        /// <summary>A story flag: the first softlock showed the lesson (a save keeps it).</summary>
        public const string LessonFlag = "hold_softlock_lesson";

        /// <summary>The hint card (CANON, round 319: "the card looks good"). No title line (round 316).</summary>
        public const string Lesson =
            "Things and people you need to complete the level can be lost or killed for good.\n" +
            "When that happens, only a save or a checkpoint made before the loss brings them back.\n" +
            "Save when you can, and avoid overwriting saves. Use what you carry wisely.";

        [Tooltip("Cutscene 02c, the softlock (game/cutscenes/02c_the_softlock.md).")]
        public CutsceneAsset cutscene;
        [Tooltip("Where she stands after the rewind: the airlock, facing the glass door.")]
        public Transform herSpot;
        [Tooltip("Where the gurney stands after the rewind: by her, at the edge of the gap.")]
        public Transform gurneySpot;
        [Tooltip("The room of the low-MK check and of the restore.")]
        public string room = "H5";
        [Tooltip("The low-MK check waits for this flag (the card opened the glass door).")]
        public string openFlag = "";
        [Tooltip("Nothing happens when this flag is up (EXTEND: the tube is out).")]
        public string unlessFlag = "";
        [Tooltip("The glass door of the airlock: it stays open at the restore.")]
        public LockedDoor door;
        [Tooltip("The spare ORZABAL capsule of the airlock.")]
        public ItemPickup spareCapsule;
        [Tooltip("MK of the mk_orzabal bar the ride needs (round 313: 40). The restore fills the bar up to it.")]
        [Min(1f)] public float rideMk = 40f;
        [Min(0f)] public float shakeSeconds = 2f;
        [Min(0f)] public float warnSeconds = 0.6f;

        /// <summary>The softlocks of this session (the tests).</summary>
        public static int Softlocks { get; private set; }
        /// <summary>The low-MK lifts that only warned, because a capsule was left (the tests).</summary>
        public static int Warnings { get; private set; }
        /// <summary>The hint cards shown (the tests).</summary>
        public static int Lessons { get; private set; }
        public static Cause LastCause { get; private set; } = Cause.None;
        /// <summary>The highest the gurney rose over its floor during the last shake (the tests: it does not rise).</summary>
        public static float LastShakeRise { get; private set; }
        /// <summary>Seconds from the refused lift to the cut to 02c (the tests).</summary>
        public static float LastShakeSeconds { get; private set; }

        public bool Busy { get; private set; }
        public bool Shaking { get; private set; }

        private GameObject her;
        private PsychicStats stats;
        private TankController tank;
        private LostProp lost;
        private float barSeen, shortSeen;

        private void Awake() => lost = GetComponent<LostProp>();

        private void OnEnable()
        {
            if (!TelekinesisLift.Refusals.Contains(Refuse)) TelekinesisLift.Refusals.Add(Refuse);
        }

        private void OnDisable()
        {
            TelekinesisLift.Refusals.Remove(Refuse);
            if (powersHooked != null) powersHooked.OnResult -= OnPowerResult;
            powersHooked = null;
        }

        private PsychicPowers powersHooked;

        private void Start()
        {
            Find();
            // A load of the airlock's checkpoint (the door open, the tube not out): the gurney stands by her (round 307).
            if (Armed) PlaceGurney();
        }

        private void Update()
        {
            if (!Find()) return;
            barSeen = stats.Mk(PowerKind.Telekinesis);
            shortSeen = stats.Short;
        }

        private bool Find()
        {
            if (her != null && stats != null) return true;
            her = GameObject.FindWithTag("Player");
            if (her == null) return false;
            stats = her.GetComponentInChildren<PsychicStats>();
            tank = her.GetComponent<TankController>();
            PsychicPowers powers = her.GetComponentInChildren<PsychicPowers>();
            if (powers != null && powers != powersHooked)
            {
                if (powersHooked != null) powersHooked.OnResult -= OnPowerResult;
                powers.OnResult += OnPowerResult;
                powersHooked = powers;
            }
            return stats != null;
        }

        /// <summary>The door is open and the tube is not out: the airlock's rules hold.</summary>
        public bool Armed => (string.IsNullOrEmpty(openFlag) || StoryFlags.Has(openFlag)) && (string.IsNullOrEmpty(unlessFlag) || !StoryFlags.Has(unlessFlag));

        /// <summary>An ORZABAL capsule is left to her: one carried, or the spare one of the airlock not taken (round 314).</summary>
        public bool CapsuleLeft
        {
            get
            {
                DrugInventory drugs = her != null ? her.GetComponentInChildren<DrugInventory>() : null;
                if (drugs != null && drugs.Count(DrugType.NalconLift) > 0) return true;
                return spareCapsule != null && !spareCapsule.Taken && spareCapsule.gameObject.activeInHierarchy;
            }
        }

        private bool InRoom(Vector3 at)
        {
            GlorifiedBody.Rooms.Room r = GlorifiedBody.Rooms.Room.At(at + Vector3.up * 0.1f);
            return r != null && r.id == room;
        }

        /// <summary>A lift of the gurney would be refused now: she is in the airlock, armed, with less than rideMk before the lift.</summary>
        private bool TooLittle(float bar) => !Busy && Armed && her != null && InRoom(her.transform.position) && bar < rideMk - 0.001f;

        /// <summary>TelekinesisLift's check: a lift of this gurney with too little MK in the airlock does not start.</summary>
        private bool Refuse(GameObject victim, GameObject by)
        {
            if (victim != gameObject || !Find() || by == null || by.transform.root != her.transform.root) return false;
            bool busy = Busy; // the shake and the cutscene: no lift until the restore is done
            if (!busy && !TooLittle(barSeen)) return false;
            // The lift spent its MK before this check: it gets it back (the bar and the SHORT it filled).
            stats.DebugSetMk(PowerKind.Telekinesis, barSeen);
            stats.DebugSetShort(shortSeen);
            if (!busy) Refused();
            return true;
        }

        /// <summary>A lift with less than the lift's own cost never reaches TelekinesisLift: PsychicPowers says "no_nalcon".</summary>
        private void OnPowerResult(string result)
        {
            if (result != "no_nalcon" || powersHooked == null || powersHooked.Selected == null || powersHooked.Selected.kind != PowerKind.Telekinesis) return;
            if (powersHooked.HeldLift != null || !TooLittle(stats.Mk(PowerKind.Telekinesis)) || !Aimed()) return;
            Refused();
        }

        /// <summary>Her lift went to the gurney: it is her lock, or with no lock it is in front of her and in reach.</summary>
        private bool Aimed()
        {
            LockOnController lockOn = her.GetComponent<LockOnController>();
            if (lockOn != null && lockOn.CurrentTarget != null) return lockOn.CurrentTarget.gameObject == gameObject;
            Vector3 to = transform.position - her.transform.position;
            to.y = 0f;
            float reach = powersHooked.Selected != null ? powersHooked.Selected.range : 6f;
            return to.magnitude <= reach && Vector3.Angle(her.transform.forward, to) <= 60f;
        }

        private void Refused()
        {
            if (CapsuleLeft)
            {
                Warnings++;
                RunTelemetry.Event("softlock_warning", $"{name}: {barSeen:0} MK, a capsule is left");
                StartCoroutine(Warn());
                return;
            }
            Begin(Cause.LowMk);
        }

        private float lastWarnAt = -10f;

        /// <summary>A capsule is left: the bar warning, the gurney shakes a moment, and nothing else (round 314).</summary>
        private IEnumerator Warn()
        {
            Sfx.Ui(Sfx.HudNalconWarning, 0.8f);
            MkBarFlash.Show(rideMk / PsychicStats.MaxNalcon, warnSeconds + 0.6f);
            if (Shaking || Time.unscaledTime - lastWarnAt < warnSeconds) yield break;
            lastWarnAt = Time.unscaledTime;
            yield return Shake(warnSeconds);
        }

        /// <summary>Starts the softlock (LostProp for a fall, the low-MK lift). False when one runs.</summary>
        public bool Begin(Cause cause)
        {
            if (Busy) return false;
            StartCoroutine(Run(cause));
            return true;
        }

        private IEnumerator Run(Cause cause)
        {
            Busy = true;
            Find();
            LastCause = cause;
            Softlocks++;
            RunTelemetry.Event("softlock", $"{name}: {cause}, {(stats != null ? stats.Mk(PowerKind.Telekinesis) : 0f):0} MK");
            bool locked = false;
            if (cause == Cause.LowMk)
            {
                // What she sees first (PROPOSED): the gurney shakes on the tile and does not rise, the bar flashes, a beep; then the cut.
                if (tank != null) { tank.LockMovement(true); locked = true; }
                float t0 = Time.time;
                Sfx.Ui(Sfx.HudNalconWarning, 0.8f);
                MkBarFlash.Show(rideMk / PsychicStats.MaxNalcon, shakeSeconds);
                yield return Shake(shakeSeconds);
                LastShakeSeconds = Time.time - t0;
            }
            bool restored = false;
            if (cutscene != null && CutscenePlayer.Play(cutscene))
            {
                // The restore while the cutscene's picture hides the room (or at its end, after a fast skip).
                while (CutscenePlayer.IsPlaying && !CutscenePlayer.ShowsPicture) yield return null;
                Restore();
                restored = true;
                while (CutscenePlayer.IsPlaying) yield return null;
            }
            if (!restored)
            {
                // No cutscene could play (a doorway trip, another cutscene): the restore under a black fade.
                bool dark = false;
                ScreenFade.Out(CutscenePlayer.FadeSeconds, () => dark = true);
                float waited = 0f;
                while (!dark && waited < 2f) { waited += Time.unscaledDeltaTime; yield return null; }
                Restore();
                ScreenFade.In(CutscenePlayer.FadeSeconds);
            }
            if (locked && tank != null) tank.LockMovement(false);
            // The lesson, after the first softlock only (rounds 314, 316 and 319), over the held frame: the world waits.
            if (!StoryFlags.Has(LessonFlag))
            {
                StoryFlags.Raise(LessonFlag);
                Lessons++;
                yield return SoftlockHintCard.ShowUntilInteract(Lesson);
            }
            Busy = false;
        }

        /// <summary>The gurney shakes in place on the tile (it does not rise), for the seconds of world time.</summary>
        private IEnumerator Shake(float seconds)
        {
            Shaking = true;
            Rigidbody body = GetComponent<Rigidbody>();
            bool wasKinematic = body != null && body.isKinematic;
            if (body != null) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; body.isKinematic = true; }
            Vector3 at = transform.position;
            Quaternion turn = transform.rotation;
            float floor = at.y, rise = 0f, t = 0f;
            int beat = 0;
            while (t < seconds)
            {
                t += Time.deltaTime;
                beat++;
                // A small rattle across the tile, a turn of a degree or two; the wheels stay down.
                Vector3 side = transform.right * (Mathf.Sin(beat * 2.1f) * 0.018f) + transform.forward * (Mathf.Sin(beat * 1.3f) * 0.012f);
                transform.SetPositionAndRotation(at + side, turn * Quaternion.Euler(0f, Mathf.Sin(beat * 1.7f) * 1.5f, 0f));
                rise = Mathf.Max(rise, transform.position.y - floor);
                yield return null;
            }
            transform.SetPositionAndRotation(at, turn);
            if (body != null) { body.position = at; body.rotation = turn; body.isKinematic = wasKinematic; }
            Physics.SyncTransforms();
            LastShakeRise = rise;
            Shaking = false;
        }

        /// <summary>Only she and the gurney go back to the airlock; the world stays as it is (round 314, option A).</summary>
        public void Restore()
        {
            Find();
            PlaceGurney();
            if (her != null && herSpot != null)
            {
                if (tank != null) tank.Teleport(herSpot.position, herSpot.eulerAngles.y);
                else her.transform.SetPositionAndRotation(herSpot.position, herSpot.rotation);
            }
            if (door != null && !door.IsOpen) door.Open(true); // the glass door stays open
            // The bar fills up to the cost of the ride (round 313); a bar above it stays (PROPOSED). The next lift always works.
            if (stats != null && stats.Mk(PowerKind.Telekinesis) < rideMk) stats.DebugSetMk(PowerKind.Telekinesis, rideMk);
            Physics.SyncTransforms();
            if (lost != null) lost.MarkBack();
            RunTelemetry.Event("softlock_restore", $"{name} in {room}");
        }

        /// <summary>The gurney at rest by her spot, out of any hold.</summary>
        public void PlaceGurney()
        {
            if (gurneySpot == null) return;
            TelekinesisLift lift = GetComponent<TelekinesisLift>();
            Rigidbody body = GetComponent<Rigidbody>();
            if (lift != null)
            {
                // Out of the hold at once (PsychicPowers ends a carry whose lift is gone), with the physics a drop gives back.
                Destroy(lift);
                if (body != null)
                {
                    body.useGravity = true;
                    body.constraints = RigidbodyConstraints.None;
                }
                Collider c = GetComponent<Collider>();
                if (c != null && c.sharedMaterial != null && c.sharedMaterial.name.StartsWith("TK ")) c.sharedMaterial = null;
            }
            if (body != null)
            {
                if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
                body.position = gurneySpot.position;
                body.rotation = gurneySpot.rotation;
            }
            transform.SetPositionAndRotation(gurneySpot.position, gurneySpot.rotation);
            Physics.SyncTransforms();
        }
    }
}
