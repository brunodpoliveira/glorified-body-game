using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GlorifiedBody.Boss;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// One challenge run (round 378; ChallengeMode builds it at the load of Act1). The frame after the load she wears the outfit of
    /// the pick with its loadout, her bars full. The clock starts at her first move (a step, a turn, a dodge or a charge) and runs on
    /// the game time, so the pause menu and the inventory stop it. Every armed figure of the map counts as an enemy (the guards, the
    /// soldiers, the armed staff, the power armour), and the brain when its sector is in the map; the unarmed staff and the patients
    /// are not enemies. The response team comes in waves (PROPOSED): WaveCount fireteams of four, the first the reinforcement group of
    /// G2, the next two new teams at the same place. A wave comes every WaveEvery seconds of the clock, or WaveSilence seconds after the
    /// field is clear, and never in sight of her (not while she can see G2). It knows where she is. The run ends at her death, or
    /// when the last wave came and the last enemy fell (the power armour of the Dining Hall too). The result goes to
    /// ChallengeRecords, and ChallengeResultUI shows it.
    /// </summary>
    public sealed class ChallengeRun : MonoBehaviour
    {
        public static ChallengeRun Instance { get; private set; }

        public const int WaveCount = 3;
        public const float WaveEvery = 120f;
        public const float WaveSilence = 20f;
        /// <summary>The field stays clear this long (s of game time) before the run ends: a figure that a gate shows has time to spawn.</summary>
        public const float ClearHold = 1.5f;
        public const string WaveOneFlag = "demo_g5_reinforced";
        public const string WaveRoom = "G2";
        public static readonly string[] WaveKinds = { "soldier_rifle", "soldier_pistol", "soldier_shield", "soldier_rifle" };
        /// <summary>She moved this far from her start (m, flat): the clock starts.</summary>
        public const float MoveStart = 0.3f;

        public ChallengeMode.Setup Setup { get; private set; }
        /// <summary>The outfit and the loadout are on her.</summary>
        public bool Ready { get; private set; }
        public bool Started { get; private set; }
        public bool Finished { get; private set; }
        public bool Cleared { get; private set; }
        public float Seconds { get; private set; }
        public int Kills { get; private set; }
        public float DamageTaken { get; private set; }
        public float MkUsed => Finished ? mkAtEnd : stats != null ? stats.MkSpent - mkBase : 0f;
        public int WavesCalled { get; private set; }
        public int Alive { get; private set; }
        /// <summary>The enemies of the run so far: the ones seen, and an estimate of the ones still to come (the waves, the power armour).</summary>
        public int Enemies => targets.Count + Coming;
        /// <summary>The enemies still to come: four for each wave not called, one for each power armour not called.</summary>
        public int Coming { get; private set; }
        public ChallengeResult Result { get; private set; }
        public ChallengeResult PreviousBest { get; private set; }
        public bool NewBest { get; private set; }
        public Canvas HudCanvas => hud;

        private sealed class Target
        {
            public Health health;
            public BrainFight brain;
            public bool Dead
            {
                get
                {
                    if (brain != null)
                    {
                        foreach (BrainNode n in brain.nodes) if (n != null && !n.IsDead) return false;
                        return true;
                    }
                    return health == null || health.IsDead;
                }
            }
        }

        private readonly List<Target> targets = new List<Target>();
        private readonly HashSet<Object> known = new HashSet<Object>();
        private readonly List<(SoldierBrain brain, int frame)> toTell = new List<(SoldierBrain, int)>();
        private readonly List<(Transform group, int frame)> groupsToTell = new List<(Transform, int)>();
        private readonly List<Pose> wavePlaces = new List<Pose>();
        private Transform waveParent, waveOneGroup;
        private Room waveRoom;
        private GameObject lucy;
        private Health health;
        private PsychicStats stats;
        private TankController tank;
        private PsychicPowers powers;
        private Vector3 startPos;
        private float mkBase, mkAtEnd;
        private float nextScan;
        private float clearSince = -1f, emptySince = -1f;
        private bool forceWave;
        private bool firstScan = true;
        private int pendingSpawnsNow, pendingArmourNow, waveFrame = -10;
        private Canvas hud;
        private Text timeText, killsText, waveText, hintText;

        private void Awake()
        {
            Instance = this;
            Setup = ChallengeMode.Running ?? ChallengeMode.Pick.Clone();
            // The places of the first wave (the markers of the reinforcement group of G2, hidden until its flag): the next waves come there too.
            foreach (FlagGate gate in FindObjectsByType<FlagGate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (gate.flag != WaveOneFlag) continue;
                waveOneGroup = gate.transform;
                waveParent = gate.transform.parent;
                foreach (EnemySpawn spawn in gate.GetComponentsInChildren<EnemySpawn>(true))
                    wavePlaces.Add(new Pose(spawn.transform.position, spawn.transform.rotation));
            }
            waveRoom = Room.Of(WaveRoom);
            if (wavePlaces.Count == 0 && waveRoom != null)
                for (int i = 0; i < WaveKinds.Length; i++) wavePlaces.Add(new Pose(waveRoom.Centre + new Vector3(i * 1.2f - 1.8f, 0f, 0f), Quaternion.identity));
            if (waveParent == null && waveRoom != null) waveParent = waveRoom.transform.Find("[Figures]") ?? waveRoom.transform;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (health != null)
            {
                health.OnDamaged?.RemoveListener(OnHurt);
                health.OnDeath?.RemoveListener(OnDied);
            }
        }

        private IEnumerator Start()
        {
            gameObject.AddComponent<ChallengeResultUI>();
            BuildHud();
            yield return null; // every Start of the scene has run (her outfit of the scene, the HUD, the menus)
            Equip();
            yield return null;
            if (lucy != null) startPos = lucy.transform.position;
            Ready = true;
            RunTelemetry.Event("challenge_ready", $"{Setup.map}:{Setup.outfit}:{Setup.Words()}");
        }

        /// <summary>The pick on her: the outfit (its HP, slots and model), the loadout, every bar full, no SHORT.</summary>
        private void Equip()
        {
            lucy = GameObject.FindGameObjectWithTag("Player");
            if (lucy == null) { Debug.LogError("[Challenge] no Lucy in the scene"); return; }
            foreach (string flag in ChallengeMode.Flags) StoryFlags.Raise(flag); // a restart of the room can set the flags of its entry
            UprightRestraint.FreeAll();
            health = lucy.GetComponentInChildren<Health>();
            stats = lucy.GetComponent<PsychicStats>();
            tank = lucy.GetComponent<TankController>();
            powers = lucy.GetComponent<PsychicPowers>();
            ItemInventory items = lucy.GetComponent<ItemInventory>();
            DrugInventory drugs = lucy.GetComponent<DrugInventory>();
            OutfitProfile outfit = OutfitChange.Load(Setup.outfit) ?? OutfitChange.Load(OutfitChange.NudeId);
            if (stats != null && outfit != null) stats.SetOutfit(outfit);
            if (items != null) items.Clear();
            if (drugs != null)
            {
                foreach (DrugType type in System.Enum.GetValues(typeof(DrugType))) drugs.DebugSet(type, 0);
                int free = items != null ? items.Capacity : ChallengeMode.Slots(Setup.outfit);
                foreach (DrugType type in ChallengeMode.LoadoutTypes)
                {
                    int n = Mathf.Clamp(Setup.Count(type), 0, free);
                    drugs.DebugSet(type, n);
                    free -= n;
                }
            }
            if (stats != null)
            {
                stats.RefillAll();
                mkBase = stats.MkSpent;
            }
            if (health != null)
            {
                health.OnDamaged ??= new UnityEngine.Events.UnityEvent<float>();
                health.OnDamaged.AddListener(OnHurt);
                health.OnDeath ??= new UnityEngine.Events.UnityEvent();
                health.OnDeath.AddListener(OnDied);
            }
            Debug.Log($"[Challenge] she wears {outfit?.outfitId} ({health?.MaxHealth:0} HP, {items?.Capacity} slots), the loadout {Setup.Words()} ({drugs?.Total} drugs)");
        }

        private void OnHurt(float amount)
        {
            if (!Finished && amount > 0f) DamageTaken += amount;
        }

        private void OnDied() => Finish(false);

        /// <summary>The clock starts (her first move; the tests).</summary>
        public void StartClock()
        {
            if (Started || Finished || !Ready) return;
            Started = true;
            RunTelemetry.Event("challenge_clock", "start");
            Debug.Log("[Challenge] the clock starts");
        }

        /// <summary>The next wave comes as soon as she cannot see its room (the tests and the bot).</summary>
        public void CallWave() => forceWave = true;

        private void Update()
        {
            if (!Ready) return;
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip(); // no cutscene in the mode
            if (!Started && !Finished && lucy != null)
            {
                Vector3 moved = lucy.transform.position - startPos;
                moved.y = 0f;
                bool input = tank != null && (Mathf.Abs(tank.MoveInput) > 0.01f || Mathf.Abs(tank.TurnInput) > 0.01f || tank.IsDodging);
                if (input || (powers != null && powers.IsCharging) || moved.magnitude > MoveStart) StartClock();
            }
            if (Started && !Finished) Seconds += Time.deltaTime;

            if (Time.time >= nextScan)
            {
                nextScan = Time.time + 0.25f;
                Scan();
            }
            int alive = 0, kills = 0;
            foreach (Target t in targets) if (t.Dead) kills++; else alive++;
            Alive = alive;
            if (!Finished) Kills = kills;
            Tell();
            if (Finished) { UpdateHud(); return; }
            int pendingSpawns = pendingSpawnsNow;
            Coming = (WaveCount - WavesCalled) * WaveKinds.Length + pendingArmourNow;
            if (!Started) { UpdateHud(); return; }

            if (WavesCalled < WaveCount)
            {
                bool due = Seconds >= WaveEvery * (WavesCalled + 1);
                if (Alive == 0 && pendingSpawns == 0)
                {
                    if (emptySince < 0f) emptySince = Seconds;
                    if (Seconds - emptySince >= WaveSilence) due = true;
                }
                else emptySince = -1f;
                if ((due || forceWave) && TryCallWave()) { forceWave = false; emptySince = -1f; }
            }
            bool clear = WavesCalled >= WaveCount && Alive == 0 && pendingSpawns == 0 && pendingArmourNow == 0 && targets.Count > 0 && Time.frameCount > waveFrame + 2;
            if (clear)
            {
                if (clearSince < 0f) clearSince = Seconds;
                if (Seconds - clearSince >= ClearHold) Finish(true);
            }
            else clearSince = -1f;
            UpdateHud();
        }

        // Round 472: five scene searches every 0.25 s took 5.7 to 11.4 ms a frame in a fight (more objects, slower searches). The
        // shooters and the spawn markers keep their own lists, the brains, gates and arrivals are scene objects: found once.
        private BrainFight[] brainFights;
        private FlagGate[] gates;
        private HeavyArrival[] arrivals;

        private static bool Live(Component c) => c != null && c.gameObject.activeInHierarchy;

        /// <summary>The armed figures and the brains of the map that are not known yet.</summary>
        private void Scan()
        {
            brainFights ??= FindObjectsByType<BrainFight>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            gates ??= FindObjectsByType<FlagGate>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            arrivals ??= FindObjectsByType<HeavyArrival>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (DummyShooter gun in DummyShooter.All)
            {
                if (!Live(gun)) continue;
                Health h = gun.GetComponent<Health>();
                if (h == null || !known.Add(h)) continue;
                if (firstScan && h.IsDead) continue; // a body of the scene, dead before the run
                targets.Add(new Target { health = h });
            }
            foreach (BrainFight brain in brainFights)
            {
                if (!Live(brain) || !known.Add(brain)) continue;
                if (brain.room == null || !ChallengeMode.MapRooms.Contains(brain.room.id) || brain.nodes == null || brain.nodes.Length == 0) continue;
                var t = new Target { brain = brain };
                if (firstScan && t.Dead) continue;
                targets.Add(t);
            }
            firstScan = false;
            pendingSpawnsNow = PendingSpawns();
            pendingArmourNow = PendingArmour();
        }

        /// <summary>Markers that a gate just showed (they spawn in their Awake) and gates that wait until she looks away.</summary>
        private int PendingSpawns()
        {
            int n = 0;
            foreach (EnemySpawn spawn in EnemySpawn.All) if (Live(spawn)) n++;
            foreach (FlagGate gate in gates) if (Live(gate) && gate.Waiting) n++;
            return n;
        }

        /// <summary>The power armour of the Dining Hall that its squad did not call yet (HeavyArrival).</summary>
        private int PendingArmour()
        {
            int n = 0;
            foreach (HeavyArrival arrival in arrivals)
            {
                if (!Live(arrival)) continue;
                // Pending until its flag is up: HeavyArrival raises it 1.5 s after the call (the squad's bark), then its gate shows the armour.
                if (arrival.squad == null || (!string.IsNullOrEmpty(arrival.flag) && StoryFlags.Has(arrival.flag))) continue;
                Room room = arrival.squad.GetComponentInParent<Room>();
                if (room != null && !ChallengeMode.MapRooms.Contains(room.id)) continue;
                n++;
            }
            return n;
        }

        /// <summary>The next wave, unless she can see its room. True when it came.</summary>
        private bool TryCallWave()
        {
            if (WavesCalled >= WaveCount || waveParent == null) return false;
            if (waveRoom != null && RoomTracker.Current != null && RoomTracker.IsDrawn(waveRoom)) return false;
            int wave = WavesCalled + 1;
            if (wave == 1 && waveOneGroup != null && !StoryFlags.Has(WaveOneFlag))
            {
                StoryFlags.Raise(WaveOneFlag); // its FlagGate shows the four of the reinforcement group
                groupsToTell.Add((waveOneGroup, Time.frameCount));
            }
            else
            {
                for (int i = 0; i < WaveKinds.Length; i++)
                {
                    Pose at = wavePlaces[i % wavePlaces.Count];
                    var marker = new GameObject($"Wave{wave}_{(char)('A' + i)}");
                    marker.SetActive(false);
                    marker.transform.SetParent(waveParent, false);
                    marker.transform.SetPositionAndRotation(at.position, at.rotation);
                    EnemySpawn spawn = marker.AddComponent<EnemySpawn>();
                    spawn.kind = WaveKinds[i];
                    string figureName = marker.name;
                    marker.SetActive(true); // its Awake puts the figure in place of the marker
                    Transform figure = waveParent.Find(figureName);
                    if (figure != null && figure.TryGetComponent(out SoldierBrain brain)) toTell.Add((brain, Time.frameCount));
                }
            }
            WavesCalled = wave;
            waveFrame = Time.frameCount;
            nextScan = 0f; // the new figures join the targets at the next frame
            RunTelemetry.Event("challenge_wave", $"{wave} at {Seconds:0.0}s");
            Debug.Log($"[Challenge] wave {wave} of {WaveCount} comes at {ChallengeRecords.Clock(Seconds)} in {WaveRoom}");
            return true;
        }

        /// <summary>A wave knows where she is (as Control tells the team, TeamReinforcement): a frame after its spawn.</summary>
        private void Tell()
        {
            for (int i = groupsToTell.Count - 1; i >= 0; i--)
            {
                (Transform group, int frame) = groupsToTell[i];
                if (group == null) { groupsToTell.RemoveAt(i); continue; }
                SoldierBrain[] brains = group.GetComponentsInChildren<SoldierBrain>();
                if (brains.Length == 0 || Time.frameCount <= frame + 1) continue;
                foreach (SoldierBrain b in brains) toTell.Add((b, Time.frameCount - 2));
                groupsToTell.RemoveAt(i);
            }
            if (lucy == null) return;
            for (int i = toTell.Count - 1; i >= 0; i--)
            {
                (SoldierBrain brain, int frame) = toTell[i];
                if (brain == null) { toTell.RemoveAt(i); continue; }
                if (Time.frameCount <= frame + 1) continue;
                if (brain.Current != SoldierBrain.Phase.Dead)
                {
                    brain.Alert("control", callOthers: false);
                    brain.Team?.Told(lucy.transform.position);
                }
                toTell.RemoveAt(i);
            }
        }

        private void Finish(bool cleared)
        {
            if (Finished) return;
            Finished = true;
            Cleared = cleared;
            int kills = 0;
            foreach (Target t in targets) if (t.Dead) kills++;
            Kills = kills;
            mkAtEnd = stats != null ? stats.MkSpent - mkBase : 0f;
            Result = new ChallengeResult
            {
                map = Setup.map,
                outfit = Setup.outfit,
                loadout = Setup.Words(),
                seconds = Seconds,
                kills = Kills,
                enemies = Enemies,
                damage = DamageTaken,
                mk = mkAtEnd,
                maxHp = health != null ? health.MaxHealth : 0f,
                cleared = cleared,
            };
            Result.grade = ChallengeRecords.Grade(Result);
            PreviousBest = ChallengeRecords.Best(Setup.map, Setup.outfit);
            NewBest = ChallengeRecords.Submit(Result);
            RunTelemetry.Event("challenge_end", $"{(cleared ? "clear" : "death")} {ChallengeRecords.Clock(Seconds)} kills {Kills}/{Result.enemies} damage {DamageTaken:0} mk {mkAtEnd:0} grade {Result.grade}{(NewBest ? " best" : "")}");
            Debug.Log($"[Challenge] the run ends ({(cleared ? "the last enemy fell" : "her death")}): {ChallengeRecords.Clock(Seconds)}, kills {Kills}/{Result.enemies}, damage {DamageTaken:0}, MK {mkAtEnd:0}, grade {Result.grade}{(NewBest ? ", the new best" : "")}");
            UpdateHud();
            if (cleared) StartCoroutine(CompleteSoon());
        }

        /// <summary>The last kill plays out, then the game stops for the result screen (her death has its own beat: PlayerDeathFlowController).</summary>
        private IEnumerator CompleteSoon()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            GameManager.Instance?.CompleteLevel();
        }

        // ── Retry and Quit (the pause menu, the result screen) ─────────────────────────────────────────

        /// <summary>The run again from the start: the same map, outfit and loadout.</summary>
        public static void Retry() => Restart(ChallengeMode.Running ?? ChallengeMode.Pick);

        /// <summary>A new run with this setup (Retry, the tests).</summary>
        public static void Restart(ChallengeMode.Setup setup)
        {
            ChallengeMode.Chosen = setup.Clone();
            ChallengeMode.Requested = true;
            StoryFlags.Set(null); // the gates of the level read the flags in their Awake: the waves of the last run must not show
            RunTelemetry.Event("challenge_retry", setup.outfit);
            GameManager.Instance?.RestartLevel();
        }

        /// <summary>Back to the main menu, on the challenge screens (PROPOSED).</summary>
        public static void Quit()
        {
            ChallengeMode.ReturnToMenu = true;
            GameManager.Instance?.LoadMainMenu();
        }

        // ── The HUD: the clock, the kills, the wave ────────────────────────────────────────────────────

        private void BuildHud()
        {
            var canvasObj = new GameObject("ChallengeHudCanvas");
            canvasObj.transform.SetParent(transform, false);
            hud = canvasObj.AddComponent<Canvas>();
            hud.renderMode = RenderMode.ScreenSpaceOverlay;
            hud.sortingOrder = 40; // under the menus (100 and more)
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // A small AC3 plate at the top centre: the orange edge, the time big, the kills and the wave under it.
            Image plate = MenuStyle.Plate(canvasObj.transform, "ClockPlate", new Color(0.02f, 0.025f, 0.035f, 0.78f), MenuStyle.OrangeDeep);
            MenuStyle.Place(plate.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(470f, 112f));
            Text label = MenuStyle.Words(plate.transform, "TimeLabel", "TIME", MenuStyle.Head, 26, MenuStyle.Orange, TextAnchor.MiddleLeft);
            MenuStyle.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -12f), new Vector2(120f, 40f));
            timeText = MenuStyle.Words(plate.transform, "Time", "00:00.00", MenuStyle.Head, 58, MenuStyle.OffWhite, TextAnchor.MiddleRight);
            MenuStyle.Place(timeText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -4f), new Vector2(330f, 64f));
            killsText = MenuStyle.Words(plate.transform, "Kills", "", MenuStyle.Body, 22, MenuStyle.Silver, TextAnchor.MiddleLeft);
            MenuStyle.Place(killsText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(26f, 10f), new Vector2(260f, 32f));
            waveText = MenuStyle.Words(plate.transform, "Wave", "", MenuStyle.Body, 22, MenuStyle.Green, TextAnchor.MiddleRight);
            MenuStyle.Place(waveText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-26f, 10f), new Vector2(200f, 32f));
            hintText = MenuStyle.Words(canvasObj.transform, "Hint", "MOVE TO START THE CLOCK", MenuStyle.Head, 26, MenuStyle.Green, TextAnchor.MiddleCenter);
            MenuStyle.Place(hintText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -142f), new Vector2(600f, 36f));
            UpdateHud();
        }

        // Round 477: the HUD texts change only when their values change (new strings every frame were garbage).
        private int shownHundredths = -1, shownKills = -1, shownLeft = -1, shownWave = -1;

        private void UpdateHud()
        {
            if (timeText == null) return;
            int hundredths = Mathf.FloorToInt(Seconds * 100f);
            if (hundredths != shownHundredths) { shownHundredths = hundredths; timeText.text = ChallengeRecords.Clock(Seconds); }
            timeText.color = Finished ? (Cleared ? MenuStyle.Green : MenuStyle.Orange) : MenuStyle.OffWhite;
            if (Kills != shownKills || Alive + Coming != shownLeft) { shownKills = Kills; shownLeft = Alive + Coming; killsText.text = $"KILLS  {Kills}     LEFT  {Alive + Coming}"; }
            if (WavesCalled != shownWave) { shownWave = WavesCalled; waveText.text = $"WAVE  {WavesCalled} / {WaveCount}"; }
            bool hint = Ready && !Started && !Finished;
            if (hintText.gameObject.activeSelf != hint) hintText.gameObject.SetActive(hint);
        }
    }
}
