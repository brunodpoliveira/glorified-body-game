using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Characters;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Player;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The training room dummy: a shooter with the canon telegraph (design §3.1). It aims with a laser line
    /// that follows Lucy, then the aim locks (it cannot aim again), a circle spins and shrinks to the moment it
    /// fires, and the bullet goes to the locked point. The circle is on the HUD, over the locked point (her), with
    /// an edge arrow when the shooter is outside the frame (PlayerHud, Bruno 2026-10-20: the camera may not show
    /// the enemy, and the circle is her heads-up to dodge). The difficulty rule limits how many shooters
    /// aim at once (ShooterScheduler). A blast staggers it, a lift stops it. Numbers are PROPOSED.
    /// The FSM soldier (SoldierBrain) uses the same gun: HoldFire keeps it from a new aim while the soldier
    /// moves ("move or shoot, never both", Bruno 2026-10-21), and RequireLineOfSight stops an aim through a wall.
    /// The training dummies leave both off.
    /// Attack kinds (Bruno, 2026-10-24): the weapon decides the ranged attack (a pistol shot, a 3-round rifle
    /// burst, a grenade that arcs to her feet and bursts after a short fuse), and a soldier close to her strikes in
    /// melee instead. Every kind follows the same rules: a difficulty slot, the telegraph circle, the time from
    /// the laser to the attack (the difficulty: easy 1.5 s, normal 1.0 s, hard 0.8 s), then a rest. The HUD shows
    /// the kind as an icon next to the circle and on the edge arrow.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class DummyShooter : MonoBehaviour, IStaggerable
    {
        public enum State { Idle, Aiming, Telegraph, Firing, Cooldown, Staggered, Dead }
        public enum Weapon { Pistol, Rifle, GrenadeLauncher, GasLauncher, ArmourLaunchers, Knife, Shotgun, ArmourGuns, Laser, Power } // Knife: melee only (2026-10-27); Shotgun, ArmourGuns: the Dining Hall (round 122); Laser: the Guard laser rifle (T66, round 453); Power: a men in black agent, no gun (AgentPower, round 405)
        public enum Attack { None, Shot, Burst, Grenade, Melee, Gas, Rocket, Spread, Sweep, Stream, Power } // Stream: the laser (LaserStream, 2026-11-26); Power: the one power of an agent (AgentPower, 2026-11-26)

        // The shotgun (round 122, PROPOSED: "a short wide cone instead of a line, close range only"): the cone shows in the
        // aim and the circle, then the pellets fly inside it. Numbers PROPOSED.
        public const float ConeHalfAngle = 18f;
        public const int Pellets = 7;
        public const float PelletDamage = 5f;
        // The autofire of the power armour (round 122, PROPOSED: "the laser line sweeps across her, the ring fills, then a
        // long burst follows the sweep. Cover breaks the burst"). Numbers PROPOSED.
        public const float SweepHalfWidth = 1.6f;   // m each side of her
        public const float SweepPeriod = 1.2f;      // s for one sweep across and back
        public const int SweepRounds = 12;
        public const float SweepSpacing = 0.08f;
        public const float SweepRoundDamage = 5f;

        /// <summary>The writer's lines as a soldier fires the knock-out gas (barks.csv, soldier_gas_1 to 3, PROPOSED).</summary>
        public static readonly string[] SoldierGasLines =
        {
            "Knock-out going in. Masks.", "Gas out. Put her to sleep, then we walk in.", "She breathes this she's done. Keep her in it.",
        };

        [SerializeField] private string enemyId = "dummy_shooter";
        [SerializeField, Min(1f)] private float range = 10f;
        [SerializeField, Min(0f)] private float aimSeconds = 0.5f;
        [SerializeField, Min(0.1f)] private float telegraphSeconds = 1.0f;
        public const float MeleeWindowShare = 0.5f; // a strike's warning is half a shot's, PROPOSED

        /// <summary>The kind of the melee: the butt strike of a gun, or the power armour's back-hand slap.</summary>
        public enum MeleeKind { Strike, Slap }
        // The power armour's slap (Bruno, 2026-11-21, round 310: "a powerful back-hand slap that ragdolls lucy"; DEMO_PLAN §3.1
        // item 5). The free arm (the left: the gun is in the right hand) draws back across the chest, then swings out. Numbers PROPOSED.
        public const string SlapKillerId = "power_armour_slap";
        public const float SlapDamage = 40f;        // twice the strike's 20, before the difficulty
        public const float SlapRange = 2.2f;        // m: a melee aim starts within this (the 2.6 m armour has a long arm)
        public const float SlapReach = 2.8f;        // m: the hand lands within this
        public const float SlapArc = 80f;           // degrees each side of his facing
        public const float SlapWindowShare = 0.8f;  // of a shot's warning: longer than a strike's, still under a shot's (Bruno, 2026-10-24)
        public const float SlapPushSpeed = 6.5f;    // m/s of her body along the swing
        public const float SlapPushLift = 2.0f;     // m/s up
        public const float SlapSideShare = 0.75f;   // the push: this much to his left (the swing), the rest away from him
        // Bruno, 2026-11-21 ("he 'arms' the slap as he sets it up to attack, same logic as the enemies pointing when they gonna fire,
        // then when he attacks he does the rest of the slap"): the arm is armed through the aim and the circle; at the end of the circle
        // the strike starts, and the hand meets her this long after (the reference: two or three frames at 10 fps).
        public const float SlapContactSeconds = 0.12f;
        public const float SlapStrikeSeconds = 0.25f;  // the whole strike, to the arm out straight at his left
        [SerializeField, Min(0f)] private float cooldownSeconds = 2.5f;
        [SerializeField, Min(0.1f)] private float projectileSpeed = 12f;
        [SerializeField, Min(0f)] private float projectileDamage = 15f;
        [SerializeField] private string playerTag = "Player";
        [SerializeField] private bool requireLineOfSight;
        [SerializeField] private LayerMask sightBlockers = 1; // Default: the room
        [SerializeField] private bool useDifficultyTiming = true;

        [Header("Weapon and melee (PROPOSED)")]
        [SerializeField] private Weapon weapon = Weapon.Pistol;
        [SerializeField, Min(1)] private int burstRounds = 3;
        [SerializeField, Min(0.02f)] private float burstSpacing = 0.1f;
        [SerializeField, Min(0f)] private float burstRoundDamage = 8f;
        [SerializeField, Min(0f)] private float grenadeDamage = 35f;
        [SerializeField, Min(0.5f)] private float grenadeRadius = 2.5f;
        [SerializeField, Min(0.2f)] private float grenadeFlightSeconds = 0.9f;
        [SerializeField, Min(0f)] private float grenadeFuseSeconds = 0.5f;
        [SerializeField, Min(0f)] private float grenadeMinDistance = 3.5f; // closer, the grenadier would hit himself
        [SerializeField, Min(1f)] private float rocketSpeed = 10f;
        [SerializeField, Min(0f)] private float rocketDamage = 40f;
        [SerializeField, Min(0.5f)] private float rocketRadius = 2f;
        [SerializeField, Min(0.5f)] private float gasRadius = 2.5f;
        [SerializeField, Min(0.5f)] private float gasSeconds = 6f;
        [SerializeField, Min(0f)] private float gasDamagePerSecond = 6f;
        [SerializeField] private bool canMelee;
        [SerializeField, Min(0.5f)] private float meleeRange = 1.8f;   // an attack starts as melee within this
        [SerializeField, Min(0.5f)] private float meleeReach = 2.2f;   // the strike lands within this
        [SerializeField, Range(10f, 180f)] private float meleeArc = 70f; // degrees each side of his facing
        [SerializeField, Min(0f)] private float meleeDamage = 20f;
        [Tooltip("A shaky shooter (the armed lab worker): the locked point lands up to this far off her chest, in metres.")]
        [SerializeField, Min(0f)] private float aimSpread;

        private Health health;
        private Transform player;
        private Transform herTransform;

        /// <summary>
        /// What the gun hunts. Null: her. mk_edgar turns guns (2026-11-06): a dominated figure aims at its colleagues, and they aim
        /// at it. It changes only between aims.
        /// </summary>
        public void SetTarget(Transform target)
        {
            player = target != null ? target : HerTransform();
        }

        private Transform HerTransform()
        {
            if (herTransform == null)
            {
                GameObject her = GameObject.FindWithTag(playerTag);
                herTransform = her != null ? her.transform : null;
            }
            return herTransform;
        }

        /// <summary>The gun aims at her now: not at a place (suppression), not at a dominated figure, not a gun in her service. The HUD warns only of these.</summary>
        public bool AimsAtHer => !Suppressing && (player == null || player == HerTransform());
        private LineRenderer laser;
        private float timer;
        private float telegraphLength = 1f;
        private Vector3 aimPoint;
        private int roundsLeft;
        private bool nextIsRocket; // the power armour alternates frag grenades and rockets

        public State Current { get; private set; } = State.Idle;
        public bool IsDead => Current == State.Dead;
        public bool HoldsSlot => Current == State.Aiming || Current == State.Telegraph || Current == State.Firing;

        /// <summary>
        /// The gun stays up a moment after the shot (the gun-hold audit, 2026-11-28: a single-shot gun was down 0.12 s after the
        /// shot while the flame stayed at the old muzzle). Only the pose reads it (EnemyGun, EnemyAnimator); the AI reads HoldsSlot.
        /// </summary>
        public bool GunRaised => HoldsSlot || Time.time < followThroughUntil;
        public const float FollowThroughSeconds = 0.3f;
        private float followThroughUntil;
        public Vector3 AimPoint => aimPoint;
        public float TelegraphProgress => Current == State.Telegraph ? 1f - Mathf.Clamp01(timer / telegraphLength) : 0f;
        /// <summary>The seconds to the end of the circle (the shot, the stream), or infinity outside the circle (the parry).</summary>
        public float SecondsToFire => Current == State.Telegraph ? Mathf.Max(0f, timer) : float.PositiveInfinity;
        /// <summary>Attacks made (a burst counts once, a melee strike too).</summary>
        public int ShotsFired { get; private set; }
        /// <summary>Bullets and grenades that left the gun.</summary>
        public int RoundsFired { get; private set; }
        public int MeleeStrikes { get; private set; }
        public int MeleeHits { get; private set; }
        /// <summary>The attack of the aim now, or of the last aim (the HUD icon).</summary>
        public Attack CurrentAttack { get; private set; } = Attack.None;
        public Weapon WeaponKind { get => weapon; set => weapon = value; }
        public bool CanMelee { get => canMelee; set => canMelee = value; }
        /// <summary>Strikes only, no ranged attack (the overconfident guard's baton, round 134; SoldierBrain.BatonOut).</summary>
        public bool MeleeOnly { get; set; }
        /// <summary>The killer id of a strike when it is not the gun's (the baton: "guard_baton", the slap: "power_armour_slap"; the death screen falls back to the class).</summary>
        public string MeleeKillerId { get; set; }
        /// <summary>The melee of this class: every power armour kind slaps (from its id, so the prefabs need no new field).</summary>
        public MeleeKind MeleeStyle { get; private set; } = MeleeKind.Strike;
        public bool Slaps => MeleeStyle == MeleeKind.Slap;
        /// <summary>Slaps that threw her and she lived, and slaps that killed her.</summary>
        public int SlapKnockdowns { get; private set; }
        public int SlapKills { get; private set; }
        /// <summary>The time the strike of the last slap started (the end of the circle). -10 before the first.</summary>
        public float SlapSwingStart { get; private set; } = -10f;
        /// <summary>The strike is on its way to her now (the armed arm whips out; the hit comes at SlapContactSeconds).</summary>
        public bool SlapSwinging => Slaps && Current == State.Firing && CurrentAttack == Attack.Melee;
        /// <summary>Seconds from the start of the strike to the hit, for the last slap (the tests).</summary>
        public float LastSlapContactDelay { get; private set; } = -1f;
        /// <summary>The push of the last slap that landed, m/s.</summary>
        public Vector3 LastSlapPush { get; private set; }
        /// <summary>The power armour kinds: "power_armour_launchers", "power_armour_guns" (KillerIdFor).</summary>
        public static bool IsArmourId(string id) => !string.IsNullOrEmpty(id) && id.StartsWith("power_armour");
        public float MeleeDamage => meleeDamage;
        public float MeleeReach => meleeReach;
        public float MeleeRange => meleeRange;
        /// <summary>She stands in melee reach now, by the gun's own measure (the brain asks this: 2026-11-03, the brain and
        /// the gun measured 1.80 m two ways, the brain stopped to strike, the gun chose nothing, twelve times).</summary>
        public bool HerInReach => canMelee && player != null && Vector3.Distance(transform.position, player.position) <= meleeRange;
        public float AimSpread { get => aimSpread; set => aimSpread = Mathf.Max(0f, value); }
        /// <summary>How far the last lock landed off her chest (the spread), in metres.</summary>
        public float LastMissDistance { get; private set; }
        public float GrenadeRadius => grenadeRadius;
        public float GrenadeMinDistance => grenadeMinDistance;
        /// <summary>The nearest a ranged attack of this weapon fires: a grenade or a rocket not under 3.5 m (it would hit him).</summary>
        public float MinAttackDistance
        {
            get
            {
                Attack ranged = RangedAttackOf(weapon);
                return IsLobbed(ranged) || ranged == Attack.Rocket || weapon == Weapon.ArmourLaunchers ? grenadeMinDistance : 0f;
            }
        }
        /// <summary>The ranged attack of a weapon.</summary>
        public static Attack RangedAttackOf(Weapon w)
        {
            switch (w)
            {
                case Weapon.Rifle: return Attack.Burst;
                case Weapon.GrenadeLauncher: return Attack.Grenade;
                case Weapon.GasLauncher: return Attack.Gas;
                case Weapon.ArmourLaunchers: return Attack.Grenade; // and Rocket, one after the other
                case Weapon.Knife: return Attack.None; // a knife only strikes
                case Weapon.Shotgun: return Attack.Spread;
                case Weapon.ArmourGuns: return Attack.Sweep;
                // The laser rifle: a 5 s hitscan stream after the normal telegraph, bent only by mk_orzabal, fire in the radius
                // of the mk_warspite shockwave (LaserStream; rounds 407, 408, 445, 446).
                case Weapon.Laser: return Attack.Stream;
                // The men in black (rounds 405, 445): the power is the weapon. The aim and the circle of every gun, then AgentPower.
                case Weapon.Power: return Attack.Power;
                default: return Attack.Shot;
            }
        }

        /// <summary>A grenade of either kind: it arcs to the floor, and it needs room.</summary>
        public static bool IsLobbed(Attack a) => a == Attack.Grenade || a == Attack.Gas;

        // The line of fire (round 162 and Bruno's picks, HumanShield): a guard or a soldier does not fire past a live person
        // whose body covers his line to her, standing or held low.
        private int shieldRank = -1; // -1: not read yet, 0: fires anyway, 1: holds
        /// <summary>The shots this gun held for a human shield.</summary>
        public int HeldForShield { get; private set; }

        private bool ShieldStops(Attack attack, Vector3 target)
        {
            if (attack == Attack.None || attack == Attack.Melee || IsLobbed(attack)) return false;
            if (shieldRank < 0) shieldRank = HumanShield.HoldsFireFor(gameObject) ? 1 : 0;
            if (shieldRank != 1) return false;
            coveredBy = HumanShield.Covering(Muzzle, target, gameObject, player);
            return coveredBy != null;
        }

        private float nextShieldNote, nextShieldBark;
        private GameObject coveredBy; // the person on his line at the last check

        /// <summary>The aim does not start through a held civilian; once a second it counts and he says why.</summary>
        private bool ShieldStopsAim(Attack attack, Vector3 target)
        {
            if (!ShieldStops(attack, target)) return false;
            if (Time.time >= nextShieldNote) NoteShield();
            return true;
        }

        /// <summary>A shot already aimed is not fired.</summary>
        /// <summary>His rank holds its fire for a person on the line (the guards and the soldiers).</summary>
        public bool HoldsFireForPeople
        {
            get
            {
                if (shieldRank < 0) shieldRank = HumanShield.HoldsFireFor(gameObject) ? 1 : 0;
                return shieldRank == 1;
            }
        }

        /// <summary>A person covers the line from his gun to the point, and he will not fire past it (the brain looks for another spot).</summary>
        public bool LineCovered(Vector3 target)
        {
            Attack attack = RangedAttackOf(weapon);
            return attack != Attack.None && !IsLobbed(attack) && HoldsFireForPeople && HumanShield.Covering(Muzzle, target, gameObject, player) != null;
        }

        private void HoldForShield()
        {
            NoteShield();
            CancelAim(State.Cooldown, 0.4f);
        }

        private void NoteShield()
        {
            nextShieldNote = Time.time + 1f;
            HeldForShield++;
            GameObject held = coveredBy;
            RunTelemetry.Event("enemy_held_fire", $"{enemyId}:{(held != null ? held.name : "?")}");
            // A colleague in the way: no line yet. The writer's rows speak of staff; a guard or a soldier needs rows of its own.
            CivilianBrain civilian = null;
            if (held != null) held.TryGetComponent(out civilian); // a soldier in the way has none (round 549: no error string)
            if (civilian == null) return;
            // "Hold fire, hold, I've got staff behind her, nobody shoots through that." (barks.csv, civilians present, round 162).
            // Forced: the one sign of a mechanic the game does not teach, and an answer to what she does. Its own gap: the
            // escort's scan says "civilians present" half the time and starts a 25 s gap even when it says nothing.
            if (Time.time < nextShieldBark) return;
            nextShieldBark = Time.time + 6f;
            BarkBook.Say(gameObject, BarkSituation.CiviliansPresent, 2.4f, civilian.CivKind, forced: true);
        }
        public string EnemyId => enemyId;

        /// <summary>
        /// The killer id of a class with a weapon: "guard_pistol", "soldier_rifle", "soldier_grenades", "soldier_gas",
        /// "power_armour_launchers". The death screen looks for this id first, then the class alone.
        /// </summary>
        public static string KillerIdFor(string classId, Weapon weapon)
        {
            // The navy toll guard of R3 (round 179) is a guard: the guard's death screen row, until the writer gives
            // it its own.
            if (classId == "toll_guard") classId = "guard";
            // An agent has one power and no gun: the class names the killer ("agent_warspite").
            if (weapon == Weapon.Power) return classId;
            string w = weapon switch
            {
                Weapon.Rifle => "rifle",
                Weapon.GrenadeLauncher => "grenades",
                Weapon.GasLauncher => "gas",
                Weapon.ArmourLaunchers => "launchers",
                Weapon.Knife => "knife",
                Weapon.Shotgun => "shotgun",
                Weapon.ArmourGuns => "guns",
                Weapon.Laser => "laser",
                _ => "pistol"
            };
            return classId + "_" + w;
        }
        public float Range => range;
        /// <summary>No new aim while true (the soldier moves). An aim already started goes on to its shot.</summary>
        public bool HoldFire { get; set; }
        /// <summary>
        /// No aim at all while true: the weapon is not out yet (an agent before the draw from the box of roses, AgentDraw). The
        /// brain cannot clear it, as it clears HoldFire.
        /// </summary>
        public bool Sheathed { get; set; }
        /// <summary>The share of the difficulty's aim and circle time this attacker takes (1: every gun; an agent charges faster, AgentPower).</summary>
        public float TimingScale { get; set; } = 1f;
        public bool RequireLineOfSight { get => requireLineOfSight; set => requireLineOfSight = value; }
        /// <summary>Raised on a stagger with its seconds (the soldier stops for that long).</summary>
        public event System.Action<float> OnStaggered;
        public event System.Action OnAimStarted;
        public event System.Action OnAimEnded;
        /// <summary>A shot leaves the muzzle: the origin and the direction (the gun's flash, smoke and sound).</summary>
        public event System.Action<Vector3, Vector3> OnFired;
        /// <summary>A melee strike: true when it hit her.</summary>
        public event System.Action<bool> OnMelee;
        /// <summary>The muzzle of a gun model (EnemyGun). Without one, a point in front of the chest.</summary>
        public Transform MuzzleOverride { get; set; }
        /// <summary>The laser box of a gun model (the T57 pod gun's "laser" point, EnemyGun). Without one, the laser starts at the muzzle.</summary>
        public Transform LaserOverride { get; set; }
        /// <summary>Where the telegraph laser starts (sweep item 11: the pod gun's laser box, not its muzzle).</summary>
        public Vector3 LaserStart => LaserOverride != null ? LaserOverride.position : Muzzle;
        /// <summary>
        /// Suppression (Bruno, 2026-11-06, DEMO_PLAN §13.6): the place to fire at, while she hides. Null: the gun hunts her as
        /// usual. It takes no slot of the difficulty: the slots count the guns on her, and this one points at a place. The
        /// laser and the tracer are its warning. A bullet still hurts her if she walks into it.
        /// </summary>
        public Vector3? SuppressPoint { get; set; }
        /// <summary>The aim now running is at a place, not at her.</summary>
        public bool Suppressing { get; private set; }
        public int SuppressShots { get; private set; }
        private const float SuppressSpread = 0.6f; // m around the place, PROPOSED

        /// <summary>He fires over cover: the gun hangs low behind it until the aim raises it, so the line counts from the shoulder.</summary>
        public bool FromCover { get; set; }
        public Vector3 Muzzle => MuzzleOverride != null ? MuzzleOverride.position : transform.position + Vector3.up * Body.MuzzleHeight + transform.forward * 0.5f;

        private static readonly HashSet<DummyShooter> all = new HashSet<DummyShooter>();

        /// <summary>Every shooter that woke in the scene and is not destroyed (round 473: ChallengeRun reads this, not a scene search).</summary>
        public static IReadOnlyCollection<DummyShooter> All => all;
        /// <summary>The same set for a loop each frame (round 549): a foreach on All boxes its enumerator, a foreach on this does not.
        /// Read it only.</summary>
        internal static HashSet<DummyShooter> AllSet => all;

        private void OnDestroy() => all.Remove(this);

        private void Awake()
        {
            all.Add(this);
            health = GetComponent<Health>();
            if (IsArmourId(enemyId)) MakeSlapper();
            laser = MakeLine("Laser", new Color(1f, 0.1f, 0.1f), 0.03f, 2);
            laser.enabled = false;
            cone = MakeLine("Cone", new Color(1f, 0.1f, 0.1f), 0.03f, 3); // the shotgun's wedge: one edge, the muzzle, the other edge
            cone.enabled = false;
        }

        /// <summary>The power armour's melee: the slap's numbers and its killer id (round 310).</summary>
        public void MakeSlapper()
        {
            MeleeStyle = MeleeKind.Slap;
            meleeRange = SlapRange;
            meleeReach = SlapReach;
            meleeArc = SlapArc;
            meleeDamage = SlapDamage;
            if (string.IsNullOrEmpty(MeleeKillerId)) MeleeKillerId = SlapKillerId;
        }

        private void OnEnable()
        {
            health.OnDeath ??= new UnityEngine.Events.UnityEvent();
            health.OnDeath.AddListener(Die);
            if (!IsDead) Current = State.Idle; // a fresh cycle, no slot held
        }

        private void OnDisable()
        {
            health.OnDeath?.RemoveListener(Die);
            // Off means out of the fight: the slot goes back and the aim resets.
            if (!IsDead) CancelAim(State.Idle, 0f);
        }

        private LineRenderer MakeLine(string name, Color color, float width, int points)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.positionCount = points;
            line.startWidth = width;
            line.endWidth = width;
            line.useWorldSpace = true;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (shader != null) line.material = new Material(shader) { color = color };
            line.startColor = color;
            line.endColor = color;
            return line;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || IsDead) return;

            TryGetComponent(out TelekinesisLift lift); // round 477: no error string in the editor when it finds none
            if ((lift != null && lift.IsLifted) || RagdollBodies.IsDown(this))
            {
                if (HoldsSlot) CancelAim(State.Cooldown, cooldownSeconds * 0.5f);
                return;
            }

            if (player == null)
            {
                GameObject playerObject = GameObject.FindWithTag(playerTag);
                player = playerObject != null ? playerObject.transform : null;
                if (player == null) return;
            }

            Vector3 chest = player.position + Vector3.up * Body.ChestHeight;
            float distance = Vector3.Distance(transform.position, player.position);
            if (!HoldFire || HoldsSlot) FaceYaw(Suppressing ? aimPoint : SuppressPoint ?? player.position);

            switch (Current)
            {
                case State.Idle:
                    if (SuppressPoint.HasValue && !HoldFire && !Sheathed && distance > meleeRange && PlayerAlive() && TrySuppress(SuppressPoint.Value)) break;
                    Attack next = ChooseAttack(distance);
                    // She is down after a slap (PlayerKnockdown): no hit lands, and her root still stands where she was hit, so no aim starts.
                    if (!HoldFire && !Sheathed && next != Attack.None && PlayerAlive() && !PlayerKnockdown.Down(player.gameObject) && Sees(chest) && !ShieldStopsAim(next, chest) && ShooterScheduler.TryAcquire(this))
                    {
                        CurrentAttack = next;
                        SplitTiming(out float aim, out telegraphLength);
                        if (next == Attack.Melee)
                        {
                            // A strike gives less warning than a shot (Bruno, 2026-10-24: "melee attack should have
                            // smaller window than projectile attack").
                            float share = Slaps ? SlapWindowShare : MeleeWindowShare; // the slap's wind-up reads longer
                            aim *= share;
                            telegraphLength = Mathf.Max(0.1f, telegraphLength * share);
                        }
                        Current = State.Aiming;
                        timer = aim;
                        sweepClock = 0f;
                        sweepCentre = chest;
                        sweepMin = sweepMax = 0f;
                        aimPoint = AimFor(next, chest);
                        laser.enabled = next != Attack.Melee && next != Attack.Spread && next != Attack.Power; // the laser is the gun's aim; a strike has none; the shotgun shows its cone; an agent has no gun (his hands glow, AgentPower)
                        RunTelemetry.Event("enemy_aim", $"{enemyId}:{next}");
                        OnAimStarted?.Invoke();
                    }
                    break;

                case State.Aiming:
                    if (!Suppressing) aimPoint = AimFor(CurrentAttack, chest);
                    DrawLaser();
                    timer -= dt;
                    if (timer <= 0f)
                    {
                        Current = State.Telegraph;
                        timer = telegraphLength;
                        LockWithSpread();
                        RunTelemetry.Event("enemy_telegraph", $"{enemyId}:{CurrentAttack}");
                    }
                    break;

                case State.Telegraph:
                    if (CurrentAttack == Attack.Sweep && !Suppressing) aimPoint = AimFor(CurrentAttack, chest);
                    DrawLaser();
                    timer -= dt;
                    if (timer <= 0f) Fire();
                    break;

                case State.Firing:
                    if (CurrentAttack == Attack.Stream) { UpdateStream(); break; }
                    timer -= dt;
                    if (timer <= 0f) FireRound();
                    break;

                case State.Cooldown:
                case State.Staggered:
                    timer -= dt;
                    if (timer <= 0f) Current = State.Idle;
                    break;
            }
        }

        /// <summary>The aim at a place: the same laser and the same time as an aim at her, with no slot and no circle on her.</summary>
        private bool TrySuppress(Vector3 place)
        {
            Attack attack = RangedAttackOf(weapon);
            float reach = Vector3.Distance(transform.position, place);
            if (MeleeOnly || attack == Attack.None || reach > range || ((IsLobbed(attack) || attack == Attack.Rocket) && reach < grenadeMinDistance) || !Sees(place)) return false;
            CurrentAttack = attack;
            Suppressing = true;
            SuppressShots++;
            SplitTiming(out float aim, out telegraphLength);
            Current = State.Aiming;
            timer = aim;
            aimPoint = IsLobbed(attack) ? new Vector3(place.x, player.position.y, place.z) : place;
            // Round 736: a shotgun shows its cone here too (round 125: its telegraph is a short wide cone), not the laser line.
            // Before, a shotgunner who suppressed the place where she was seen drew the laser (the shotgun test, 1 run in 3).
            laser.enabled = attack != Attack.Power && attack != Attack.Spread;
            RunTelemetry.Event("enemy_suppress", $"{enemyId}:{place.x:0.0},{place.z:0.0}");
            OnAimStarted?.Invoke();
            return true;
        }

        /// <summary>The attack for her distance now: melee when close (if it may), else the weapon's, in its range.</summary>
        private Attack ChooseAttack(float distance)
        {
            if (canMelee && distance <= meleeRange) return Attack.Melee;
            if (MeleeOnly || distance > range) return Attack.None;
            Attack ranged = RangedAttackOf(weapon);
            if (ranged == Attack.None) return Attack.None;
            if (weapon == Weapon.ArmourLaunchers && nextIsRocket) ranged = Attack.Rocket;
            if ((IsLobbed(ranged) || ranged == Attack.Rocket) && distance < grenadeMinDistance) return Attack.None;
            return ranged;
        }

        /// <summary>The gun aims at her chest, a grenade at the floor under her.</summary>
        private Vector3 AimFor(Attack attack, Vector3 chest)
        {
            if (IsLobbed(attack)) return new Vector3(chest.x, player.position.y, chest.z);
            if (attack == Attack.Sweep)
            {
                // The laser sweeps across her, side to side, through the aim and the circle.
                sweepClock += Time.deltaTime;
                return chest + SweepSide(chest) * (Mathf.Sin(sweepClock * 2f * Mathf.PI / SweepPeriod) * SweepHalfWidth);
            }
            return chest;
        }

        private Vector3 SweepSide(Vector3 at)
        {
            Vector3 line = at - Muzzle;
            line.y = 0f;
            return line.sqrMagnitude < 0.0001f ? transform.right : Vector3.Cross(Vector3.up, line.normalized);
        }

        private LineRenderer cone;
        private float sweepClock;
        private Vector3 sweepCentre;
        /// <summary>The widest sideways travel of the sweep laser in the last aim (a test reads it), m.</summary>
        public float LastSweepSpan { get; private set; }
        private float sweepMin, sweepMax;
        public bool ConeShown => cone != null && cone.enabled;

        private LaserStream stream;
        private float nextStreamCheck;
        /// <summary>The stream of a laser weapon (LaserStream), null before its first stream.</summary>
        public LaserStream Stream => stream;
        /// <summary>What the gun hunts now: her, or a figure for a dominated gun.</summary>
        public Transform Hunted => player;
        /// <summary>The stream moves the aim point, so the gun model follows its line (EnemyGun reads AimPoint).</summary>
        public void SetStreamAim(Vector3 point)
        {
            if (CurrentAttack == Attack.Stream && Current == State.Firing) aimPoint = point;
        }

        // The stream runs: at its end the rest; a person who walks into its line makes him cut it (HumanShield).
        private void UpdateStream()
        {
            if (stream == null || !stream.Running) { CancelAim(State.Cooldown, RestSeconds); return; }
            if (Time.time < nextStreamCheck) return;
            nextStreamCheck = Time.time + 0.25f;
            if (ShieldStops(Attack.Stream, stream.EndPoint)) { stream.Stop(); HoldForShield(); }
        }

        /// <summary>
        /// The lock of a shaky shooter: the point moves off her chest, square to the line of fire, up to aimSpread.
        /// A shot that misses still flies to the locked point (the telegraph shows where). Gun shots only.
        /// </summary>
        private void LockWithSpread()
        {
            LastMissDistance = 0f;
            float spread = Suppressing ? Mathf.Max(aimSpread, SuppressSpread) : aimSpread;
            if (spread <= 0f || (CurrentAttack != Attack.Shot && CurrentAttack != Attack.Burst)) return;
            Vector3 line = aimPoint - Muzzle;
            if (line.sqrMagnitude < 0.0001f) return;
            Vector3 side = Vector3.Cross(Vector3.up, line).normalized;
            Vector2 offset = Random.insideUnitCircle * spread;
            aimPoint += side * offset.x + Vector3.up * offset.y;
            LastMissDistance = offset.magnitude;
            RunTelemetry.Event("enemy_aim_spread", $"{enemyId}:{LastMissDistance:0.00}");
        }

        /// <summary>The time from the laser to the attack: the difficulty's, one third laser, two thirds circle.</summary>
        private void SplitTiming(out float aim, out float telegraph)
        {
            float total = aimSeconds + telegraphSeconds;
            if (useDifficultyTiming && GlorifiedBody.Systems.DifficultyManager.Instance != null)
            {
                total = GlorifiedBody.Systems.DifficultyManager.Instance.AttackSeconds;
            }
            total *= Mathf.Max(0.05f, TimingScale);
            float laserShare = aimSeconds / Mathf.Max(0.01f, aimSeconds + telegraphSeconds);
            aim = total * laserShare;
            telegraph = Mathf.Max(0.1f, total - aim);
        }

        private float RestSeconds => useDifficultyTiming && GlorifiedBody.Systems.DifficultyManager.Instance != null
            ? GlorifiedBody.Systems.DifficultyManager.Instance.RestSeconds
            : cooldownSeconds;

        /// <summary>A clear line from the muzzle to her chest, when the shooter needs one.</summary>
        public bool Sees(Vector3 chest)
        {
            if (!requireLineOfSight) return true;
            Vector3 from = FromCover ? transform.position + Vector3.up * Body.MuzzleHeight : Muzzle;
            return !Physics.Linecast(from, chest, sightBlockers, QueryTriggerInteraction.Ignore);
        }

        private bool PlayerAlive()
        {
            Health playerHealth = player != null ? player.GetComponentInChildren<Health>() : null;
            return playerHealth != null && !playerHealth.IsDead;
        }

        private void FaceYaw(Vector3 target)
        {
            Vector3 to = target - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to.normalized, Vector3.up), 240f * Time.deltaTime);
        }

        private void DrawLaser()
        {
            if (CurrentAttack == Attack.Spread) // the cone at her, or at the place in a suppression (round 736)
            {
                // The wedge: the muzzle, the two edges at the gun's range.
                Vector3 to = aimPoint - Muzzle;
                to.y = 0f;
                if (to.sqrMagnitude < 0.0001f) to = transform.forward;
                Vector3 along = to.normalized * range;
                cone.enabled = true;
                cone.SetPosition(0, Muzzle + Quaternion.Euler(0f, -ConeHalfAngle, 0f) * along);
                cone.SetPosition(1, Muzzle);
                cone.SetPosition(2, Muzzle + Quaternion.Euler(0f, ConeHalfAngle, 0f) * along);
                return;
            }
            if (!laser.enabled) return;
            laser.SetPosition(0, LaserStart);
            laser.SetPosition(1, aimPoint);
            if (CurrentAttack == Attack.Sweep)
            {
                float off = Vector3.Dot(aimPoint - sweepCentre, SweepSide(sweepCentre));
                sweepMin = Mathf.Min(sweepMin, off);
                sweepMax = Mathf.Max(sweepMax, off);
                LastSweepSpan = sweepMax - sweepMin;
            }
        }

        private void Fire()
        {
            if (ShieldStops(CurrentAttack, aimPoint)) { HoldForShield(); return; }
            ShotsFired++;
            if (CurrentAttack != Attack.Melee) followThroughUntil = Time.time + FollowThroughSeconds;
            RunTelemetry.Event("enemy_fired", $"{enemyId}:{CurrentAttack}");
            switch (CurrentAttack)
            {
                case Attack.Melee:
                    if (Slaps)
                    {
                        // The rest of the slap: the strike whips out now, the hand meets her at the contact frame (FireRound).
                        SlapSwingStart = Time.time;
                        Current = State.Firing;
                        timer = SlapContactSeconds;
                        RunTelemetry.Event("slap_swing", enemyId);
                        return;
                    }
                    Strike();
                    CancelAim(State.Cooldown, RestSeconds);
                    return;
                case Attack.Spread:
                {
                    // The pellets fan out inside the cone (round 122, PROPOSED).
                    cone.enabled = false;
                    Vector3 origin = Muzzle;
                    Vector3 to = aimPoint - origin;
                    for (int i = 0; i < Pellets; i++)
                    {
                        float a = Mathf.Lerp(-ConeHalfAngle, ConeHalfAngle, Pellets > 1 ? i / (float)(Pellets - 1) : 0.5f);
                        EnemyProjectile.Launch(origin, Quaternion.Euler(0f, a, 0f) * to, projectileSpeed, PelletDamage, gameObject, enemyId);
                        RoundsFired++;
                    }
                    OnFired?.Invoke(origin, to.normalized);
                    CancelAim(State.Cooldown, RestSeconds);
                    return;
                }
                case Attack.Sweep:
                    // The long burst follows the sweep: the rounds walk across her from one side to the other.
                    laser.enabled = false;
                    sweepCentre = player != null ? player.position + Vector3.up * Body.ChestHeight : aimPoint;
                    roundsLeft = SweepRounds;
                    Current = State.Firing;
                    FireRound();
                    return;
                case Attack.Stream:
                    // The laser (rounds 406, 407, 445, 446): the suit powers it (no magazine), a 5 s hitscan stream from the muzzle.
                    laser.enabled = false;
                    if (stream == null) stream = GetComponent<LaserStream>() ?? gameObject.AddComponent<LaserStream>();
                    RoundsFired++;
                    Current = State.Firing;
                    timer = LaserStream.Seconds + 1f;
                    nextStreamCheck = Time.time + 0.25f;
                    stream.Begin(this, aimPoint, Suppressing ? null : player, enemyId);
                    return;
                case Attack.Power:
                {
                    // An agent's one power (rounds 405, 445): AgentPower applies it at the locked point, at once.
                    TryGetComponent(out AgentPower power);
                    RoundsFired++;
                    Vector3 from = power != null ? power.Source : Muzzle;
                    if (power != null) power.Release(aimPoint, Suppressing ? null : player, enemyId);
                    OnFired?.Invoke(from, (aimPoint - from).normalized);
                    CancelAim(State.Cooldown, RestSeconds);
                    return;
                }
                case Attack.Burst:
                    // The rounds go 0.1 s apart to the locked point: one dodge clears the burst.
                    laser.enabled = false;
                    roundsLeft = burstRounds;
                    Current = State.Firing;
                    FireRound();
                    return;
                default:
                    roundsLeft = 1;
                    FireRound();
                    return;
            }
        }

        /// <summary>One bullet of a shot or a burst, or the grenade.</summary>
        private void FireRound()
        {
            if (CurrentAttack == Attack.Melee)
            {
                // The slap's contact frame.
                LastSlapContactDelay = Time.time - SlapSwingStart;
                Strike();
                CancelAim(State.Cooldown, RestSeconds);
                return;
            }
            if (ShieldStops(CurrentAttack, CurrentAttack == Attack.Sweep && player != null ? player.position + Vector3.up * Body.ChestHeight : aimPoint)) { HoldForShield(); return; }
            Vector3 origin = Muzzle;
            Vector3 direction = (aimPoint - origin).normalized;
            if (CurrentAttack == Attack.Grenade)
            {
                EnemyGrenade.Launch(origin, aimPoint, grenadeFlightSeconds, grenadeFuseSeconds, grenadeDamage, grenadeRadius, gameObject, enemyId);
            }
            else if (CurrentAttack == Attack.Gas)
            {
                EnemyGrenade.LaunchGas(origin, aimPoint, grenadeFlightSeconds, grenadeFuseSeconds, gasDamagePerSecond, gasRadius, gasSeconds, gameObject, enemyId);
                Bark.Say(gameObject, SoldierGasLines[Random.Range(0, SoldierGasLines.Length)]); // the knock-out gas (barks.csv, soldier_gas_*, PROPOSED)
            }
            else if (CurrentAttack == Attack.Rocket)
            {
                EnemyRocket.Launch(origin, aimPoint - origin, rocketSpeed, rocketDamage, rocketRadius, gameObject, enemyId);
            }
            else if (CurrentAttack == Attack.Sweep)
            {
                float t = 1f - (roundsLeft - 1) / (float)Mathf.Max(1, SweepRounds - 1); // 0 at the first round, 1 at the last
                Vector3 at = sweepCentre + SweepSide(sweepCentre) * Mathf.Lerp(-SweepHalfWidth, SweepHalfWidth, t);
                direction = (at - origin).normalized;
                EnemyProjectile.Launch(origin, at - origin, projectileSpeed, SweepRoundDamage, gameObject, enemyId);
            }
            else
            {
                float damage = CurrentAttack == Attack.Burst ? burstRoundDamage : projectileDamage;
                EnemyProjectile.Launch(origin, aimPoint - origin, projectileSpeed, damage, gameObject, enemyId);
            }
            RoundsFired++;
            roundsLeft--;
            if (weapon == Weapon.ArmourLaunchers) nextIsRocket = CurrentAttack == Attack.Grenade;
            OnFired?.Invoke(origin, direction);
            if (roundsLeft > 0)
            {
                Current = State.Firing;
                timer = CurrentAttack == Attack.Sweep ? SweepSpacing : burstSpacing;
            }
            else
            {
                CancelAim(State.Cooldown, RestSeconds);
            }
        }

        /// <summary>A kick or a bang on a door (FireDoor): the strike's swing and sound, no hit on her.</summary>
        public void SwingAtDoor() => OnMelee?.Invoke(false);

        /// <summary>The melee strike: it lands when she is still within reach and in front of him.</summary>
        private void Strike()
        {
            MeleeStrikes++;
            bool hit = false;
            Health playerHealth = player != null ? player.GetComponentInChildren<Health>() : null;
            if (playerHealth != null && !playerHealth.IsDead)
            {
                Vector3 to = player.position - transform.position;
                to.y = 0f;
                bool inReach = to.magnitude <= meleeReach;
                bool inFront = to.sqrMagnitude < 0.01f || Vector3.Angle(transform.forward, to) <= meleeArc;
                if (inReach && inFront && !playerHealth.IsInvulnerable)
                {
                    hit = true;
                    MeleeHits++;
                    GlorifiedBody.UI.DeathMenuUI.SetKiller(string.IsNullOrEmpty(MeleeKillerId) ? enemyId : MeleeKillerId, gameObject);
                    Vector3 handAt = player.position + Vector3.up * (Body.ChestHeight + 0.3f); // the back of the hand on her head and shoulder
                    bool slapsHer = Slaps && player == HerTransform(); // a dominated figure he hits takes the damage only
                    Vector3 push = slapsHer ? SlapPush() : Vector3.zero;
                    // Her death runs inside TakeDamage: the fall must know the push first.
                    if (slapsHer) PlayerDeathFall.PushNext(push, handAt);
                    playerHealth.TakeDamage(GlorifiedBody.Systems.DifficultyManager.EnemyDamage(meleeDamage));
                    HitEventBus.Raise(new HitInfo
                    {
                        Attacker = gameObject,
                        Victim = playerHealth.gameObject,
                        HitTransform = player,
                        HitPoint = player.position + Vector3.up * Body.ChestHeight,
                        HitNormal = -to.normalized,
                        DamageAmount = meleeDamage,
                        DamageType = DamageType.EnemyMelee,
                        WasFatal = playerHealth.IsDead
                    });
                    RunTelemetry.Event("player_hit", $"{enemyId}:melee:{meleeDamage:0}");
                    if (slapsHer) Slapped(playerHealth, push, handAt);
                }
            }
            RunTelemetry.Event("enemy_melee", $"{enemyId}:{(hit ? "hit" : "miss")}");
            OnMelee?.Invoke(hit);
        }

        /// <summary>The push of the slap: along the swing (to his left), and away from him, a little up.</summary>
        private Vector3 SlapPush()
        {
            Vector3 forward = transform.forward, left = -transform.right;
            forward.y = left.y = 0f;
            Vector3 along = (left.normalized * SlapSideShare + forward.normalized * (1f - SlapSideShare)).normalized;
            return along * SlapPushSpeed + Vector3.up * SlapPushLift;
        }

        /// <summary>A slap landed: a fatal one already fell with its push (PlayerDeathFall); one she lives through throws her (PlayerKnockdown). His line follows.</summary>
        private void Slapped(Health her, Vector3 push, Vector3 handAt)
        {
            LastSlapPush = push;
            if (her.IsDead)
            {
                SlapKills++;
                RunTelemetry.Event("slap_kills", enemyId);
                BarkBook.Say(gameObject, BarkSituation.SlapKills, 2.4f, forced: true);
                return;
            }
            if (PlayerKnockdown.Begin(her.gameObject, push, handAt) != null) SlapKnockdowns++;
            RunTelemetry.Event("slap_lands", enemyId);
            BarkBook.Say(gameObject, BarkSituation.SlapLands, 2.4f, forced: true);
        }

        private void CancelAim(State next, float seconds)
        {
            if (stream != null && stream.Running) stream.Stop(); // a stagger, a lift, the death: the stream stops
            bool wasAiming = HoldsSlot;
            if (HoldsSlot) ShooterScheduler.Release(this);
            Suppressing = false;
            laser.enabled = false;
            if (cone != null) cone.enabled = false;
            Current = next;
            timer = seconds;
            if (wasAiming) OnAimEnded?.Invoke();
        }

        /// <summary>A stagger or a stun from outside (a power, the short, a blast, a thrown body): the aim breaks, and his line stops at once (Bruno, 2026-11-16).</summary>
        public void Stagger(float seconds)
        {
            if (IsDead || seconds <= 0f) return;
            Bark.Silence(gameObject);
            DropAim(seconds);
        }

        /// <summary>The aim breaks and the body holds for the seconds, with no stagger: a kneel, a door, a retreat, a shock. His line goes on.</summary>
        public void DropAim(float seconds = 0.1f)
        {
            if (IsDead || seconds <= 0f) return;
            CancelAim(State.Staggered, seconds);
            RunTelemetry.Event("enemy_staggered", $"{enemyId}:{seconds:0.00}");
            OnStaggered?.Invoke(seconds);
        }

        private void Die()
        {
            if (IsDead) return;
            Bark.Silence(gameObject); // a death stops his line at once, its clip and its subtitle (Bruno, round 752: "Stop it at once"; as a stun, 2026-11-16)
            CancelAim(State.Dead, 0f);
            GameObject playerObject = GameObject.FindWithTag(playerTag);
            PsychicStats stats = playerObject != null ? playerObject.GetComponent<PsychicStats>() : null;
            if (stats != null) stats.NotifyKill(enemyId);
            else RunTelemetry.Event("enemy_killed", enemyId);
        }
    }
}
