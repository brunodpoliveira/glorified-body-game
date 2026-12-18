using UnityEngine;
using GlorifiedBody.Characters;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// An unarmed civilian (design §3.4: "unarmed civilians cower, run and beg"; §11.5, Bruno 2026-10-22: "an
    /// unarmed civvie will always run/cower"; the demo story: "the civilians who are not armed run, and the ones who
    /// cannot run kneel"). Bruno, 2026-10-25: "initially, the civvies walk back slowly"; "they'll only run and cower
    /// if the player kills one (guard, civvie doesn't matter)"; they tremble; they tend bodies like the others, the
    /// nurse "even if player on sight". It never attacks. Phases:
    ///   Idle: at its work until it knows she is there.
    ///   Wary: it knows (it sees her, it hears a shot, an alert or a power hit). The first sight screams (the alert
    ///         calls the armed ones in the radius). It walks backward, slowly, facing her, and keeps waryDistance.
    ///   Flee: it panics (it sees a death; Bruno, 2026-10-25: "after a kill"), then for good: it sprints to the spot
    ///         farthest from her. A hurt alone only alerts it (a direct hit kills a civilian anyway).
    ///   Cower: at the spot it takes its own pose (Bruno: "to avoid multiple npcs of being in exact same pose"): a
    ///         crouch with its back to her, the back flat on a wall (WallLean), a self-hug or a shaking stance (the
    ///         RFab fear presets, PoseOverride). Each civilian has its own variant, in turn.
    ///   Beg: she comes within begRange, or it has nowhere to go (a wall behind it on every side, or every route out
    ///        passes near her): it kneels, faces her and begs. When she walks away it cowers (panicked) or backs
    ///        away again.
    ///   Care: CorpseCare drags a body and does CPR (ICarer).
    /// A wary one that stands gives a startle, then a fear stance; with a wall behind it, it leans on the wall.
    /// A leaning one slides down the wall to the floor when she comes near, and begs from there (Bruno, 2026-10-25:
    /// "yes"). It stands up into the lean again when she leaves.
    /// Every second civilian (the lean and the shaking variants) begs with both hands up, the palms to her (PleaHands;
    /// Bruno, 2026-10-25: "hands raised in a plea could be one of the poses"). The others keep the hands low.
    /// A shock of the short stuns it (IStaggerable). It trembles while wary, cowering and begging (Tremble). The lift and the ragdoll suspend the body as they do
    /// a soldier's. The bark lines are the writer's (barks.csv). The poses are placeholders: the vendor crouch for the
    /// kneel and the cower (RFab gap 13). All numbers are PROPOSED.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class CivilianBrain : MonoBehaviour, IFearful, ICarer, IStaggerable, IDominable
    {
        public enum Phase { Idle, Wary, Flee, Cower, Beg, Care, Dead }

        // The lines are the writer's rows of its voice (barks.csv, BarkBook, 2026-11-13): a nurse says the nurse rows, a lab
        // worker the labworker rows of its personality (GAME_NOTES.md: the unarmed staff use the nurse and labworker rows).

        [SerializeField] private bool nurse;
        [Tooltip("A hider (the demo plan: the nurse in the W4 shower stall, the technician behind the W8 chair, the clerk in " +
                 "the G6 stall): it waits crouched at its place, makes no sound to the others, whispers when she comes " +
                 "near, and begs where it is when she finds it. It never runs. EnemySpawn sets it.")]
        [SerializeField] private bool hides;
        [SerializeField] private string hideLine = "";  // the whisper while she is near (the writer's line)
        [SerializeField] private string foundLine = ""; // the first words when she finds it
        [SerializeField, Min(0.5f)] private float whisperRange = 4.5f;
        [SerializeField, Min(0f)] private float foundRange = 2f; // 0: never found (she prays on)
        [SerializeField, Min(1f)] private float alertRadius = 25f;
        [SerializeField, Min(1f)] private float hearPowerRadius = 12f;
        [SerializeField, Min(1f)] private float waryDistance = 6f;   // m: the wary one backs away until she is this far
        [SerializeField, Min(0.5f)] private float backStep = 1.5f;   // m: one step of the walk back
        [SerializeField, Min(0.1f)] private float backReplanSeconds = 0.5f;
        [SerializeField, Min(0.5f)] private float begRange = 3f;
        [SerializeField, Min(0.5f)] private float begLeaveRange = 5f;
        [SerializeField, Min(0.5f)] private float cornerGain = 3f;   // m: a flee spot that gains less than this is no escape
        [SerializeField, Min(0.5f)] private float avoidRadius = 2f;  // m: a route that passes this near her is no escape
        [SerializeField, Min(1f)] private float fleeSeconds = 8f;
        [SerializeField, Min(0.5f)] private float begBarkSeconds = 3.5f;
        [SerializeField, Range(0f, 1f)] private float waryTremble = 0.6f;

        private IEnemyBody body;
        private Health health;
        private Tremble tremble;
        private Transform player;
        private float timer;
        private float nextBark;
        private float nextStep;
        private bool backing;
        private bool suspended;
        private float stunUntil;

        /// <summary>The pose over the controller (PoseOverride, WallLean).</summary>
        public enum Pose { Controller, Crouch, Startle, Shake, Hug, Lean, Sit }
        private PoseOverride poseOverride;
        private WallLean lean;
        private PleaHands plea;
        private bool startled;
        private int variant;
        private static int nextVariant;

        public Phase Current { get; private set; } = Phase.Idle;
        public bool Alerted { get; private set; }
        /// <summary>It saw a death or it was hurt: it runs and cowers from now on.</summary>
        public bool Panicked { get; private set; }
        public string AlertReason { get; private set; } = "";
        public string PanicReason { get; private set; } = "";
        public bool Retreating => Panicked && Current != Phase.Dead;
        public bool IsNurse => nurse;
        /// <summary>The "CIV:" kind of the barks to it (round 162): the nurse model is a woman, the lab worker a man (PROPOSED).</summary>
        public string CivKind => nurse ? "woman" : "man";
        public int Begs { get; private set; }
        public Vector3 Spot { get; private set; }
        public IEnemyBody Body => body;
        public Tremble Tremble => tremble;
        public WallLean Lean => lean;
        public PoseOverride PoseOverride => poseOverride;
        public PleaHands Plea => plea;
        /// <summary>It begs with both hands up (the lean and the shaking variants), else with the hands low.</summary>
        public bool PleadsWithHands => variant % 2 == 1;
        public Pose CurrentPose { get; private set; } = Pose.Controller;
        /// <summary>The cower of this civilian: 0 crouch, 1 wall lean, 2 self-hug, 3 shaking stance.</summary>
        public int Variant => variant;
        public bool Stunned => Time.time < stunUntil;
        private Vector3 Her => player != null ? player.position : body.TargetPosition;

        public void SetNurse(bool value) => nurse = value;

        /// <summary>Makes it a hider with the writer's lines (EnemySpawn).</summary>
        public void SetHider(string whisper, string found, float foundAt = 2f)
        {
            hides = true;
            foundRange = foundAt;
            hideLine = whisper ?? "";
            foundLine = found ?? "";
        }

        public bool Hides => hides;
        /// <summary>She found the hider: it begs where it is.</summary>
        public bool Found { get; private set; }
        public int Whispers { get; private set; }

        /// <summary>
        /// The hider waits: crouched, the face to its corner, silent to the others (no sight alert, no scream). Near her
        /// it whispers its line; close, it is found and begs where it is. A sound or a death near it does not move it.
        /// </summary>
        private void HideTick()
        {
            body.Stop();
            if (CurrentPose != Pose.Crouch) SetPose(Pose.Crouch);
            body.Crouch(true);
            tremble.Amount = 0.8f;
            if (player == null)
            {
                GameObject p = GameObject.FindWithTag("Player");
                player = p != null ? p.transform : null;
                if (player == null) return;
            }
            float gap = EnemyNav.Flat(transform.position, Her);
            if (foundRange > 0f && gap <= foundRange)
            {
                Found = true;
                Alerted = true;
                Panicked = true; // a cornered one never runs: Flee is off for a hider
                body.Track(player);
                Beg("found");
                if (!string.IsNullOrEmpty(foundLine))
                {
                    Bark.SayForced(gameObject, foundLine); // its own words first, then the plea
                    nextBark = Time.time + begBarkSeconds * 2f;
                }
                RunTelemetry.Event("hider_found", name);
                return;
            }
            if (gap <= whisperRange && !string.IsNullOrEmpty(hideLine) && Time.time >= nextBark && GlorifiedBody.Rooms.Room.Same(transform.position, player.position))
            {
                Bark.SayForced(gameObject, hideLine);
                Whispers++;
                nextBark = Time.time + 7f;
            }
        }
        /// <summary>Tests and bots: the cower variant (0 crouch, 1 wall lean, 2 self-hug, 3 shaking stance).</summary>
        public void SetVariant(int value) => variant = ((value % 4) + 4) % 4;

        private void Awake()
        {
            body = GetComponent<IEnemyBody>();
            health = GetComponent<Health>();
            tremble = GetComponent<Tremble>();
            if (tremble == null) tremble = gameObject.AddComponent<Tremble>();
            poseOverride = GetComponent<PoseOverride>();
            if (poseOverride == null) poseOverride = gameObject.AddComponent<PoseOverride>();
            lean = GetComponent<WallLean>();
            if (lean == null) lean = gameObject.AddComponent<WallLean>();
            plea = GetComponent<PleaHands>();
            if (plea == null) plea = gameObject.AddComponent<PleaHands>();
            // The arms down, not the guard's pistol stance (UnarmedArms; Bruno, 2026-11-28).
            if (!TryGetComponent(out UnarmedArms _)) gameObject.AddComponent<UnarmedArms>();
            variant = nextVariant++ % 4;
        }

        // The pose turn starts again in each room (2026-10-26: after a RETRY the wall leaner could be another civilian).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetVariants()
        {
            nextVariant = 0;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnRoomLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnRoomLoaded;
        }

        private static void OnRoomLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single) nextVariant = 0;
        }

        private void OnEnable()
        {
            health.OnDeath ??= new UnityEngine.Events.UnityEvent();
            health.OnDeath.AddListener(OnDeath);
            health.OnDamaged ??= new UnityEngine.Events.UnityEvent<float>();
            health.OnDamaged.AddListener(OnHurt);
            EnemyAlert.OnAlert += OnAlertHeard;
            HitEventBus.OnHit += OnHitHeard;
        }

        private void OnDisable()
        {
            health.OnDeath?.RemoveListener(OnDeath);
            health.OnDamaged?.RemoveListener(OnHurt);
            EnemyAlert.OnAlert -= OnAlertHeard;
            HitEventBus.OnHit -= OnHitHeard;
        }

        // ── Awareness ─────────────────────────────────────────────────

        /// <summary>It knows she is here: it backs away. The first to know screams, and the scream alerts the armed ones.</summary>
        /// <summary>A test room with its AI off (SoldierBrain.PassiveUntil): it stands still until the flag, or until mk_edgar takes its mind.</summary>
        public void PassiveUntil(string flag) => passiveFlag = flag;

        /// <summary>
        /// A fixed first run (the second scientist of H2, round 118: "the other one runs away to open the door, to no
        /// avail"): the first flee goes to this spot with these lines (the first at the start, the second when he gets
        /// there), and he cowers there. The flag goes up when he cowers. Later runs pick their own spot.
        /// </summary>
        public void SetEscape(Vector3 spot, string[] lines, string cowerFlag)
        {
            escapeSpot = spot;
            hasEscape = true;
            escapeLines = lines ?? new string[0];
            escapeCowerFlag = cowerFlag ?? "";
        }

        private Vector3 escapeSpot;
        private bool hasEscape;
        private string[] escapeLines = new string[0];
        private string escapeCowerFlag = "";
        private bool escapeRun;
        private bool escapeCowered;

        private string passiveFlag = "";
        private bool Passive => !string.IsNullOrEmpty(passiveFlag) && Mind == null && !GlorifiedBody.Saving.StoryFlags.Has(passiveFlag);

        public void Alert(string reason, bool callOthers)
        {
            if (Alerted || Current == Phase.Dead || body == null || Passive) return;
            if (hides && !Found) return; // it stays hidden: only she finds it
            if (player == null)
            {
                GameObject p = GameObject.FindWithTag("Player");
                player = p != null ? p.transform : null;
                if (player == null) return;
            }
            Alerted = true;
            AlertReason = reason;
            body.Track(player);
            RunTelemetry.Event("civilian_alerted", $"{name}:{reason}");
            if (callOthers) EnemyAlert.Raise(transform.position, alertRadius, "scream");
            if (!suspended && Current == Phase.Idle)
            {
                if (Panicked) Flee();
                else Wary();
            }
        }

        /// <summary>A death it saw, or a hurt: it runs and cowers from now on. A care goes on until it ends.</summary>
        public void Panic(string reason)
        {
            if (Panicked || Current == Phase.Dead || body == null || Passive) return;
            Panicked = true; // before the alert: an idle one runs at once, it does not back away first
            PanicReason = reason;
            panicLine = BarkSituation.Shock; // the first run after a kill: "shock"
            bool wasAlerted = Alerted;
            Alert(reason, callOthers: false);
            if (!Alerted) { Panicked = false; return; }
            RunTelemetry.Event("civilian_panic", $"{name}:{reason}");
            if (wasAlerted && !suspended && Current != Phase.Care) Flee();
        }
        private string panicLine = BarkSituation.Retreats;
        private bool sawHer;

        /// <summary>A death it saw (EnemyMorale): an unarmed civilian's fear limit is 0, so it always panics.</summary>
        public void Retreat(string reason) { if (Mind == null) Panic(reason); }

        public void Shock(float seconds, bool gruesome) { if (Mind == null) Panic(gruesome ? "gruesome death" : "death"); }

        private void OnAlertHeard(Vector3 origin, float radius, string reason)
        {
            if (Alerted || Current == Phase.Dead) return;
            if (EnemyNav.Flat(transform.position, origin) <= radius && GlorifiedBody.Rooms.Room.Hear(transform.position, origin)) Alert("heard " + reason, callOthers: false); // walls stop it two rooms away (2026-11-02)
        }

        // ── mk_edgar ──────────────────────────────────────────────────

        private bool kneeling;
        public Dominated Mind { get; private set; }
        public bool IsDominated => Mind != null;
        public bool IsDeadFigure => Current == Phase.Dead;

        public void BeginKneel()
        {
            if (Current == Phase.Dead) return;
            kneeling = true;
            if (Current == Phase.Care) GetComponent<CorpseCare>()?.Stop("kneel");
            SetPose(Pose.Controller);
            if (tremble != null) tremble.Amount = 0f;
            body.Stop();
            body.Crouch(true);
            KneelPose.Set(gameObject, true);
            Dominated.SayKneel(gameObject, fighter: false);
        }

        public void EndKneel()
        {
            if (!kneeling) return;
            kneeling = false;
            if (Current == Phase.Dead) return;
            body.Crouch(false);
            KneelPose.Set(gameObject, false);
        }

        public void TakeMind(Dominated mind)
        {
            EndKneel();
            Mind = mind;
            hides = false;
            Panicked = false;
            Current = Phase.Idle;
            SetPose(Pose.Controller);
            if (tremble != null) tremble.Amount = 0f;
        }

        public void ReleaseMind()
        {
            Mind = null;
            if (Current != Phase.Dead) Panic("released");
        }

        private void OnHurt(float amount)
        {
            if (health.IsDead) return;
            if (Mind != null) return;
            if (health.CurrentHealth > 0f) BarkVoice.Of(gameObject)?.SayNow(BarkSituation.Hit, 4f); // a nurse has no "hit" rows: no line; round 752: no line on the killing blow
            Alert("hurt", callOthers: true); // a hurt alerts it; only a kill makes it run (Bruno, 2026-10-25)
        }

        /// <summary>A shock of the short stuns it: it stops where it is, and a care stops.</summary>
        public void Stagger(float seconds)
        {
            if (Current == Phase.Dead || seconds <= 0f) return;
            Bark.Silence(gameObject); // a stun cuts the line (Bruno, 2026-11-16)
            stunUntil = Mathf.Max(stunUntil, Time.time + seconds);
            if (Current == Phase.Care) GetComponent<CorpseCare>()?.Stop("stunned");
            SetPose(Pose.Controller);
            body?.Stop();
        }

        private void OnHitHeard(HitInfo hit)
        {
            if (Alerted || Current == Phase.Dead || hit.Attacker == null || !hit.Attacker.CompareTag("Player")) return;
            if (EnemyNav.Flat(transform.position, hit.HitPoint) <= hearPowerRadius && GlorifiedBody.Rooms.Room.Hear(transform.position, hit.HitPoint)) Alert("power", callOthers: true);
        }

        private void OnDeath()
        {
            Bark.Silence(gameObject); // a death stops his line at once, its clip and its subtitle (Bruno, round 752: "Stop it at once"; as a stun, 2026-11-16)
            Current = Phase.Dead;
            tremble.Amount = 0f;
            plea.On = false;
            SetPose(Pose.Controller);
            body?.Stop();
        }

        // ── The care (CorpseCare) ─────────────────────────────────────

        /// <summary>Free to tend a body: alive, on its feet, not begging. A panicked one leaves its corner for it.</summary>
        public bool CanCare => Mind == null && !kneeling && Current != Phase.Dead && Current != Phase.Beg && Current != Phase.Care && !suspended && body != null;
        public bool CareIgnoresHer => nurse;
        // The care barks (barks.csv, the writer, 2026-10-25). The lab worker has no drag line, and no collar (Bruno).
        // The care barks (BarkBook): the nurse "goes to a body", the lab worker "starts the care"; both drag and do the CPR.
        public string CareStartLine => BarkBook.Line(gameObject, BarkSituation.StartsCare);
        public string DragLine => BarkBook.Line(gameObject, BarkSituation.Drags);
        public string CprLine => BarkBook.Line(gameObject, BarkSituation.Cpr);

        public bool TryBeginCare()
        {
            if (!CanCare) return false;
            Current = Phase.Care;
            backing = false;
            SetPose(Pose.Controller);
            body.Crouch(false);
            tremble.Amount = 0f; // the hands are busy (CorpseCare poses the arms)
            return true;
        }

        public void EndCare()
        {
            if (Current != Phase.Care) return;
            Current = Phase.Idle;
            if (!isActiveAndEnabled) return; // the room unloads (CorpseCare.OnDisable): no new phase, no bark
            if (!Alerted || suspended) { body.Stop(); return; }
            if (Panicked) Flee();
            else Wary();
        }

        // ── The phases ────────────────────────────────────────────────

        private void Wary()
        {
            Current = Phase.Wary;
            backing = false;
            nextStep = 0f;
            SetPose(Pose.Controller);
            body.Crouch(false);
            tremble.Amount = waryTremble;
            // The first sight: one who bargains talks to Ghost (round 133), the others say "spots Lucy" (a nurse: "backs away slowly").
            BarkVoice voice = BarkVoice.Of(gameObject);
            bool ghost = !sawHer && voice != null && voice.Personality == BarkVoice.Bargaining && BarkBook.Say(gameObject, BarkSituation.TalksToGhost, 2.6f);
            if (!ghost) BarkBook.Say(gameObject, BarkSituation.SpotsLucy, 2.2f);
            sawHer = true;
            RunTelemetry.Event("civilian_wary", name);
        }

        private void Flee()
        {
            if (hides) { Cower(); return; } // cornered: it stays where it hid
            tremble.Amount = 0f;
            SetPose(Pose.Controller);
            if (hasEscape && !escapeRun)
            {
                escapeRun = true;
                Spot = escapeSpot;
                Current = Phase.Flee;
                body.Crouch(false);
                body.MoveTo(Spot, MoveSpeed.Sprint);
                timer = fleeSeconds + 4f;
                if (escapeLines.Length > 0) Bark.SayForced(gameObject, escapeLines[0], 2.2f);
                else BarkBook.Say(gameObject, BarkSituation.Retreats); // a run with no lines of its own (the gallery H7, round 569): the stock fear bark
                panicLine = BarkSituation.Retreats;
                RunTelemetry.Event("civilian_flee", $"{name} to the fixed spot {Spot.x:0.0},{Spot.z:0.0}");
                return;
            }
            if (!EnemyNav.TryEscape(transform.position, Her, avoidRadius, cornerGain, out Vector3 spot))
            {
                // Nowhere to run: it kneels and begs when she is near, else it cowers where it stands.
                if (EnemyNav.Flat(transform.position, Her) <= begLeaveRange) Beg("cornered");
                else Cower();
                return;
            }
            Spot = spot;
            Current = Phase.Flee;
            body.Crouch(false);
            body.MoveTo(Spot, MoveSpeed.Sprint);
            timer = fleeSeconds;
            BarkBook.Say(gameObject, panicLine); // the first run after a kill: "shock", then "retreats, fear at the limit"
            panicLine = BarkSituation.Retreats;
            RunTelemetry.Event("civilian_flee", $"{name} to {Spot.x:0.0},{Spot.z:0.0}");
        }

        /// <summary>A runner to a fixed spot that stands still this long (s) takes its path again (T84).</summary>
        public const float StuckSeconds = 1f;
        private const int MostUnsticks = 8;
        private float stillSince = -1f;
        private Vector3 stillAt;
        private int unsticks;
        /// <summary>How many times this one took its path again on its fixed run; the tests read it.</summary>
        public int Unsticks => unsticks;

        /// <summary>
        /// The fixed run (EnemySpawn.escapeTo: the flight of the gallery H7, round 569) must reach its spot. T84 (2026-12-13): two of the
        /// four runners jammed at the fire door H7 to H8 (one off the NavMesh 0.4 m from the door, one cowered when its time ran out).
        /// A runner that stands still for StuckSeconds, far from its spot, runs to the spot again; one off the NavMesh, or still after
        /// that, goes onto the nearest NavMesh point 0.5 m on along its way (NavMeshAgent.Warp). Each try gives the run 1.5 s more.
        /// </summary>
        private void FlightUnstuck()
        {
            if (EnemyNav.Flat(transform.position, Spot) <= 1f || unsticks >= MostUnsticks) { stillSince = -1f; return; }
            if (stillSince < 0f || EnemyNav.Flat(transform.position, stillAt) > 0.15f)
            {
                stillSince = Time.time;
                stillAt = transform.position;
                return;
            }
            if (Time.time - stillSince < StuckSeconds) return;
            stillSince = Time.time;
            unsticks++;
            var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            bool warped = false;
            if (agent != null && agent.enabled && (!agent.isOnNavMesh || unsticks >= 2))
            {
                Vector3 from = transform.position, on = from;
                var path = new UnityEngine.AI.NavMeshPath();
                if (UnityEngine.AI.NavMesh.SamplePosition(from, out UnityEngine.AI.NavMeshHit near, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) on = near.position;
                if (UnityEngine.AI.NavMesh.CalculatePath(on, Spot, UnityEngine.AI.NavMesh.AllAreas, path) && path.corners.Length > 1)
                {
                    // 0.5 m on along the way.
                    float left = 0.5f;
                    for (int i = 1; i < path.corners.Length && left > 0f; i++)
                    {
                        float leg = Vector3.Distance(path.corners[i - 1], path.corners[i]);
                        on = Vector3.MoveTowards(path.corners[i - 1], path.corners[i], left);
                        left -= leg;
                    }
                }
                if (UnityEngine.AI.NavMesh.SamplePosition(on, out UnityEngine.AI.NavMeshHit hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas))
                {
                    agent.Warp(hit.position);
                    transform.position = hit.position;
                    warped = true;
                }
            }
            stillAt = transform.position;
            body.MoveTo(Spot, MoveSpeed.Sprint);
            timer += 1.5f;
            RunTelemetry.Event("civilian_unstuck", $"{name}:{(warped ? "warp" : "path")} at {transform.position.x:0.0},{transform.position.z:0.0}");
        }

        private void Cower()
        {
            Current = Phase.Cower;
            body.Stop();
            tremble.Amount = 1f;
            // Its own pose (Bruno, 2026-10-25): the crouch, the wall, the self-hug or the shaking stance.
            // The lean needs a wall close behind; with none, the self-hug stands in.
            bool leaning = variant == 1 && TryLean();
            if (!leaning) SetPose(variant == 0 ? Pose.Crouch : variant == 3 ? Pose.Shake : Pose.Hug);
            body.Crouch(CurrentPose == Pose.Crouch);
            if (escapeRun && escapeLines.Length > 1 && !escapeCowered) Bark.SayForced(gameObject, escapeLines[1], 2.4f);
            else BarkBook.Say(gameObject, BarkSituation.Cower);
            if (escapeRun && !escapeCowered && !string.IsNullOrEmpty(escapeCowerFlag)) GlorifiedBody.Saving.StoryFlags.Raise(escapeCowerFlag);
            if (escapeRun) escapeCowered = true;
            RunTelemetry.Event("civilian_cower", name);
        }

        private void Beg(string why)
        {
            Current = Phase.Beg;
            Begs++;
            backing = false;
            body.Stop();
            // On a wall it begs from the floor; else it kneels.
            if (OnWall) SetPose(Pose.Sit);
            else SetPose(Pose.Crouch);
            body.Crouch(CurrentPose == Pose.Crouch);
            tremble.Amount = 1f;
            BarkBook.Say(gameObject, BarkSituation.Begs, begBarkSeconds);
            nextBark = Time.time + begBarkSeconds;
            RunTelemetry.Event("civilian_beg", $"{name}:{why}");
        }

        private void Update()
        {
            if (body == null || Current == Phase.Dead) return;
            if (Time.deltaTime <= 0f) return;

            TryGetComponent(out TelekinesisLift lift); // round 477: no error string in the editor when it finds none
            if ((lift != null && lift.IsLifted) || RagdollBodies.IsDown(this))
            {
                if (!suspended)
                {
                    suspended = true;
                    SetPose(Pose.Controller);
                    if (Current == Phase.Care) GetComponent<CorpseCare>()?.Stop("held");
                    body.Suspend(true);
                }
                return;
            }
            if (Passive) return;
            if (suspended)
            {
                suspended = false;
                body.Suspend(false);
                if (Panicked) Flee();
                else if (Alerted) Wary();
            }
            if (kneeling)
            {
                body.Stop();
                return;
            }
            if (Mind != null)
            {
                Mind.TickWithoutAGun(body);
                return;
            }

            if (Stunned) { body.Stop(); return; }

            if (hides && !Found) { HideTick(); return; }
            if (!Alerted && Current != Phase.Care && body.CanSeeTarget) Alert("sight", callOthers: true);
            if (!Alerted || Current == Phase.Care) return;
            float gap = EnemyNav.Flat(transform.position, Her);

            switch (Current)
            {
                case Phase.Idle:
                    if (Panicked) Flee();
                    else Wary();
                    break;
                case Phase.Wary:
                    WaryTick(gap);
                    break;
                case Phase.Flee:
                    timer -= Time.deltaTime;
                    if (escapeRun) FlightUnstuck();
                    if (gap <= begRange * 0.7f) Beg("caught");
                    else if (timer <= 0f || (timer < fleeSeconds - 0.6f && EnemyNav.Flat(transform.position, Spot) <= 1f)) Cower();
                    break;
                case Phase.Cower:
                    body.Stop();
                    // The body slides on a little after Stop (the Invector walk): the lean variant looks for its wall
                    // again once it stands, every half second.
                    if (variant == 1 && CurrentPose != Pose.Lean && !body.IsMoving && Time.time >= nextStep)
                    {
                        nextStep = Time.time + 0.5f;
                        TryLean();
                    }
                    // The crouch: the back to her, the face to the wall. The lean keeps its back on the wall. The
                    // stances watch her.
                    if (CurrentPose == Pose.Crouch || CurrentPose == Pose.Controller) body.Face(transform.position - Her);
                    else if (!OnWall) body.Face(Her - transform.position);
                    WallSlide(gap);
                    if (gap <= begRange) Beg("near");
                    break;
                case Phase.Beg:
                    body.Stop();
                    if (!OnWall) body.Face(Her - transform.position);
                    if (gap > begLeaveRange && OnWall)
                    {
                        // Back up the wall into the lean, and the phase it came from.
                        SetPose(Pose.Lean);
                        Current = Panicked ? Phase.Cower : Phase.Wary;
                        backing = false;
                    }
                    else if (gap > begLeaveRange)
                    {
                        if (Panicked) Cower();
                        else Wary();
                    }
                    else if (Time.time >= nextBark)
                    {
                        BarkBook.Say(gameObject, BarkSituation.Begs, begBarkSeconds);
                        nextBark = Time.time + begBarkSeconds;
                    }
                    break;
            }
        }

        // After Update's phase change, before PleaHands (order 10) poses the arms.
        private void LateUpdate()
        {
            plea.On = Current == Phase.Beg && PleadsWithHands && !suspended && !Stunned;
        }

        private const float SlideSeconds = 0.8f; // the slide down the wall, PROPOSED

        /// <summary>On the wall, standing or on the floor: it slides down as she comes near, up as she leaves.</summary>
        private bool OnWall => CurrentPose == Pose.Lean || CurrentPose == Pose.Sit;

        private void WallSlide(float gap)
        {
            if (CurrentPose == Pose.Lean && gap <= begLeaveRange) SetPose(Pose.Sit);
            else if (CurrentPose == Pose.Sit && gap > begLeaveRange + 0.5f) SetPose(Pose.Lean);
        }

        /// <summary>The standing fear stance of this civilian: the shaking one or the self-hug.</summary>
        private Pose StandPose => variant % 2 == 0 ? Pose.Shake : Pose.Hug;

        /// <summary>The back flat on a wall close behind it, facing the room. False when no wall is close.</summary>
        private bool TryLean()
        {
            if (!WallLean.TryFindWall(transform.position, out Vector3 point, out Vector3 normal, out string why))
            {
                RunTelemetry.Event("civilian_no_wall", $"{name}: {why}");
                return false;
            }
            body.Stop();
            body.Face(normal);
            SetPose(Pose.Lean);
            lean.Begin(point, normal, player);
            RunTelemetry.Event("civilian_lean", name);
            return true;
        }

        /// <summary>The pose over the controller: a fear clip (PoseOverride), the wall (WallLean), or none.</summary>
        private void SetPose(Pose next)
        {
            if (next == CurrentPose || poseOverride == null) return;
            CurrentPose = next;
            if (next != Pose.Lean && next != Pose.Sit) lean.End();
            PoseClips clips = PoseClips.Load();
            switch (next)
            {
                case Pose.Startle: poseOverride.Play(clips != null ? clips.afraid : null, loop: false); break;
                case Pose.Shake: poseOverride.Play(clips != null ? clips.scared01 : null, loop: true); break;
                case Pose.Hug: poseOverride.Play(clips != null ? clips.scared02 : null, loop: true); break;
                // The slide down the wall and back up: a blend between the self-hug and the sit.
                case Pose.Lean: poseOverride.Play(clips != null ? clips.scared02 : null, loop: true, fade: SlideSeconds); break;
                case Pose.Sit: poseOverride.Play(clips != null ? clips.sit : null, loop: true, fade: SlideSeconds); break;
                default: poseOverride.Stop(); break;
            }
        }

        /// <summary>The slow walk back: facing her, one short step at a time, until she is waryDistance away.</summary>
        private void WaryTick(float gap)
        {
            if (gap <= begRange) { Beg("near"); return; }
            if (OnWall) { body.Stop(); WallSlide(gap); return; } // on the wall it stays: no step back is left
            Vector3 toHer = Her - transform.position;
            if (backing && gap >= waryDistance + 1f) backing = false;
            else if (!backing && gap < waryDistance) backing = true;
            if (!backing)
            {
                // It stands and watches her: a startle the first time, then its fear stance (or the wall).
                body.Stop();
                if (CurrentPose == Pose.Lean) return;
                body.Face(toHer);
                if (!startled) { startled = true; SetPose(Pose.Startle); }
                else if (CurrentPose != Pose.Startle || !poseOverride.Playing) SetPose(StandPose);
                return;
            }
            if (Time.time < nextStep) return;
            nextStep = Time.time + backReplanSeconds;
            if (EnemyNav.TryBackStep(transform.position, Her, backStep, out Vector3 step))
            {
                SetPose(Pose.Controller);
                body.StrafeTo(step, toHer);
                return;
            }
            // A wall behind it on every side: it begs when she is near, else it presses its back on the wall.
            if (gap <= begLeaveRange) Beg("cornered");
            else
            {
                body.Stop();
                if (CurrentPose != Pose.Lean && !TryLean())
                {
                    body.Face(toHer);
                    SetPose(StandPose);
                }
            }
        }
    }
}
