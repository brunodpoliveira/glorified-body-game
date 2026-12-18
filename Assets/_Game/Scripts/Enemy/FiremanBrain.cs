using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rendering;
using GlorifiedBody.Rooms;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// A fireman (DEMO_PLAN §3.5 rules 4 and 5; Bruno, RULINGS rounds 526 and 531). The FiremanDirector brings three to a room after a
    /// fire, one of each type (Bruno, 2026-11-28: "one type of fireman has the axe, the other the extinguisher, the other one the
    /// grenade"): A the fire axe W10a (AxeHold), B the gas launcher W5a, C the extinguisher (ExtinguisherHold).
    ///   Work: he walks to spots of the room. C sprays his extinguisher on each spot ("the sprinklers put out fires, but the fireman
    ///         still uses fire extinguishers on random spots of the room anyway"). B fires a CO2 canister at a fire of the room, if
    ///         one burns (rule 5: "at the fire, not at her"). A first does CPR on a body of the room (CorpseCare).
    ///   Notice: "the firemen start non-chalant and only notice lucy if she gets close to them": when she comes within NoticeMetres
    ///         he stops, faces her and says a line, then goes back to work. Neutral: "neither scared nor hostile".
    ///   Provoked: "they only run/attack if attacked or if she feeds on a body": A and C run out of the room and cower; B fires CO2
    ///         canisters at her (the soldiers' knock-out gas, DEMO_PLAN §3.5 rule 6; the game over fireman_gas).
    /// An unarmed civilian for the rest of the game (EnemyMorale rank UnarmedCivilian: the exp, the feed). No fear brain: the deaths
    /// he sees do not move him. The lines: barks.csv, fireman_* (from the dialogue route, PROPOSED). The numbers are PROPOSED.
    /// </summary>
    public sealed class FiremanBrain : MonoBehaviour, ICarer, IStaggerable
    {
        public const float NoticeMetres = 3.5f, NoticeSeconds = 2.2f, NoticeGap = 25f, FeedSightMetres = 20f;
        public const float SprayMetres = 2.2f, SpraySeconds = 2.2f, WorkLineGap = 14f;
        public const float FightMin = 6f, FightMax = 9f, CanisterGap = 3.5f;
        public const string KillerId = "fireman_gas";

        public enum State { Work, Care, Notice, Run, Cower, Fight, Dead }

        /// <summary>The three types (round 531): A the axe, B the gas launcher, C the extinguisher.</summary>
        public const int Axe = 0, Launcher = 1, Extinguisher = 2;
        public const float FireCanisterGap = 6f;

        [Tooltip("0: fireman A, the axe (the CPR, then he runs when provoked). 1: fireman B, the gas launcher (he fights). 2: fireman C, the extinguisher (he runs).")]
        public int role;
        public string roomId = "";

        public State Current { get; private set; } = State.Work;
        public bool Provoked { get; private set; }
        public string ProvokedBy { get; private set; } = "";
        public int Sprays { get; private set; }
        public int Canisters { get; private set; }
        public int Notices { get; private set; }
        public bool Spraying => sprayUntil > Time.time;

        private static readonly List<FiremanBrain> all = new List<FiremanBrain>();
        public static IReadOnlyList<FiremanBrain> All => all;

        private IEnemyBody body;
        private Health health;
        private CorpseCare care;
        private Transform lucy;
        private ParticleSystem spray;
        private Vector3 workSpot;
        private float sprayUntil, nextWorkAt, stateUntil, staggerUntil, nextNotice, nextWorkLine, nextCanister, nextMoveAt;
        private int lineIndex;
        private bool startedCare;
        private static Material puff;
        private Transform launcher, launcherGrip, launcherMuzzle, launcherSupport, rightHand;
        private Transform lUpper, lLower, lHand, rUpper, rLower;
        private GameObject extinguisher, axe;
        private AxeHold axeHold;
        private Vector3? fireTarget;
        private float fireAimUntil;
        private UnarmedArms arms;
        private ExtinguisherHold hold;

        // The gas soldier's launcher hold (Bruno, 2026-11-28: "just recycle the gas grenadier's anims"): Invector's launcher set
        // (UpperBody_ID 3) in the aim; the launcher sits in both fists by HandGrip (the turn from the aim, not the hand frame).
        private const int LauncherUpperBody = 3;
        private static readonly int UpperBodyParam = Animator.StringToHash("UpperBody_ID"), IsAimingParam = Animator.StringToHash("IsAiming");
        private static readonly Vector3 LeftElbowHint = new Vector3(-0.5f, 0.85f, 0.1f);
        private Animator anim;
        private HandGrip launcherRight, launcherLeft;

        /// <summary>The launcher (the tests), or null.</summary>
        public Transform LauncherGun => launcher;

        /// <summary>The fists on the launcher (the tests).</summary>
        public HandGrip LauncherRightGrip => launcherRight;
        public HandGrip LauncherLeftGrip => launcherLeft;

        /// <summary>The roll of the launcher now (the tests): degrees between its up and the world up, about the barrel.</summary>
        public float LauncherRoll { get; private set; }

        /// <summary>How far his hands are from the grip and the fore-grip of the launcher (the tests), in metres.</summary>
        public float LauncherHandMiss { get; private set; }

        /// <summary>The two-hand carry of the fire axe (fireman A), or null.</summary>
        public AxeHold AxeCarry => axeHold;

        /// <summary>The two-hand hold of the extinguisher (bottle and nozzle), or null.</summary>
        public ExtinguisherHold Hold => hold;

        private void Awake()
        {
            body = GetComponent<IEnemyBody>();
            health = GetComponent<Health>();
            care = GetComponent<CorpseCare>();
            launcher = transform.Find("Launcher");
            launcherGrip = launcher != null ? launcher.Find("grip") : null;
            launcherMuzzle = launcher != null ? Deep(launcher, "muzzle") : null;
            launcherSupport = launcher != null ? launcher.Find("support") : null;
            Transform ext = Deep(transform, "Extinguisher");
            extinguisher = ext != null ? ext.gameObject : null;
            Animator a = GetComponentInChildren<Animator>();
            rightHand = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (a != null && a.isHuman)
            {
                lUpper = a.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                lLower = a.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                lHand = a.GetBoneTransform(HumanBodyBones.LeftHand);
                rUpper = a.GetBoneTransform(HumanBodyBones.RightUpperArm);
                rLower = a.GetBoneTransform(HumanBodyBones.RightLowerArm);
            }
            anim = a;
            launcherRight = HandGrip.Of(a, right: true);
            launcherLeft = HandGrip.Of(a, right: false);
            Transform axeT = Deep(transform, "Axe");
            axe = axeT != null ? axeT.gameObject : null;
            if (axe != null)
            {
                axeHold = GetComponent<AxeHold>();
                if (axeHold == null) axeHold = gameObject.AddComponent<AxeHold>();
            }
            if (extinguisher != null)
            {
                hold = GetComponent<ExtinguisherHold>();
                if (hold == null) hold = gameObject.AddComponent<ExtinguisherHold>();
            }
            arms = GetComponent<UnarmedArms>();
            if (arms == null) arms = gameObject.AddComponent<UnarmedArms>();
        }

        /// <summary>The weight of the arm layers now (the tests): 0 (UnarmedArms, the IK holds the extinguisher), 1 while B aims the launcher.</summary>
        public float ArmLayerWeight => arms != null ? arms.Weight : 0f;

        /// <summary>
        /// The arms. B in the fight: the gas soldier's launcher set of the controller, aimed. Else the arm layers stay off and the
        /// IK holds the extinguisher (ExtinguisherHold); it goes on the floor for the CPR and at the death.
        /// </summary>
        private void Arms()
        {
            bool aims = LauncherOut && (Current == State.Fight || Time.time < fireAimUntil);
            // B aims with the gas soldier's set. At work he carries the launcher in his right hand at his side, the muzzle down, and his
            // left arm swings free (a two-hand low ready left the left fist 34 to 47 degrees across the fore-grip in four tries).
            if (arms != null) arms.Armed = aims;
            if (anim != null)
            {
                anim.SetFloat(UpperBodyParam, aims ? LauncherUpperBody : 0f);
                anim.SetBool(IsAimingParam, aims);
            }
            if (hold != null)
            {
                hold.Holding = Current != State.Care && Current != State.Dead;
                if (!Spraying) hold.AimAt = null;
            }
            if (axeHold != null) axeHold.Holding = Current != State.Care && Current != State.Dead;
        }

        private static Transform Deep(Transform t, string name)
        {
            foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
            return null;
        }

        /// <summary>The launcher is out (fireman B fights; Bruno, 2026-11-28: the gas soldier's launcher in his hand).</summary>
        public bool LauncherOut => launcher != null && launcher.gameObject.activeSelf;

        private void DrawLauncher()
        {
            if (launcher == null) return;
            if (extinguisher != null) extinguisher.SetActive(false);
            launcher.gameObject.SetActive(true);
        }

        /// <summary>
        /// The launcher in both fists, after the gas soldier's aim clip of the frame. Its turn comes from the aim and the world up,
        /// never from the hand frame (Bruno, 2026-11-28: "the gas launcher is sideways": the rigs have different hand axes). The
        /// right fist closes on the pistol grip and the gun's grip goes into it. The left fist holds the fore-grip from below.
        /// </summary>
        private void LateUpdate()
        {
            if (!LauncherOut || rightHand == null || Current == State.Dead || launcherRight == null) return;
            Vector3 from = launcherRight.GripPoint;
            bool atHer = Current == State.Fight, atFire = !atHer && fireTarget.HasValue && Time.time < fireAimUntil;
            Vector3 target = atHer && lucy != null ? lucy.position + Vector3.up * 1.0f
                : atFire ? fireTarget.Value + Vector3.up * 0.3f
                : from + Flat(transform.forward) * 0.6f + Vector3.down * 1.0f; // the carry: the muzzle down and a little forward, at his side
            Vector3 aim = target - from;
            Quaternion turn = Quaternion.LookRotation(aim.sqrMagnitude > 0.01f ? aim.normalized : transform.forward, Vector3.up);
            Vector3 gunUp = turn * Vector3.up, gunRight = turn * Vector3.right, gunForward = turn * Vector3.forward;
            Vector3 gripKnuckles = (-gunUp * 0.95f - gunForward * 0.3f).normalized;
            if (atHer || atFire)
            {
                // The aim stands on the gas soldier's clip (Arms): it puts the body and the height of the hand. The arm IK then lays the
                // forearm along the barrel (the elbow behind and below the fist), so the fist closes on the pistol grip with the palm to
                // the side (Bruno, 2026-11-28: "the right hand is not gripping the nade grip correctly, and it is rotated at an unnatural angle").
                Vector3 elbowBack = from - gunForward * 0.35f + Vector3.down * 0.22f + gunRight * 0.12f;
                launcherRight.HoldBest(1, from, -gripKnuckles, -gunRight, rUpper, rLower, elbowBack, 0.4f);
            }
            else
            {
                // The carry: the right fist on the grip at his right hip, the arm down.
                Vector3 hip = transform.position + transform.rotation * new Vector3(0.24f, 0.86f, 0.08f);
                launcherRight.HoldBest(0, hip, -gripKnuckles, -gunRight, rUpper, rLower, hip + transform.right * 0.15f + Vector3.up * 0.3f - transform.forward * 0.1f, 0.4f);
            }
            Vector3 fist = launcherRight.GripPoint;
            launcher.rotation = turn;
            Vector3 grip = launcherGrip != null ? launcherGrip.position - launcher.position : Vector3.zero;
            launcher.position = fist - grip;
            LauncherRoll = Vector3.Angle(Vector3.ProjectOnPlane(launcher.up, launcher.forward), Vector3.ProjectOnPlane(Vector3.up, launcher.forward));
            LauncherHandMiss = 0f;
            if (launcherSupport == null || launcherLeft == null || !(atHer || atFire)) return; // the carry: one hand
            Vector3 leftPalm = (gunUp * 0.8f + gunRight * 0.6f).normalized, leftHint = transform.position + transform.rotation * LeftElbowHint;
            for (int pass = 0; pass < 3; pass++)
            {
                launcherLeft.HoldBest(atHer || atFire ? 1 : 0, launcherSupport.position, gunForward, leftPalm, lUpper, lLower, leftHint, 0.4f);
                Vector3 short_ = launcherLeft.GripPoint - launcherSupport.position;
                LauncherHandMiss = short_.magnitude;
                if (LauncherHandMiss < 0.02f) break;
                // The left arm is short of the fore-grip: the gun comes back toward him, and the right fist follows it.
                launcher.position += short_;
                Vector3 gripAt = launcherGrip != null ? launcherGrip.position : launcher.position;
                launcherRight.HoldBest(atHer || atFire ? 1 : 0, gripAt, -gripKnuckles, -gunRight, rUpper, rLower, gripAt - gunForward * 0.35f + Vector3.down * 0.22f + gunRight * 0.12f, 0.4f);
                launcher.position += launcherRight.GripPoint - gripAt;
            }
        }

        private void OnEnable()
        {
            all.Add(this);
            HitEventBus.OnHit += OnHit;
            GlorifiedBody.Player.Feeding.OnFeedStarted += OnFeed;
            if (health != null && health.OnDeath != null) health.OnDeath.AddListener(OnDeath);
        }

        private void OnDisable()
        {
            all.Remove(this);
            HitEventBus.OnHit -= OnHit;
            GlorifiedBody.Player.Feeding.OnFeedStarted -= OnFeed;
            if (health != null && health.OnDeath != null) health.OnDeath.RemoveListener(OnDeath);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => all.Clear();

        /// <summary>The director sets the role and the room right after the spawn.</summary>
        public void Setup(int fireman, string room)
        {
            role = fireman;
            roomId = room;
            nextWorkAt = Time.time + 0.5f + role * 1.2f;
            // One tool for each type (round 531).
            if (axe != null) axe.SetActive(role == Axe);
            if (launcher != null) launcher.gameObject.SetActive(role == Launcher);
            if (extinguisher != null) extinguisher.SetActive(role == Extinguisher);
        }

        private Room MyRoom => Room.Of(roomId);

        private void Update()
        {
            if (health != null && health.IsDead) { Current = State.Dead; return; }
            Arms();
            if (body == null) return;
            if (lucy == null) { GameObject p = GameObject.FindGameObjectWithTag("Player"); lucy = p != null ? p.transform : null; }
            if (Time.time < staggerUntil) return;
            switch (Current)
            {
                case State.Work: Work(); break;
                case State.Care: break; // CorpseCare drives the body
                case State.Notice:
                    if (lucy != null) body.Face(Flat(lucy.position - transform.position));
                    if (Time.time >= stateUntil) Current = State.Work;
                    break;
                case State.Run: Run(); break;
                case State.Cower: break;
                case State.Fight: Fight(); break;
            }
            if (spray != null && spray.isPlaying && Time.time >= sprayUntil) spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        // ── Work ──────────────────────────────────────────────────────

        private void Work()
        {
            // Fireman A tends a body of the room first (round 526: "do CPR", DEMO_PLAN §3.5 rule 4).
            if (role == Axe && !startedCare && care != null)
            {
                startedCare = true;
                Transform corpse = BodyInRoom();
                if (corpse != null && care.Begin(corpse)) return;
            }
            if (Near(NoticeMetres) && Time.time >= nextNotice) { Notice(); return; }
            if (Time.time < nextWorkAt) return;
            if (!body.IsInDestination && body.IsMoving) return;
            if (workSpot == Vector3.zero || Vector3.Distance(Flat(transform.position), Flat(workSpot)) > SprayMetres)
            {
                workSpot = RandomSpot();
                body.MoveTo(Back(workSpot), MoveSpeed.Walk);
                nextWorkAt = Time.time + 0.4f;
                return;
            }
            // At the spot: C sprays it, B fires at a fire of the room if one burns, A looks. Then the next spot.
            body.Stop();
            body.Face(Flat(workSpot - transform.position));
            if (role == Launcher && FireAt()) { workSpot = Vector3.zero; nextWorkAt = Time.time + 2.5f; return; }
            if (role != Extinguisher)
            {
                if (Time.time >= nextWorkLine && Random.value < 0.3f) { Say("fireman_work"); nextWorkLine = Time.time + WorkLineGap; }
                workSpot = Vector3.zero;
                nextWorkAt = Time.time + Random.Range(2f, 4f);
                return;
            }
            Spray(workSpot);
            if (Time.time >= nextWorkLine && Random.value < 0.45f) { Say("fireman_work"); nextWorkLine = Time.time + WorkLineGap; }
            workSpot = Vector3.zero;
            nextWorkAt = Time.time + SpraySeconds + Random.Range(1f, 2.5f);
        }

        /// <summary>A point a little short of the spot, so he sprays it from arm's length.</summary>
        /// <summary>
        /// Fireman B at work: a CO2 canister at a fire of the room (DEMO_PLAN §3.5 rule 5, CANON: "at the fire, not at her"), at most
        /// one each FireCanisterGap. The gas works on her as on anyone in the cloud. True when he fired.
        /// </summary>
        private bool FireAt()
        {
            if (!LauncherOut || Time.time < nextCanister) return false;
            Room r = MyRoom;
            FireFx best = null;
            float bestD = float.MaxValue;
            foreach (FireFx f in FireFx.Live)
            {
                if (f == null || (r != null && !r.Contains(f.transform.position, 0.5f))) continue;
                float d = Vector3.Distance(f.transform.position, transform.position);
                if (d < bestD) { bestD = d; best = f; }
            }
            if (best == null) return false;
            fireTarget = best.transform.position;
            fireAimUntil = Time.time + 1.6f;
            body.Face(Flat(best.transform.position - transform.position));
            nextCanister = Time.time + FireCanisterGap;
            Canisters++;
            Vector3 origin = launcherMuzzle != null ? launcherMuzzle.position : transform.position + Vector3.up * 1.2f + transform.forward * 0.6f;
            EnemyGrenade.LaunchGas(origin, best.transform.position, 0.9f, 0.5f, 6f, 2.5f, 6f, gameObject, KillerId);
            RunTelemetry.Event("fireman_canister_fire", name);
            return true;
        }

        private Vector3 Back(Vector3 spot)
        {
            Vector3 d = Flat(spot - transform.position);
            return d.magnitude < 1.4f ? transform.position : spot - d.normalized * 1.2f;
        }

        private Vector3 RandomSpot()
        {
            Room r = MyRoom;
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = r != null
                    ? r.transform.position + new Vector3(Random.Range(r.rect.x + 1f, r.rect.z - 1f), 0f, Random.Range(r.rect.y + 1f, r.rect.w - 1f))
                    : transform.position + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 1.2f, UnityEngine.AI.NavMesh.AllAreas)) return hit.position;
            }
            return transform.position + transform.forward * 2f;
        }

        /// <summary>The extinguisher: a white cone at the spot for SpraySeconds. Fires there get wet (the sprinklers already put them out).</summary>
        public void Spray(Vector3 at)
        {
            Sprays++;
            sprayUntil = Time.time + SpraySeconds;
            if (spray == null) spray = MakeSpray();
            if (hold != null) hold.AimAt = at; // the nozzle points at the spot; the spray rides on its tip
            if (spray != null)
            {
                if (hold == null || hold.Tip == null) spray.transform.rotation = Quaternion.LookRotation((at + Vector3.up * 0.2f) - spray.transform.position);
                spray.Play(true);
            }
            foreach (FireFx fire in FireFx.Live)
                if (fire != null && Vector3.Distance(Flat(fire.transform.position), Flat(at)) < 1.5f) fire.Wet(3f);
            GlorifiedBody.Audio.Sfx.Play(GlorifiedBody.Audio.Sfx.Sprinklers, at, 0.35f);
        }

        private ParticleSystem MakeSpray()
        {
            if (puff == null) puff = Resources.Load<Material>("Effects/Fx/M_Fx_puff");
            Animator a = GetComponentInChildren<Animator>();
            Transform hand = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.RightHand) : null;
            Transform tip = hold != null ? hold.Tip : null;
            var go = new GameObject("Extinguisher_Spray");
            // The tip of the nozzle (ExtinguisherHold), else the right hand.
            go.transform.SetParent(tip != null ? tip : hand != null ? hand : transform, false);
            go.transform.localPosition = tip != null || hand != null ? Vector3.zero : new Vector3(0.3f, 1.1f, 0.4f);
            go.transform.localRotation = Quaternion.identity;
            ParticleSystem p = go.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = p.main;
            m.loop = true;
            m.playOnAwake = false;
            m.maxParticles = 160;
            m.startSpeed = new ParticleSystem.MinMaxCurve(4f, 6f);
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            m.startColor = new Color(0.95f, 0.96f, 0.98f, 0.45f);
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule e = p.emission;
            e.rateOverTime = 110f;
            ParticleSystem.ShapeModule s = p.shape;
            s.shapeType = ParticleSystemShapeType.Cone;
            s.angle = 9f;
            s.radius = 0.03f;
            ParticleSystem.SizeOverLifetimeModule size = p.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 1.8f));
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = puff;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return p;
        }

        private Transform BodyInRoom()
        {
            Room r = MyRoom;
            foreach (EnemyMorale m in EnemyMorale.All)
            {
                if (m == null || m.gameObject == gameObject || m.TryGetComponent(out FiremanBrain _)) continue;
                Health h = m.GetComponent<Health>();
                if (h == null || !h.IsDead) continue;
                if (r != null && !r.Contains(m.transform.position, 0.3f)) continue;
                return m.transform;
            }
            return null;
        }

        // ── Notice ────────────────────────────────────────────────────

        private bool Near(float metres) =>
            lucy != null && Vector3.Distance(Flat(lucy.position), Flat(transform.position)) <= metres && Mathf.Abs(lucy.position.y - transform.position.y) < 2f;

        private void Notice()
        {
            Notices++;
            nextNotice = Time.time + NoticeGap;
            Current = State.Notice;
            stateUntil = Time.time + NoticeSeconds;
            body.Stop();
            Say("fireman_notice");
            RunTelemetry.Event("fireman_notice", name);
        }

        // ── Provoked: attacked, or a feed ─────────────────────────────

        private void OnHit(HitInfo hit)
        {
            if (hit == null || hit.Victim == null || Provoked || Current == State.Dead) return;
            if (hit.Attacker == null || !hit.Attacker.CompareTag("Player") && hit.Attacker.GetComponentInParent<GlorifiedBody.Player.TankController>() == null) return;
            FiremanBrain victim = hit.Victim.GetComponentInParent<FiremanBrain>();
            if (victim == null) return;
            if (victim != this && victim.roomId != roomId) return;
            Provoke("attacked", hit.Victim.transform.position);
        }

        private void OnFeed(GlorifiedBody.Player.Feeding feeding, FeedableBody fed)
        {
            if (Provoked || Current == State.Dead || fed == null) return;
            if (fed.GetComponentInParent<FiremanBrain>() == this) return;
            Vector3 at = fed.transform.position;
            Room r = MyRoom;
            bool seen = (r != null && r.Contains(at, 0.5f)) || Vector3.Distance(at, transform.position) <= FeedSightMetres && Room.Same(at, transform.position);
            if (seen) Provoke("feed", at);
        }

        /// <summary>He runs (fireman A) or fights (fireman B). Public for the tests.</summary>
        public void Provoke(string why, Vector3 from)
        {
            if (Provoked || Current == State.Dead) return;
            Provoked = true;
            ProvokedBy = why;
            if (care != null && Current == State.Care) care.Stop("provoked");
            if (spray != null) spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            sprayUntil = 0f;
            Say(why == "feed" ? "fireman_feed" : "fireman_attacked", fighter: role == Launcher);
            Current = role == Launcher ? State.Fight : State.Run;
            if (role == Launcher) DrawLauncher();
            nextCanister = Time.time + 1f;
            nextMoveAt = 0f;
            RunTelemetry.Event("fireman_provoked", $"{name}:{why}:{Current}");
            // The partner reacts too.
            foreach (FiremanBrain other in all)
                if (other != this && other.roomId == roomId) other.Provoke(why, from);
        }

        private void Run()
        {
            if (Time.time < nextMoveAt) return;
            nextMoveAt = Time.time + 1f;
            Vector3 away = lucy != null ? Flat(transform.position - lucy.position) : transform.forward;
            if (away.sqrMagnitude < 0.01f) away = transform.forward;
            Vector3 goal = transform.position + away.normalized * 14f;
            if (UnityEngine.AI.NavMesh.SamplePosition(goal, out UnityEngine.AI.NavMeshHit hit, 6f, UnityEngine.AI.NavMesh.AllAreas)) goal = hit.position;
            body.MoveTo(goal, MoveSpeed.Sprint);
            if (lucy == null || Vector3.Distance(lucy.position, transform.position) > 16f) { body.Stop(); body.Crouch(true); Current = State.Cower; }
        }

        private void Fight()
        {
            if (lucy == null) return;
            Vector3 to = Flat(lucy.position - transform.position);
            float d = to.magnitude;
            if (Time.time >= nextMoveAt)
            {
                nextMoveAt = Time.time + 0.8f;
                if (d < FightMin) body.MoveTo(transform.position - to.normalized * 3f, MoveSpeed.Run);
                else if (d > FightMax + 4f) body.MoveTo(lucy.position, MoveSpeed.Run);
                else body.Stop();
            }
            body.Face(to);
            if (Time.time < nextCanister || d > FightMax + 6f) return;
            nextCanister = Time.time + CanisterGap;
            Canisters++;
            Vector3 origin = launcherMuzzle != null && LauncherOut ? launcherMuzzle.position : transform.position + Vector3.up * 1.4f + to.normalized * 0.5f;
            // The soldiers' gas grenade (DummyShooter: 0.9 s flight, 0.5 s fuse, 6 dps, 2.5 m, 6 s): "in play they are the same thing".
            EnemyGrenade.LaunchGas(origin, new Vector3(lucy.position.x, lucy.position.y, lucy.position.z), 0.9f, 0.5f, 6f, 2.5f, 6f, gameObject, KillerId);
            RunTelemetry.Event("fireman_canister", name);
        }

        private void OnDeath()
        {
            Current = State.Dead;
            if (spray != null) spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Bark.Silence(gameObject); // a death stops his line at once, its clip and its subtitle (Bruno, round 752: "Stop it at once"; as a stun, 2026-11-16)
            Say("fireman_down"); // his line at his death (barks.csv "fireman_down"): it plays after the cut, on purpose
        }

        // ── Lines ─────────────────────────────────────────────────────

        /// <summary>A line of the situation, in turn. For the provoked lines: rows 0 and 1 run, rows 2 and 3 fight (the dialogue route).</summary>
        private void Say(string situation, bool fighter = false)
        {
            int start = 0, count = 4;
            if (situation == "fireman_attacked" || situation == "fireman_feed") { start = fighter ? 2 : 0; count = 2; }
            if (situation == "fireman_down") count = 3;
            string line = BarkBook.Scripted("fireman", situation, start + (lineIndex++ + role) % count);
            if (!string.IsNullOrEmpty(line)) Bark.SayForced(gameObject, line, Mathf.Clamp(0.9f + line.Length * 0.055f, 2f, 5f));
        }

        // ── ICarer, IStaggerable ──────────────────────────────────────

        public bool CanCare => role == Axe && !Provoked && (Current == State.Work || Current == State.Care);
        public bool CareIgnoresHer => true; // neutral: he works with her in sight
        public IEnemyBody Body => body;
        public bool TryBeginCare() { if (!CanCare) return false; Current = State.Care; return true; }
        public void EndCare() { if (Current == State.Care) Current = Provoked ? (role == Launcher ? State.Fight : State.Run) : State.Work; }
        public string CareStartLine => null;
        public string DragLine => null;
        public string CprLine => BarkBook.Scripted("fireman", "fireman_cpr", lineIndex++ % 4);

        public void Stagger(float seconds)
        {
            staggerUntil = Mathf.Max(staggerUntil, Time.time + seconds);
            body?.Stop();
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
