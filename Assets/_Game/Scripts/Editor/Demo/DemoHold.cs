#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using GlorifiedBody.Combat;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Story;

namespace GlorifiedBody.Editor.Demo
{
    /// <summary>
    /// The Hold, map v3 (DEMO_PLAN §5.0, §6 beats 1 to 5e, §10.6; rounds 118, 119 and 123): a clear box for one patient
    /// that hangs in a black hall, the start of the demo. It replaces W1 and W1B. Nine rooms of play and the tube:
    ///   H1 the cell (the upright restraint), H2 treatment (two scientists, L35), H3 the guard post (two guards, L9),
    ///   H4 the Theatre and its booth (the nurse with the security card, L36, the fire alarm), H5 the airlock (the gurney, the
    ///   voice), HT the tube over the gap (the ride, then EXTEND), H6 the landing (EXTEND, the card door, the scan C11),
    ///   H7 the gallery (the arena), H8 the save room, H9 the office of Dr. Colton (the hidden door, L1), out into W2.
    /// The places and sizes follow the writer's game/act1_map_v3.py (PROPOSED), with three changes for play: the
    /// gallery H7 is 6 m deep (2 m in the drawing: too narrow for a fight), so H6, the box and the hall stand 5 m
    /// further north, and the tube is a room of its own (HT) so the cameras see the ride.
    /// Greybox: the clear walls are opaque grey, the hall is black boxes with no collider.
    /// </summary>
    public static class DemoHold
    {
        // Flags (the saves keep them).
        public const string Free = "hold_free";
        public const string Lockdown = "hold_lockdown";
        public const string WakeDone = "demo_h1_wake";
        public const string MeetDone = "demo_h2_scientist";
        public const string CapsulesFall = "demo_h2_capsules";
        public const string GuardsOpen = "hold_h3_open";
        public const string GuardsDone = "demo_h3_guards";
        public const string RunnerCowered = "hold_h2_cowered";
        public const string Alarm = "hold_h4_alarm";
        public const string GlassBroken = "hold_h4_glass_broken";
        public const string TapePlay = "hold_l36_play";
        public const string TapeDone = "demo_h4_tape";
        public const string TubeOut = "hold_tube_out";
        public const string AirlockOpen = "hold_airlock_open"; // the card opened the glass door to the tube: the close-up of the drop shows
        public const string CardScanned = "hold_c11";
        public const string VoiceUrge = "demo_h5_voice_urge";
        public const string VoiceFed = "demo_h5_voice_fed";
        public const string VoiceHeard = "hold_voice";
        public const string OfficeShut = "hold_h9_shut";
        public const string TheaterLocked = "hold_h4_locked";   // the theater's door shuts behind her (Bruno, 2026-11-15)
        public const string TheaterRelease = "hold_h4_release"; // the fire alarm or the booth's button opens it
        public const string RunnerOut = "hold_h2_runner_out";   // the runner's door opens when the first scientist dies (Bruno, 2026-11-15)
        public const string RunnerShut = "hold_h2_runner_shut"; // and shuts behind him when he cowers in the stores
        public const string Music = DemoWard.Music;

        public static string BoothSign => DemoPlan.Sign("H4, the booth door", "THEATER CONTROL. AUTHORIZED STAFF ONLY. DOOR RELEASES ON FIRE ALARM."); // DEMO_PLAN §7 (rounds 138 and 142)
        public static readonly string[] Ids = { "H1", "H2", "H2b", "H3", "H3b", "H4", "H5", "HT", "H6", "H7", "H8", "H9" };

        // The places (metres, the ward's frame: x east, z north). The writer's drawing, H6 and the box 5 m north.
        public const float BoxZ0 = 33f, BoxZ1 = 38f, DoorZ = 35.5f, TubeZ0 = 34.3f, TubeZ1 = 36.7f, TubeWidth = 2.4f, TubeHeight = 2.9f; // 0.1 m of lintel under the 3 m ceiling: a camera of H6 saw over the doorway into the tube
        // The gap (Bruno, 2026-11-15: "extend the gap ... to be clear you can't jump over it"): 12 m from the airlock to the landing (6 m before).
        public const float TubeX0 = -8f, TubeX1 = 4f, LandingX0 = -12f, LandingX1 = -8f, LandingDoorX = -10f;
        public static readonly Vector3 LucyStart = new Vector3(29.05f, 0f, 35.5f);
        // The theater (Bruno, 2026-11-15: "bigger to accommodate gurney and surgical bed"): 11 x 7 m, the booth on its north strip.
        public const float TheaterX0 = 4f, TheaterZ0 = 42f, TheaterZ1 = 49f, BoothFront = 47.2f;

        /// <summary>
        /// Bruno, 2026-11-15: "the short lasts long enough to kill the nurse on the control room" and "the short kills the scientist
        /// with the card every time". So two rooms more on the way: the stores H2b between treatment and the guard post (the second
        /// scientist runs into it and its door shuts behind him: the short does not pass a wall; since round 633 he has no card), and the scrub room H3b between the
        /// guard post and the theater. H1 and H2 stand 4 m further east for H2b.
        /// </summary>
        public static List<RoomSpec> Rooms() => new List<RoomSpec>
        {
            Spec("H1", "THE CELL", 25, BoxZ0, 31, BoxZ1, H1, new Door('W', DoorZ, "H2")),
            Spec("H2", "TREATMENT", 19, BoxZ0, 25, BoxZ1, H2, new Door('E', DoorZ, "H1"), RunnerDoor("H2b")),
            Spec("H2b", "STORES", 15, BoxZ0, 19, BoxZ1, H2b, RunnerDoor("H2"), new Door('W', DoorZ, "H3", fire: true, jammed: true, leverRoom: "none", unbreakable: true)),
            // The gurney's way out of the theater to the gap (Bruno, 2026-11-15) has tall doorways: she rides it standing.
            Spec("H3", "GUARD POST", 9, BoxZ0, 15, BoxZ1, H3, new Door('E', DoorZ, "H2b", fire: true, jammed: true, leverRoom: "none", unbreakable: true),
                new Door('W', DoorZ, "H5", height: TubeHeight), new Door('N', 12, "H3b", height: TubeHeight)),
            Spec("H3b", "SCRUB ROOM", 9, BoxZ1, 15, TheaterZ0, H3b, new Door('S', 12, "H3", height: TubeHeight), TheaterDoor("H4")),
            Spec("H4", "THE THEATER", TheaterX0, TheaterZ0, 15, TheaterZ1, H4, TheaterDoor("H3b")),
            // The doorways of the tube skip the exit rule (2026-11-16): the close-up of the drop and the front shot from the landing
            // (Bruno's three shots of the crossing, DemoHold.H5 and HT) cannot show the doorway they stand at, and the tube shows the way.
            Spec("H5", "AIRLOCK", 4, BoxZ0, 9, BoxZ1, H5, new Door('E', DoorZ, "H3", height: TubeHeight), new Door('W', DoorZ, "HT", width: TubeWidth, height: TubeHeight, exitShot: false)),
            Spec("HT", "THE TUBE", TubeX0, TubeZ0, TubeX1, TubeZ1, HT, new Door('E', DoorZ, "H5", width: TubeWidth, height: TubeHeight, exitShot: false),
                new Door('W', DoorZ, "H6", width: TubeWidth, height: TubeHeight, exitShot: false)),
            Spec("H6", "LANDING", LandingX0, 29, LandingX1, 37, H6, new Door('E', DoorZ, "HT", width: TubeWidth, height: TubeHeight), new Door('S', LandingDoorX, "H7")),
            Spec("H7", "THE GALLERY", LandingX0, 23, 14, 29, H7, new Door('N', LandingDoorX, "H6"), new Door('S', 4, "H8", fire: true)),
            Spec("H8", "SAVE ROOM", 1, 19, 7, 23, H8, new Door('N', 4, "H7", fire: true),
                new Door('S', 4, "H9", fire: true, jammed: true, leverRoom: "H8", unbreakable: true, jamFlag: OfficeShut)),
            Spec("H9", "DR. COLTON'S OFFICE", 1, 14, 7, 19, H9, new Door('N', 4, "H8", fire: true, jammed: true, leverRoom: "H8", unbreakable: true, jamFlag: OfficeShut),
                new Door('S', 4, "W2")),
        };

        /// <summary>
        /// The theater's door (Bruno, 2026-11-15): open at the start; it shuts and jams behind her when she is in the theater
        /// (TheaterLocked), and nothing breaks it ("an invincible one, shows that there are those"). The fire alarm or the
        /// booth's button opens it (TheaterRelease, Wire). Tall, for the gurney.
        /// </summary>
        private static Door TheaterDoor(string to) => new Door(to == "H4" ? 'N' : 'S', 12, to, fire: true, height: TubeHeight, leverRoom: "none", unbreakable: true, jamFlag: TheaterLocked);

        /// <summary>
        /// The runner's door, H2 to the stores (Bruno, 2026-11-15, "run out of reach"): shut at the start; it opens when the
        /// first scientist dies (RunnerOut), he runs through, and it shuts and jams behind him when he cowers (RunnerShut). The
        /// guards open it again on their way (GuardsOpen). No lever, nothing breaks it. Wire sets the open flags.
        /// </summary>
        private static Door RunnerDoor(string to) => new Door(to == "H2b" ? 'W' : 'E', DoorZ, to, fire: true, jammed: true, leverRoom: "none", unbreakable: true, jamFlag: RunnerShut);

        private static RoomSpec Spec(string id, string title, float x0, float z0, float x1, float z1, System.Action<DemoRoom> dress, params Door[] doors)
        {
            var spec = new RoomSpec { Id = id, Title = title, Floor = DemoItems.Floor2, Music = Music, X0 = x0, Z0 = z0, X1 = x1, Z1 = z1, Dress = dress };
            spec.Doors.AddRange(doors);
            return spec;
        }

        private static GameObject NoCollider(GameObject obj)
        {
            foreach (Collider c in obj.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            return obj;
        }

        private static GameObject Visual(DemoRoom r, GameObject parent, string name, Vector3 centre, Vector3 size, Color colour, string id) =>
            NoCollider(r.Box(parent, name, centre, size, DemoRoom.Colour(id, colour)));

        // ── H1, the cell ──────────────────────────────────────────────

        /// <summary>
        /// The cell (beat 1, 1b; cutscene 01 version 3): the upright frame, the drain line, the cage, the steel tray with the
        /// morning dose (one WARSPITE). The game opens black on cutscene 01 (Bruno, 2026-11-04), then she is in the frame:
        /// the Interact key pressed again and again frees her (UprightRestraint). The camera of the frame looks at her from
        /// the front, a little low (cutscene 01, "Breaking free", item 1).
        /// </summary>
        private static void H1(DemoRoom r)
        {
            Vector3 f = LucyStart;
            GameObject frame = MenuLoopSetup.EnsureChild(r.Props, "Restraint_Frame");
            Color steel = new Color(0.82f, 0.83f, 0.86f);
            NoCollider(r.Box(frame, "Frame_Base", f + new Vector3(0.25f, 0.03f, 0f), new Vector3(1.0f, 0.06f, 1.0f), DemoRoom.Colour("frame_steel", steel))); // she stands on it
            r.Box(frame, "Frame_Back", f + new Vector3(0.42f, 1.05f, 0f), new Vector3(0.1f, 2.0f, 0.8f), DemoRoom.Colour("frame_steel", steel));
            Visual(r, frame, "Frame_Brace", f + new Vector3(0.3f, 1.62f, 0f), new Vector3(0.18f, 0.3f, 0.45f), new Color(0.3f, 0.3f, 0.32f), "frame_pad");
            Visual(r, frame, "Filter_Box", f + new Vector3(0.38f, 1.2f, 0.52f), new Vector3(0.16f, 0.24f, 0.16f), new Color(0.85f, 0.55f, 0.12f), "filter_amber");
            var straps = new List<GameObject>();
            foreach ((string n, float y) in new[] { ("Strap_Wrists", 1.05f), ("Strap_Chest", 1.3f), ("Strap_Hips", 0.92f) })
                straps.Add(Visual(r, frame, n, f + new Vector3(-0.12f, y, 0f), new Vector3(0.05f, 0.08f, 0.62f), new Color(0.12f, 0.12f, 0.13f), "strap"));
            GameObject line = Visual(r, frame, "Drain_Line", f + new Vector3(0.15f, 1.38f, 0.3f), new Vector3(0.03f, 0.03f, 0.5f), new Color(0.75f, 0.9f, 0.95f), "drain_line");
            line.transform.rotation = Quaternion.Euler(-20f, 0f, 0f);
            GameObject cage = Visual(r, frame, "Crown_Cage", f + new Vector3(0f, 1.78f, 0f), new Vector3(0.42f, 0.36f, 0.42f), new Color(0.55f, 0.56f, 0.5f), "wire_cage");
            cage.isStatic = false;
            UprightRestraint restraint = MenuLoopSetup.EnsureComponent<UprightRestraint>(frame);
            restraint.freeFlag = Free;
            restraint.lockdownFlag = Lockdown;
            restraint.straps = straps.ToArray();
            restraint.drainLine = line;
            restraint.cage = cage.transform;
            restraint.cageFallen = f + new Vector3(-0.7f, 0.15f, 0.75f);
            restraint.point = MenuLoopSetup.EnsureChild(frame, "Point").transform;
            restraint.point.position = f + new Vector3(-0.05f, 0f, 0f); // under her: in reach whatever way she faces
            restraint.range = 1.2f;
            foreach (Transform t in frame.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
            EditorUtility.SetDirty(restraint);

            r.Prop("Steel_Tray", new Vector3(27.6f, 0f, 37.2f), new Vector3(0.6f, 0.85f, 0.45f), 0.7f);
            r.Capsule("Capsule_H1", DrugType.Nalcon, new Vector3(27.6f, 1.0f, 37.2f)); // the morning dose: the first power back
            r.Prop("Drain_Cart", new Vector3(30.3f, 0f, 37.3f), new Vector3(0.6f, 1.0f, 0.5f), 0.45f);
            r.PlaceLucy(f, 270f);

            var wake = new List<ScriptStep>
            {
                ScriptStep.Raise(Feeding.LockFlag), // round 18: the feed starts locked
                ScriptStep.SetShort(90f),           // round 119: the SHORT bar about 90 percent (PROPOSED)
                ScriptStep.LockHer(),
                ScriptStep.Play(WakeOpening()),     // round 647: the title card and the black; his speech plays after the break (StevensSteps)
                ScriptStep.FreeHer(),
                ScriptStep.Restraint(frame),        // the frame holds her: every MK bar at zero, the Interact key frees her
                ScriptStep.Give(DemoItems.StevensNote().itemId, "Stevens' note added to the inventory."), // 2026-11-15: the inventory exists; the map is on the printer of H9
            };
            r.Beat("H1_Wake", WakeDone, Vector3.zero, Vector3.zero, wake.ToArray()).startsBlack = true;
            restraint.alarmSound = GlorifiedBody.Audio.Sfx.HalonHorn; // round 647: the frame alarm, once (PLACEHOLDER: the halon horn, as the alarm of the Hold in 02c)
            restraint.readyFlag = TableauDone; // round 647: the pull waits for the tableau of the Theater (Act1Round647 builds it in the level)
            EditorUtility.SetDirty(restraint);
            r.Beat(StevensBeat, StevensDone, Vector3.zero, Vector3.zero, StevensSteps().ToArray());
            // The frame's camera: in front of her, a little low, the frame and the door to H2 in view.
            r.ExtraCamera("frame", new Vector3(26.0f, 1.05f, 34.2f), f + new Vector3(0f, 1.2f, 0f), 60f, f + new Vector3(-0.2f, 1.5f, 0f), new Vector3(1.4f, 3f, 1.4f));
        }

        /// <summary>The tableau of the Theater H4 seen from the frame (round 647) is over: the pull opens (UprightRestraint.readyFlag).</summary>
        public const string TableauDone = "hold_h1_tableau";
        /// <summary>A test or a bot freed her at once (UprightRestraint.ForceBreak): Stevens' speech does not play.</summary>
        public const string FreedByForce = UprightRestraint.ForcedFlag;
        public const string StevensBeat = "H1_Stevens", StevensDone = "demo_h1_stevens";
        public const string WakeFile = "cutscenes/01_the_wake.md";
        /// <summary>The ids of his lines (round 648, take C). New ids: no clip of the round 138 take (cs01_*) can play over the new words.</summary>
        public const string StevensPrefix = "cs01c";

        /// <summary>
        /// Cutscene 01 in the order of round 647: it ends on S8 with no voice (the writer's file, "Needs from production" 0). The title
        /// card, then a black card. The stills S1 to S5 and the flashbacks are not made (round 592: no cutscenes now); S6 to S8 play in the
        /// level, as the tableau. A clip of the wake (FmvFolder/01_the_wake.webm) is the whole cutscene when it exists.
        /// </summary>
        public static CutsceneAsset WakeOpening()
        {
            CutsceneAsset wake = DemoScripts.Fmv(WakeFile, "01_the_wake", "cs01");
            bool clip = wake.shots.Length > 0 && wake.shots.Any(sh => sh.video != null);
            if (!clip)
            {
                wake.shots = new[]
                {
                    new CutsceneAsset.Shot { still = DemoV2.Still("cs07b_black"), seconds = 2.5f, panFrom = new Vector3(0f, 0f, 1f), panTo = new Vector3(0f, 0f, 1f), speaker = "", lineId = "", text = "" },
                };
                EditorUtility.SetDirty(wake);
            }
            return DemoNight.WithTitle(wake);
        }

        /// <summary>
        /// Stevens' speech after the break (rounds 647 and 648, CANON): when she is free the frame alarm sounds once, then his voice on the
        /// ceiling speaker while she stands free in the cell. Take C, whole, from the writer's file (its "## The script" holds only his
        /// four lines). No voice is made for take C (round 592: voices later): the lines are subtitles, on ids no old clip has.
        /// Her feet stop for the speech, as for the old cutscene. A test or a bot that frees her at once skips it (FreedByForce).
        /// </summary>
        public static List<ScriptStep> StevensSteps()
        {
            var steps = new List<ScriptStep>
            {
                ScriptStep.WaitFlag(Free),
                ScriptStep.StopIfFlag(FreedByForce),
                ScriptStep.Wait(2.2f), // the frame alarm (2 s), then the speaker
                ScriptStep.LockHer(),
            };
            List<ScriptStep> lines = DemoScripts.Steps(WakeFile, StevensPrefix);
            for (int i = 0; i < lines.Count; i++)
            {
                if (i == lines.Count - 1 && lines.Count > 1) steps.Add(ScriptStep.Wait(0.6f)); // the radio squelch behind him, cut off hard
                steps.Add(lines[i]);
            }
            steps.Add(ScriptStep.FreeHer());
            return steps;
        }

        // ── H2, treatment ─────────────────────────────────────────────

        /// <summary>
        /// Two scientists (beat 2, cutscene 02 staging 3). The first works at the bed behind the privacy screen, walks out
        /// and talks when she stops a step past the doorway, then attacks with the scalpel. The second stands at the bench
        /// by the door to the stores; when the first dies that door opens, he runs through it, cowers behind the linen shelf,
        /// and the door shuts behind him (Bruno, 2026-11-15, "run out of reach": the short killed him every time). He has no
        /// card (round 633, CANON: the short usually killed him, so the nurse of the H4 booth has the security card now). The
        /// capsules of the tray fall in the talk. The recorder L35 on the bench.
        /// </summary>
        private static void H2(DemoRoom r)
        {
            r.Prop("Treatment_Bed", new Vector3(20.3f, 0f, 37.1f), new Vector3(2f, 0.6f, 1f), 0.55f);
            // The sleeper under a sheet on this bed is cut (RULINGS round 582, Bruno: "Keep lift, cut others"; Act1Cuts takes it out of the saved scenes).
            r.Prop("Dressing_Cart", new Vector3(21.2f, 0f, 37.6f), new Vector3(0.5f, 0.9f, 0.4f), 0.45f);
            // H1 is the quiet room (CANON, round 118): the screen stands on the line from the H1 doorway to the scientist (z 35.8 to 36.3 at x 21.9).
            // The box is the true size of the screen and clear of the north wall: a 2.1 m box set the 1.27 m model back on that wall, off the line
            // (the Act1 faults of 2026-11-21, item 5).
            r.Prop("Privacy_Screen", new Vector3(21.9f, 0f, 36.15f), new Vector3(0.06f, 1.8f, 1.3f), 0.65f);
            r.Prop("Bench", new Vector3(20.5f, 0f, 33.45f), new Vector3(2.4f, 0.9f, 0.5f), 0.4f);
            r.Item("L35_Recorder", DemoItems.L35(), new Vector3(21.2f, 0.95f, 33.45f), new Vector3(0.16f, 0.06f, 0.1f));

            GameObject scientist = MenuLoopSetup.EnsureChild(r.Figures, "Group_Scientist");
            EnemySpawn knife = r.Figure("Scientist_Knife", "labworker_knife", new Vector3(20.9f, 0f, 36.2f), 90f, parent: scientist);
            knife.heldUntilFlag = MeetDone;
            EditorUtility.SetDirty(knife);

            // The second scientist: he runs, cowers and says his lines. No card, no scan C11, no deny or give line (round 633, CANON).
            GameObject runTo = MenuLoopSetup.EnsureChild(r.Story, "Runner_Hide");
            runTo.transform.position = RunnerHide; // in the stores, behind the linen shelf: no line from H2 through the doorway
            EnemySpawn runner = r.Figure("Scientist_Runner", "labworker", new Vector3(20.1f, 0f, 34.0f), 270f, variant: 0);
            runner.escapeTo = runTo.transform;
            runner.escapeLines = new[] { Bark("h2_runner_1"), Bark("h2_runner_2") };
            runner.cowerFlag = RunnerCowered;
            EditorUtility.SetDirty(runner);

            // The capsules roll off the tray in the talk: one EREBUS, one ORZABAL.
            GameObject tray = MenuLoopSetup.EnsureChild(r.Story, "Gate_Capsules");
            FlagGate fallen = MenuLoopSetup.EnsureComponent<FlagGate>(tray);
            fallen.flag = CapsulesFall;
            fallen.showWhenRaised = true;
            foreach (var capsule in new[] { ("Capsule_H2_Erebus", DrugType.NalconFire, new Vector3(22.6f, 0.15f, 35.0f)), ("Capsule_H2_Orzabal", DrugType.NalconLift, new Vector3(22.1f, 0.15f, 34.4f)) })
                ItemAssets.Pickup(tray, capsule.Item1, ItemAssets.Drug(capsule.Item2), PrimitiveType.Capsule, capsule.Item3, Vector3.one * 0.3f, Quaternion.Euler(0f, 0f, 90f));

            var meet = new List<ScriptStep>
            {
                ScriptStep.LockHer(),
                ScriptStep.Approach(scientist, new Vector3(22.7f, 0f, 35.9f)),
                ScriptStep.Wait(1.8f),
                ScriptStep.Raise(CapsulesFall),
                ScriptStep.Play(DemoScripts.Fmv("cutscenes/02_the_scientist.md", "02_the_scientist", "cs02")),
                ScriptStep.Approach(scientist, new Vector3(23.1f, 0f, 35.7f)), // "he steps closer. Louder. Worse."
                ScriptStep.Wait(0.5f),
                ScriptStep.FreeHer(),
                ScriptStep.AlertAlone(scientist),
            };
            r.Beat("H2_Scientist", MeetDone, new Vector3(24.1f, 1f, 35.5f), new Vector3(0.6f, 2f, 5f), meet.ToArray()); // wall to wall
            // The runner's door (RunnerDoor): open at the first scientist's death, shut when the runner cowers behind the shelf.
            // Not when the guards opened it first: then it stays open (a door shut on her way is a lock with no key).
            r.Beat("H2_Runner_Out", "demo_h2_runner", Vector3.zero, Vector3.zero,
                ScriptStep.WaitDead(scientist), ScriptStep.Raise(RunnerOut), ScriptStep.WaitFlag(RunnerCowered), ScriptStep.StopIfFlag(GuardsOpen), ScriptStep.Raise(RunnerShut));
            // The talk's camera on the south wall, east of the screen: her in the doorway from H1 (the exit rule), him as he comes round the screen.
            r.ExtraCamera("talk", new Vector3(23.2f, 2.8f, 33.3f), new Vector3(23.8f, 0.8f, 36.8f), 72f, new Vector3(23.75f, 1.5f, 36.1f), new Vector3(2.3f, 3f, 3.8f)); // the south strip by the camera: the cells
        }

        // ── H2b, the stores ───────────────────────────────────────────

        /// <summary>Where the runner cowers: the north-west corner of the stores, behind the linen shelf.</summary>
        public static readonly Vector3 RunnerHide = new Vector3(15.75f, 0f, 37.2f);

        /// <summary>
        /// The stores between treatment and the guard post (Bruno, 2026-11-15: "need a room between where she is and where the two
        /// security guards are"). The linen shelf stands across every line from H2 through the doorway to the runner's corner,
        /// so the short in H2 does not reach him (ShortController: no shock through a wall or a thing on the Default layer). The
        /// way from door to door passes south of the shelf. The name is a PLACEHOLDER for the writer.
        /// </summary>
        private static void H2b(DemoRoom r)
        {
            r.Prop("Linen_Shelf", new Vector3(17.0f, 0f, 36.725f), new Vector3(0.4f, 1.9f, 2.25f), 0.55f);
            r.Prop("Supply_Cart", new Vector3(18.3f, 0f, 37.4f), new Vector3(0.6f, 1.0f, 0.5f), 0.45f);
        }

        // ── H3, the guard post ────────────────────────────────────────

        private static void H3(DemoRoom r)
        {
            GameObject guards = MenuLoopSetup.EnsureChild(r.Figures, "Group_Guards");
            foreach ((string n, Vector3 at) in new[] { ("Guard_H3_A", new Vector3(12.6f, 0f, 34.4f)), ("Guard_H3_B", new Vector3(12.2f, 0f, 36.7f)) })
            {
                // A baton and a pistol, no shield (Bruno, 2026-11-15: "the guards in the hold all have shields, which is too quick of an
                // escalation so soon, especially in a tight space like the hold"). The arena guard of H7 keeps his shield.
                EnemySpawn g = r.Figure(n, "guard_pistol", at, 90f, parent: guards);
                g.baton = true;
                g.heldUntilFlag = GuardsOpen;
                g.askLine = Bark("h3_deny_card");
                g.askItemId = DemoItems.SecurityCard().itemId;
                g.askItemName = "the security card";
                EditorUtility.SetDirty(g);
            }
            r.Prop("Desk", new Vector3(10.2f, 0f, 37.2f), new Vector3(1.4f, 0.75f, 0.7f), 0.35f);
            r.Item("L9_Chart", DemoItems.L9(), new Vector3(10.2f, 0.78f, 37.2f), new Vector3(0.24f, 0.03f, 0.32f)); // the text log of the Hold (round 118)
            r.Prop("Monitor_Wall", new Vector3(12f, 1.0f, 33.25f), new Vector3(3.2f, 1.1f, 0.2f), 0.12f); // every room of the box
            r.Prop("Chair", new Vector3(10.4f, 0f, 36.4f), new Vector3(0.5f, 0.9f, 0.5f), 0.3f);
        }

        // ── H3b, the scrub room ───────────────────────────────────────

        /// <summary>
        /// The scrub room between the guard post and the theater (Bruno, 2026-11-15: "the short lasts long enough to kill the nurse
        /// on the control room"): 4 m more of walk. The sink and the gown rack stand by the side walls, so the gurney rides
        /// straight through. The name is a PLACEHOLDER for the writer.
        /// </summary>
        private static void H3b(DemoRoom r)
        {
            r.Prop("Scrub_Sink", new Vector3(9.5f, 0f, 40.0f), new Vector3(0.6f, 0.9f, 1.8f), 0.6f);
            r.Prop("Gown_Rack", new Vector3(14.55f, 0f, 40.0f), new Vector3(0.5f, 1.6f, 1.0f), 0.4f);
        }

        // ── H4, the Theatre and its booth ─────────────────────────────

        /// <summary>
        /// The Theatre (beat 4, §10.6): the surgery table under the arms of the Font, the drapes, the booth with its glass
        /// front. The nurse is locked in the booth. The room teaches mk_erebus (2026-12-05, Bruno: "every room teaches one power:
        /// warspite, erebus, then orzabal"): a full circle of mk_erebus on her (the glass front lets the powers through, as the
        /// speaking grille) or on the drapes of the table starts the fire alarm and the door releases (FireAlarm,
        /// GlassDoor.openFlag). Nothing breaks the glass door (2026-12-05: the two blasts of mk_warspite and the thrown gurney are
        /// gone). In the booth: the console of the tape L36 (it unlocks the feed) and the second wind pill.
        /// The nurse has THE SECURITY CARD at her hip (round 633, CANON). She gives it only when the booth door is open (round 634,
        /// CANON: no hatch): the fire on the drapes rings the alarm, the alarm opens the door, and she is alive. Asked before the
        /// scan C11 she denies it, after it she gives it. The fire on her kills her: she drops the card, it does not burn, and
        /// the alarm opened the door to it. Most players kill her, and that is fine (Bruno, round 634).
        /// </summary>
        /// <summary>The nurse of the booth and the card at her feet (round 633).</summary>
        public static readonly Vector3 NurseAt = new Vector3(6.0f, 0f, 48.3f), CardAt = new Vector3(6.3f, 0.05f, 48.1f);
        /// <summary>
        /// The reach of the scan on the nurse (round 637, CANON: she is scannable through the closed booth glass from the Theater side).
        /// At the glass her chest is 1.65 m from Lucy (the default reach is 1.5 m); 2.2 m also covers a step to the side along the glass.
        /// </summary>
        public const float NurseScanRange = 2.2f;

        /// <summary>
        /// The caption of the scan C11, on the nurse and on the reader of the airlock (round 633, CANON: the same clip). The clip is
        /// not made: the art waits (round 592, level first). DEMO_PLAN §9 has the row C11 (DemoPlanTests reads the call below).
        /// </summary>
        public const string C11Text = "PLACEHOLDER (C11, a clip, round 633): a guard pulls the lever, and the tube extends. The nurse passes the card over the reader, and the glass door unlocks. As she walks through, a close-up of her hips: the card dangles there.";
        public static string C11Caption() => DemoPlan.HasScan("C11") ? C11Text : DemoPlan.ScanCard("C11", C11Text);

        private static void H4(DemoRoom r)
        {
            // The table and the gurney changed places (Bruno, 2026-11-16: "it is possible to sequence break by floating the gurney
            // outside of the room; invert the postions of the gurney and medical table"): the table by the door, the gurney in the west half.
            r.Prop("Surgery_Table", new Vector3(12.0f, 0f, 44.6f), new Vector3(2.0f, 0.85f, 0.8f), 0.7f);
            GameObject drapes = r.Box(r.Props, "Drapes", new Vector3(12.0f, 0.92f, 44.6f), new Vector3(2.1f, 0.12f, 0.95f), DemoRoom.Colour("drapes", new Color(0.5f, 0.68f, 0.62f)));
            Target(drapes);
            foreach ((string n, float x) in new[] { ("Font_Arm_A", 6.9f), ("Font_Arm_B", 8.1f) })
                Visual(r, r.Props, n, new Vector3(x, 2.1f, 44.8f), new Vector3(0.12f, 1.2f, 0.12f), new Color(0.7f, 0.72f, 0.75f), "font_steel");
            Visual(r, r.Props, "Font_Ring", new Vector3(7.5f, 2.75f, 44.8f), new Vector3(1.8f, 0.12f, 0.6f), new Color(0.7f, 0.72f, 0.75f), "font_steel");

            // The booth: the north strip, a glass front with the door at x 13.6.
            const float front = BoothFront, doorX = 13.6f, doorW = 1.0f;
            Color glass = new Color(0.62f, 0.74f, 0.8f);
            foreach ((string n, float a, float b) in new[] { ("Booth_Glass_W", TheaterX0, doorX - doorW * 0.5f), ("Booth_Glass_E", doorX + doorW * 0.5f, 15f) })
            {
                GameObject pane = r.Box(r.Room, n, new Vector3((a + b) * 0.5f, 1.5f, front), new Vector3(b - a, 3f, 0.08f), DemoRoom.Glass("booth_pane", glass, 0.22f)); // she sees the nurse through it (2026-11-14)
                pane.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pane.layer = 2; // Ignore Raycast: her powers and her lock go through the glass (the speaking grille); her body does not
                DemoRoom.Carve(pane); // the NavMesh bakes the Default layer only: the pane carves its own hole
                GlorifiedBody.Editor.Destruction.GlassPanes.HoldGlass(pane); // round 492: on the window helper (Invincible: only the door breaks)
            }
            GameObject door = r.Box(r.Props, "Booth_Door", new Vector3(doorX, 1.15f, front), new Vector3(doorW, 2.3f, 0.06f), DemoRoom.Glass("booth_door_glass", new Color(0.7f, 0.8f, 0.86f), 0.35f));
            door.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            door.isStatic = false;
            DemoRoom.Carve(door);
            GlassDoor gd = MenuLoopSetup.EnsureComponent<GlassDoor>(door);
            gd.leaf = door.transform;
            gd.openOffset = new Vector3(doorW + 0.05f, 0f, 0f);
            gd.openFlag = Alarm;
            gd.brokenFlag = GlassBroken;
            gd.lockedText = BoothSign; // DEMO_PLAN §7
            r.Sign("Sign_Booth_Door", BoothSign, new Vector3(doorX, 2.45f, front - 0.06f), Vector3.back, new Vector2(1.0f, 0.22f), 16);
            gd.range = 1.4f;
            // The glass is on the window helper (rounds 491 and 492): the T73 A crack at each hit (round 490). It never breaks (2026-12-05).
            GlorifiedBody.Editor.Destruction.GlassPanes.BoothDoor(gd);
            GameObject shards = MenuLoopSetup.EnsureChild(r.Props, "Booth_Door_Shards");
            for (int i = 0; i < 6; i++)
                Visual(r, shards, "Shard_" + i, new Vector3(doorX - 0.4f + i * 0.16f, 0.02f, front - 0.3f + (i % 3) * 0.2f), new Vector3(0.14f, 0.02f, 0.1f), glass, "booth_glass");
            shards.isStatic = false;
            gd.shards = shards;
            EditorUtility.SetDirty(gd);

            // The card at her feet, hidden until she gives it or dies (ItemCarrier: a copy hangs at her hip while she lives).
            ItemPickup card = r.Item("Security_Card", DemoItems.SecurityCard(), CardAt, new Vector3(0.1f, 0.02f, 0.15f));
            card.gameObject.SetActive(false);
            EnemySpawn nurse = r.Figure("Nurse_Booth", "nurse", NurseAt, 180f, variant: 1);
            nurse.hides = true;
            nurse.hideLine = Bark("h4_booth_1");
            nurse.foundLine = Bark("h4_booth_2");
            nurse.foundAt = 2.5f;
            // Round 633 (CANON): the card carrier. Her old deny ("I don't know where it is") is gone: the carrier talk replaces it.
            nurse.askLine = "";
            nurse.askItemId = "";
            nurse.askItemName = "";
            nurse.drop = card;
            nurse.giveAfterFlag = CardScanned;
            // Round 634 (CANON): no hatch. The Ask reaches her only from her side of the booth glass, so only through the open door.
            nurse.askSide = r.Room.transform.Find("Booth_Glass_W");
            // The scan C11 on her and on the reader of the airlock H5: the same clip (round 633, CANON).
            nurse.scanImage = TutorialSetup.EnsureScanImage();
            nurse.scanCaption = C11Caption();
            nurse.scanFlag = CardScanned;
            nurse.scanRange = NurseScanRange; // round 637: the scan reaches her through the glass; the Ask does not (round 634)
            nurse.denyLine = Bark("h2_deny_card");
            nurse.giveLine = Bark("h2_give_card");
            EditorUtility.SetDirty(nurse);
            // In front of the glass, a camera from the south-east corner looks into the booth at the nurse (2026-11-14, Bruno:
            // "i don't see a nurse behind the theater control room"): the cell camera of that floor looked south, away from her.
            r.ExtraCamera("booth", new Vector3(14.5f, 2.5f, 42.55f), new Vector3(6.0f, 0.9f, 48.3f), 65f, new Vector3(8.55f, 1.5f, front - 0.6f), new Vector3(9.1f, 3f, 1.1f));

            r.Prop("Booth_Console", new Vector3(12.6f, 0f, 48.65f), new Vector3(1.6f, 0.85f, 0.5f), 0.25f);
            r.Prop("Booth_Monitors", new Vector3(12.6f, 0.85f, 48.85f), new Vector3(1.6f, 0.5f, 0.12f), 0.08f);
            r.Switch("Console_L36", new Vector3(12.6f, 0.95f, 48.5f), TapePlay, "Play the tape?", "play the tape", "").range = 1.0f; // not through the glass
            r.Prop("Drug_Cabinet", new Vector3(14.4f, 0f, 48.7f), new Vector3(0.6f, 0.9f, 0.4f), 0.6f);
            r.Capsule("Second_Wind_H4", DrugType.DFelon, new Vector3(14.4f, 1.05f, 48.7f));
            var tape = new List<ScriptStep>
            {
                ScriptStep.WaitFlag(TapePlay),
                ScriptStep.LockHer(),
                ScriptStep.Play(DemoScripts.Cards(DemoScripts.Lines(DemoItems.HoldLines, "L36"), "l36_incident_tape", "l36")),
                ScriptStep.Give(DemoItems.L36().itemId),
                ScriptStep.Raise(FirstFeed.TapeFlag),
                ScriptStep.Raise(Feeding.UnlockFlag), // round 118, CANON: the video log unlocks the feed
                ScriptStep.FreeHer(),
            };
            r.Beat("H4_Tape", TapeDone, Vector3.zero, Vector3.zero, tape.ToArray());

            // The fire alarm of the room: red lamps, and the drapes burn when the fire was on them.
            GameObject alarmObj = MenuLoopSetup.EnsureChild(r.Story, "Fire_Alarm_H4");
            alarmObj.transform.position = new Vector3(9.5f, 0f, 45.5f);
            FireAlarm alarm = MenuLoopSetup.EnsureComponent<FireAlarm>(alarmObj);
            alarm.flag = Alarm;
            alarm.size = new Vector3(11f, 3.5f, 7f);
            alarm.paLines = DemoScripts.Lines("lines/T5_pa.md", "Call F", "*").ConvertAll(l => l.text).ToArray(); // round 125: call F
            GameObject lamps = MenuLoopSetup.EnsureChild(r.Props, "Alarm_Lamps");
            foreach (float x in new[] { TheaterX0 + 0.4f, 14.6f })
                Visual(r, lamps, "Alarm_Lamp_" + x.ToString("0.0"), new Vector3(x, 2.7f, TheaterZ0 + 0.25f), new Vector3(0.25f, 0.18f, 0.12f), new Color(1f, 0.1f, 0.05f), "alarm_red");
            lamps.isStatic = false;
            alarm.lamps = lamps;
            GameObject flames = MenuLoopSetup.EnsureChild(r.Props, "Drape_Flames");
            for (int i = 0; i < 4; i++)
                Visual(r, flames, "Flame_" + i, new Vector3(12.0f - 0.675f + i * 0.45f, 1.3f, 44.6f), new Vector3(0.3f, 0.7f, 0.05f), i % 2 == 0 ? new Color(1f, 0.45f, 0.08f) : new Color(1f, 0.8f, 0.2f), "flame_" + (i % 2)); // over the drapes of the table (2026-12-05: they stood at the gurney's place)
            flames.isStatic = false;
            alarm.flames = flames;
            EditorUtility.SetDirty(alarm);

            // The rework of 2026-11-15 (Bruno: "every power has its chance to shine"): the gurney stands in the theater; the door
            // shuts behind her and nothing breaks it; the nurse in the booth holds the way out. Fire on her (or on the drapes) rings
            // the alarm and opens both doors (2026-12-05: the one way, so the room teaches mk_erebus; the glass no longer breaks).
            // Then the gurney goes with her to the gap.
            Gurney(r, new Vector3(7.5f, 0f, 44.8f), 180f); // in the west half, where the table stood (2026-11-16)
            r.Switch("Theater_Release", new Vector3(TheaterX0 + 0.45f, 1.2f, TheaterZ1 - 0.18f), TheaterRelease, ReleaseQuestion, "press the door release", "").range = 1.2f; // not through the glass
            // Round 591: the label plate over the button.
            r.Sign("Sign_Theater_Release", ReleasePlate, new Vector3(TheaterX0 + 0.45f, 1.52f, TheaterZ1 - 0.16f), Vector3.back, ReleasePlateSize, 20);
            r.Beat("H4_Lock", "demo_h4_locked", new Vector3(9.5f, 1f, 43.9f), new Vector3(10.6f, 2f, 1.6f), ScriptStep.Raise(TheaterLocked));
            r.Beat("H4_Alarm_Release", "demo_h4_alarm_release", Vector3.zero, Vector3.zero, ScriptStep.WaitFlag(Alarm), ScriptStep.Raise(TheaterRelease));

            // Her first feed after the tape is cutscene 02b (FirstFeed). One watcher for the whole game, here.
            GameObject watcher = MenuLoopSetup.EnsureChild(r.Story, "First_Feed");
            MenuLoopSetup.EnsureComponent<FirstFeed>(watcher).cutscene = DemoScripts.Fmv("cutscenes/02b_the_chart.md", "02b_the_chart", "cs02b");
        }

        /// <summary>
        /// The steel transfer gurney (round 118, CANON: the one thing in the Hold that cannot break). Bruno, 2026-11-15: it stands
        /// in the theater (a lock target, a prop that never breaks), and she rides it out to the gap (Rideable). It no longer breaks
        /// the booth's glass door (2026-12-05).
        /// </summary>
        public const string SoftlockCutscenePath = ScriptTestSetup.CutscenesFolder + "/cutscene_02c_the_softlock.asset";
        public const string SoftlockLines = "cutscenes/02c_the_softlock.md";

        /// <summary>
        /// Cutscene 02c, the softlock (game/cutscenes/02c_the_softlock.md; the story CANON, round 297; the rewind CANON, round 307,
        /// option C). The first pass of the script: a dark card for each still S1 to S8 with its stage direction as the text, the
        /// alarm as the only sound, the night nurse's line (round 298, take 8) as a subtitle. Then the rewind: the stills run back fast,
        /// S8 to S1, a fraction of a second each, and it stops hard on the airlock: S9 is the room itself, she and the gurney at the
        /// edge of the gap (HoldSoftlock restores them while the cards hide the room). PLACEHOLDER until the stills exist (Nano Banana
        /// Pro). PROPOSED: the halon horn stands in for the alarm of the Hold, the gas hiss under S4; the backwards alarm of the
        /// rewind waits for its sound. The asset keeps the file id of the old card cutscene_hold_gurney_lost (round 296).
        /// </summary>
        private static GlorifiedBody.Story.CutsceneAsset SoftlockCutscene()
        {
            System.IO.Directory.CreateDirectory(ScriptTestSetup.CutscenesFolder);
            var asset = AssetDatabase.LoadAssetAtPath<GlorifiedBody.Story.CutsceneAsset>(SoftlockCutscenePath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<GlorifiedBody.Story.CutsceneAsset>();
                AssetDatabase.CreateAsset(asset, SoftlockCutscenePath);
            }
            asset.name = System.IO.Path.GetFileNameWithoutExtension(SoftlockCutscenePath);
            asset.cutsceneId = "02c_the_softlock";
            asset.music = null;
            Texture2D card = AssetDatabase.LoadAssetAtPath<Texture2D>(DemoScripts.FmvCardPath) ?? TutorialSetup.EnsureScanImage();
            AudioClip alarm = Resources.LoadAll<AudioClip>("Audio/Sfx/" + GlorifiedBody.Audio.Sfx.HalonHorn).FirstOrDefault();
            AudioClip gas = Resources.LoadAll<AudioClip>("Audio/Sfx/" + GlorifiedBody.Audio.Sfx.GasHiss).FirstOrDefault();
            List<(string id, string text)> stills = SoftlockStills();
            List<(string speaker, string text)> spoken = DemoScripts.Lines(SoftlockLines);
            var shots = new List<GlorifiedBody.Story.CutsceneAsset.Shot>();
            GlorifiedBody.Story.CutsceneAsset.Shot Card(string who, string words, float secs, string line = "", AudioClip clip = null) =>
                new GlorifiedBody.Story.CutsceneAsset.Shot
                {
                    still = card, seconds = secs, panFrom = new Vector3(0f, 0f, 1f), panTo = new Vector3(0f, 0f, 1f),
                    speaker = who, lineId = line, text = words, sound = clip,
                };
            foreach ((string id, string text) in stills)
            {
                if (id == "S9") continue; // S9 is the airlock itself, the way back to play
                shots.Add(Card("PLACEHOLDER", text, Mathf.Clamp(1.0f + text.Length * 0.02f, 2f, 3f), "", id == "S1" ? alarm : id == "S4" ? gas : null));
            }
            int n = 0;
            foreach ((string speaker, string text) in spoken) shots.Add(Card(speaker, text, 3.5f, $"cs02c_{n++:00}"));
            // The rewind (round 307, option C): back fast, S8 to S1, then the hard stop on the airlock.
            for (int i = stills.Count - 1; i >= 0; i--)
                if (stills[i].id != "S9") shots.Add(Card("PLACEHOLDER", stills[i].id + " (the rewind)", 0.16f));
            if (stills.Count == 0) Debug.LogWarning("[DemoHold] no stills in " + SoftlockLines + ": cutscene 02c has only its line");
            asset.shots = shots.ToArray();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[DemoHold] cutscene 02c: {stills.Count} stills in the script, {spoken.Count} spoken line(s), {shots.Count} shots, {shots.Sum(x => x.seconds):0.0} s");
            return asset;
        }

        /// <summary>The stage directions "(S1. ...)" of the script of 02c, in order.</summary>
        private static List<(string id, string text)> SoftlockStills()
        {
            var stills = new List<(string, string)>();
            string path = System.IO.Path.Combine(DemoScripts.WriterGame, SoftlockLines);
            if (!System.IO.File.Exists(path)) return stills;
            bool inScript = false;
            foreach (string raw in System.IO.File.ReadAllLines(path))
            {
                if (raw.StartsWith("## ")) { inScript = raw.StartsWith("## The script"); continue; }
                if (!inScript) continue;
                var m = System.Text.RegularExpressions.Regex.Match(raw.Trim(), @"^\((S\d+)\.\s*(.+)\)$");
                if (m.Success) stills.Add((m.Groups[1].Value, m.Groups[1].Value + ". " + m.Groups[2].Value.Trim()));
            }
            return stills;
        }

        private static void Gurney(DemoRoom r, Vector3 at, float yaw)
        {
            GameObject gurney = new GameObject("Steel_Gurney");
            gurney.transform.SetParent(r.Props.transform, false);
            gurney.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            gurney.layer = 2; // Ignore Raycast: the gurney's own sweeps skip it; her feet still find the deck
            BoxCollider body = gurney.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.375f, 0f);
            body.size = new Vector3(0.75f, 0.75f, 2.0f);
            // The pieces: local places under the gurney (RoomKit.Box takes a local position; 2026-11-14 the deck stood 36 m away
            // and the four legs were one, so the gurney was only its collider), a deck, four legs on wheels, two low side
            // rails, a push bar at the foot.
            Material steel = DemoRoom.Colour("gurney_steel", new Color(0.78f, 0.8f, 0.84f));
            Material dark = DemoRoom.Colour("gurney_wheel", new Color(0.12f, 0.12f, 0.13f));
            void Piece(string n, Vector3 at, Vector3 size, Material m) => NoCollider(RoomKit.Box(gurney, n, at, size)).GetComponent<Renderer>().sharedMaterial = m;
            Piece("Deck", new Vector3(0f, 0.7f, 0f), new Vector3(0.75f, 0.1f, 2.0f), steel);
            int legs = 0;
            foreach (Vector3 leg in new[] { new Vector3(-0.3f, 0f, -0.9f), new Vector3(0.3f, 0f, -0.9f), new Vector3(-0.3f, 0f, 0.9f), new Vector3(0.3f, 0f, 0.9f) })
            {
                Piece("Leg_" + legs, leg + Vector3.up * 0.4f, new Vector3(0.05f, 0.6f, 0.05f), steel);
                Piece("Wheel_" + legs++, leg + Vector3.up * 0.05f, new Vector3(0.06f, 0.1f, 0.1f), dark);
            }
            Piece("Rail_L", new Vector3(-0.36f, 0.85f, 0f), new Vector3(0.03f, 0.04f, 1.8f), steel);
            Piece("Rail_R", new Vector3(0.36f, 0.85f, 0f), new Vector3(0.03f, 0.04f, 1.8f), steel);
            Piece("Push_Bar", new Vector3(0f, 1.0f, -1.0f), new Vector3(0.7f, 0.04f, 0.04f), steel);
            Piece("Push_Post_L", new Vector3(-0.33f, 0.88f, -1.0f), new Vector3(0.03f, 0.25f, 0.03f), steel);
            Piece("Push_Post_R", new Vector3(0.33f, 0.88f, -1.0f), new Vector3(0.03f, 0.25f, 0.03f), steel);
            foreach (Transform t in gurney.GetComponentsInChildren<Transform>()) { t.gameObject.isStatic = false; t.gameObject.layer = 2; }
            MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(gurney).ignoreFromBuild = true;
            UnityEngine.AI.NavMeshObstacle carve = gurney.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            carve.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            carve.center = body.center;
            carve.size = body.size;
            carve.carving = true;
            Rideable ride = gurney.AddComponent<Rideable>();
            ride.cost = 40f; // PROPOSED: a full bar crosses twice
            ride.emptyText = "The gurney does not rise. The mk_orzabal bar is empty.";
            ride.range = 1.7f;
            EditorUtility.SetDirty(ride);
            LockOnTargetable target = MenuLoopSetup.EnsureComponent<LockOnTargetable>(gurney);
            var so = new SerializedObject(target);
            so.FindProperty("fallbackHeight").floatValue = 0.6f;
            so.FindProperty("isProp").boolValue = true;
            so.FindProperty("heavy").boolValue = false;
            so.FindProperty("unbreakable").boolValue = true; // steel: a throw does not break it
            so.ApplyModifiedPropertiesWithoutUndo();
            // Lost in the gap before EXTEND, with her still on the Hold's side: the softlock (Bruno, 2026-11-16). No death. Since round 303
            // (DEMO_PLAN §10.6 item 2): cutscene 02c, the rewind, she and the gurney back in the airlock H5 (HoldSoftlock; its spots,
            // the glass door and the spare capsule: Wire). Too little MK for the ride in H5 starts it too (round 313).
            LostProp lost = gurney.AddComponent<LostProp>();
            lost.unlessFlag = TubeOut;
            lost.strandedIn = "H1,H2,H2b,H3,H3b,H4,H5,HT";
            lost.cutscene = SoftlockCutscene();
            EditorUtility.SetDirty(lost);
            HoldSoftlock softlock = gurney.AddComponent<HoldSoftlock>();
            softlock.cutscene = lost.cutscene;
            softlock.room = "H5";
            softlock.openFlag = AirlockOpen;
            softlock.unlessFlag = TubeOut;
            softlock.rideMk = ride.cost; // round 313: the cost of the ride
            EditorUtility.SetDirty(softlock);

        }

        /// <summary>A lock target that does not lift and is not a prop (the box wall of G17): the powers reach it, the auto-lock may pick it.</summary>
        private static void Target(GameObject obj)
        {
            obj.isStatic = false;
            LockOnTargetable target = MenuLoopSetup.EnsureComponent<LockOnTargetable>(obj);
            var so = new SerializedObject(target);
            so.FindProperty("fallbackHeight").floatValue = 0f;
            so.FindProperty("isProp").boolValue = false;
            so.FindProperty("heavy").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ── H5, the airlock ───────────────────────────────────────────

        public const string SoftlockHerSpot = "Softlock_Her_Spot", SoftlockGurneySpot = "Softlock_Gurney_Spot", SoftlockCheckpoint = "Checkpoint_H5_Airlock";

        /// <summary>
        /// The softlock spots on the axis of the glass door (z 35.5, the middle of the 2.1 m tube mouth): the gurney end on to the door,
        /// she behind it. The lift turns a long box toward the line from her to it (TelekinesisLift.AlignLong): with her beside the gurney
        /// (the old spots, she at z 35.15 and the gurney at z 36.45) it turned 45 degrees on the way to the door and its corner caught the
        /// end of the north wall of the tube (T84, 2026-12-13). The places of round 736.
        /// </summary>
        public static readonly Vector3 SoftlockHerAt = new Vector3(7.2f, 0f, 35.5f), SoftlockGurneyAt = new Vector3(5.4f, 0f, 35.5f);
        public const string SpareCapsule = "Capsule_H5_Orzabal";

        /// <summary>The floor sign at the gap, its two lines (DEMO_PLAN §7, CANON round 314).</summary>
        public static string[] GapSignWords() =>
            DemoPlan.Sign("H5, on the floor", "CAUTION: 100ft DROP\nPLEASE WAIT UNTIL TUNNEL IS FULLY EXTENDED AND LOCKED BEFORE PROCEEDING").Split('\n');

        /// <summary>The small second line of a sign (RoomKit.Sign makes one line): the big words go to the upper part, these under them.</summary>
        private static void SmallLine(GameObject sign, string words)
        {
            if (string.IsNullOrEmpty(words)) return;
            Transform w = sign.transform.Find("Words");
            TMPro.TextMeshPro big = w != null ? w.GetComponent<TMPro.TextMeshPro>() : null;
            if (big == null) return;
            Vector2 box = big.rectTransform.sizeDelta;
            // The big line in the upper 62 %, the small one in the lower 40 %, 8 % in from each side (as the greybox canvas had it).
            big.rectTransform.sizeDelta = new Vector2(box.x, box.y * 0.62f);
            big.transform.localPosition += new Vector3(0f, box.y * 0.19f, 0f);
            SignText.Fit(big, sign.GetComponent<GlorifiedBody.Rooms.SignWords>().codeFontSize / 400f);
            TMPro.TextMeshPro small = SignText.Make(sign, "Words_Small", words, new Vector2(box.x * 0.84f, box.y * 0.4f), SignText.Face.RobotoCondensed, big.color, false, false, 20f / 400f);
            small.transform.localPosition = big.transform.localPosition + new Vector3(0f, -box.y * 0.19f - box.y * 0.3f, 0f);
            GlorifiedBody.Rooms.SignWords info = sign.GetComponent<GlorifiedBody.Rooms.SignWords>();
            info.words = info.words + "\n" + words;
        }

        /// <summary>
        /// The airlock (beats 5 and 5c): the outer door opens on the gap (the gurney comes from the theater since 2026-11-15);
        /// the red lamps of the lockdown; a spare ORZABAL capsule (PROPOSED: so the ride cannot be lost to a spent bar);
        /// the voice when she stands here with the card (KNIGHT, round 123): the urge and cutscene 02b with the feed
        /// locked, the other line with the feed unlocked. Once.
        /// </summary>
        private static void H5(DemoRoom r)
        {
            // The edge of the gap (Bruno, 2026-11-15: the camera close to the gap, "to signal really clearly"): a warning on the
            // floor at the doorway, and a camera high over the edge that looks down into the dark. The floor sign (CANON, round 314; the
            // look: reference/act1_raven/hold_floor_sign_100ft_drop.png): the big line, and under it the small one. The "100ft" is not
            // literal: the gap stays 12 m (round 316).
            GameObject warning = r.Box(r.Props, "Gap_Warning", new Vector3(TubeX1 + 0.45f, 0.012f, DoorZ), new Vector3(0.7f, 0.01f, TubeWidth - 0.2f), DemoRoom.Colour("warning_yellow", new Color(0.9f, 0.75f, 0.1f)));
            NoCollider(warning);
            string[] gapWords = GapSignWords();
            GameObject sign = r.Sign("Sign_Gap", gapWords[0], new Vector3(TubeX1 + 0.45f, 0.03f, DoorZ), Vector3.back, new Vector2(2.0f, 0.62f), 44);
            SmallLine(sign, gapWords.Length > 1 ? gapWords[1] : "");
            sign.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.left); // flat on the floor, the words read from the airlock
            // The softlock restore (DEMO_PLAN §10.6 item 2; Wire gives the spots to the gurney's HoldSoftlock): she stands in the airlock
            // facing the glass door, the gurney in front of her at the edge of the gap (cutscene 02c, S9): SoftlockHerAt.
            GameObject herSpot = MenuLoopSetup.EnsureChild(r.Story, SoftlockHerSpot);
            herSpot.transform.SetPositionAndRotation(SoftlockHerAt, Quaternion.Euler(0f, 270f, 0f));
            GameObject gurneySpot = MenuLoopSetup.EnsureChild(r.Story, SoftlockGurneySpot);
            gurneySpot.transform.SetPositionAndRotation(SoftlockGurneyAt, Quaternion.Euler(0f, 90f, 0f));
            // The softlock checkpoint (CANON, round 307: in H5; PROPOSED: it saves when the card opens the glass door). A checkpoint box
            // over the floor at the door, shown by the door's flag: she stands in it as the door opens, so it saves at once. It writes
            // only the checkpoint slot (round 317, SaveSystem.SaveCheckpoint). A load starts her at her restore spot.
            GameObject atDoor = MenuLoopSetup.EnsureChild(r.Story, "Gate_Checkpoint_Airlock");
            FlagGate doorGate = MenuLoopSetup.EnsureComponent<FlagGate>(atDoor);
            doorGate.flag = AirlockOpen;
            doorGate.showWhenRaised = true;
            SaveAssets.Checkpoint(SoftlockCheckpoint, herSpot.transform.position, 270f, new Vector3(3.6f, 2.5f, 4.8f)).transform.SetParent(atDoor.transform, true);
            // The crossing in three shots (Bruno, 2026-11-16, after a film he showed: "after it being unlocked there's an extreme closeup
            // of the 'careful with drop' notice. this will be both dramatic and help the player align the gurney with her feet before she
            // steps on it; then a side angle and front-facing towards the destination. side angle needed to avoid violating 180 rule").
            // 1. The close-up: from over her shoulder, down on the notice on the floor, the edge and the dark beyond. Its zone is the floor
            //    in front of the glass door, and it shows only once the card opened that door (AirlockOpen). It looks west.
            r.ExtraCamera("drop", new Vector3(5.6f, 2.6f, DoorZ), new Vector3(4.1f, 0f, DoorZ), 64f, new Vector3(4.7f, 1.5f, DoorZ), new Vector3(1.4f, 3f, TubeWidth), AirlockOpen);
            // 2 and 3: DemoHold.HT (the side shot over the first half of the tube, the front shot from the landing over the second).

            // The card door is here, on her side of the gap (Bruno, 2026-11-16: "a glass lock on the player's end to avoid the player
            // floating and smacking onto the lock. they'll see the locked glass door right away"): a glass leaf in the doorway to the
            // tube, the sign, and the card reader beside it. A scan of the reader shows the card on the nurse of the H4 booth, as a scan
            // of her does (CardScanned: "the player has two chances to use the scan ability"; round 633). The glass is on Ignore Raycast, as the
            // booth's panes: the gap camera, the room cull and her powers see through it, her body and the gurney do not pass.
            GameObject airlock = r.LockedLeaf(r.DoorTo("HT"), DemoItems.SecurityCard().itemId, "the security card");
            LockedDoor airlockLock = airlock.GetComponent<LockedDoor>();
            airlockLock.openedFlag = AirlockOpen;
            EditorUtility.SetDirty(airlockLock);
            Transform glassLeaf = airlock.transform.Find("Leaf");
            glassLeaf.GetComponent<Renderer>().sharedMaterial = DemoRoom.Glass("airlock_glass", new Color(0.7f, 0.8f, 0.86f), 0.35f);
            glassLeaf.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glassLeaf.gameObject.layer = 2;
            GlorifiedBody.Editor.Destruction.GlassPanes.HoldGlass(glassLeaf.gameObject); // round 492: on the window helper (Invincible: the card opens it)
            r.Sign("Sign_Card_Door", CardDoorSign, // round 591 (was SECURITY CARD REQUIRED.); the card keeps its name, THE SECURITY CARD
                 new Vector3(TubeX1 + 0.17f, 1.85f, TubeZ0 - 0.75f), Vector3.right, new Vector2(1.1f, 0.24f), 30);
            // The other side of the outer door (DEMO_PLAN §7, "H5, by the outer door of the airlock"; built for T59, round 348: it had no code).
            r.Sign("Sign_Tube_Warning", DemoPlan.Sign("H5, by the outer door of the airlock", "TUBE CONTROL IS ON THE LANDING. DO NOT ATTEMPT TO EXTEND FROM THIS SIDE."),
                 new Vector3(TubeX1 + 0.17f, 2.3f, TubeZ1 + 0.62f), Vector3.right, new Vector2(1.0f, 0.42f), 30); // T59 phase 4, fault 1: over Sign_Sealed, clear of the tube collar
            GameObject reader = r.Box(r.Props, "Card_Reader_Airlock", new Vector3(TubeX1 + 0.17f, 1.2f, TubeZ0 - 0.75f), new Vector3(0.04f, 0.18f, 0.12f), DemoRoom.Colour("reader", Color.white));
            reader.isStatic = false;
            // Bruno, 2026-12-04: "have card reader accept card" (she had to stand in the doorway to get the prompt): the key reaches the
            // door at its reader, and the reader beats the gurney by the door. Its colour: red until the card opens the door, then green.
            airlockLock.point = reader.transform;
            airlockLock.range = GlorifiedBody.Editor.Act1.Act1HoldFixes.ReaderRange;
            airlockLock.priority = GlorifiedBody.Editor.Act1.Act1HoldFixes.ReaderPriority;
            airlockLock.reader = reader.GetComponent<Renderer>();
            EditorUtility.SetDirty(airlockLock);
            r.Scan("Scan_C11", reader.transform.position + Vector3.right * 0.05f, "c11_card_reader", C11Caption(), CardScanned);

            r.Capsule(SpareCapsule, DrugType.NalconLift, new Vector3(8.4f, 0.15f, 37.4f));
            GameObject red = MenuLoopSetup.EnsureChild(r.Story, "Gate_Lockdown");
            FlagGate gate = MenuLoopSetup.EnsureComponent<FlagGate>(red);
            gate.flag = Lockdown;
            gate.showWhenRaised = true;
            Visual(r, red, "Lockdown_Lamp", new Vector3(4.2f, 2.75f, DoorZ), new Vector3(0.1f, 0.15f, 2.6f), new Color(1f, 0.08f, 0.05f), "alarm_red");
            var glow = new GameObject("Lockdown_Light");
            glow.transform.SetParent(red.transform, false);
            glow.transform.position = new Vector3(5.2f, 2.4f, DoorZ);
            Light light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.15f, 0.1f);
            light.range = 6f;
            light.intensity = 1.5f;

            // The voice (§10.6, H1_the_hold.md): the first step into the airlock with the card. Two sequences, one plays.
            string card = DemoItems.SecurityCard().itemId;
            var urge = new List<ScriptStep> { ScriptStep.WaitItem(card), ScriptStep.WaitRoom("H5"), ScriptStep.StopIfFlag(Feeding.UnlockFlag), ScriptStep.Raise(VoiceHeard), ScriptStep.LockHer() };
            urge.AddRange(DemoScripts.Steps(DemoItems.HoldLines, "The voice", "The script, the urge", "h5_urge"));
            urge.Add(ScriptStep.Feast(DemoScripts.Fmv("cutscenes/02b_the_chart.md", "02b_the_chart", "cs02b")));
            urge.Add(ScriptStep.FreeHer());
            r.Beat("H5_Voice_Urge", VoiceUrge, Vector3.zero, Vector3.zero, urge.ToArray());
            var fed = new List<ScriptStep> { ScriptStep.WaitItem(card), ScriptStep.WaitRoom("H5"), ScriptStep.StopUnlessFlag(Feeding.UnlockFlag), ScriptStep.StopIfFlag(VoiceHeard), ScriptStep.Raise(VoiceHeard) };
            fed.AddRange(DemoScripts.Steps(DemoItems.HoldLines, "The voice", "The script, the other line", "h5_fed"));
            r.Beat("H5_Voice_Fed", VoiceFed, Vector3.zero, Vector3.zero, fed.ToArray());
        }

        // ── HT, the tube over the gap ─────────────────────────────────

        /// <summary>
        /// The gap between the airlock and the landing: the tube is pulled back, so the floor of this room shows only when
        /// EXTEND brings the tube out (a FlagGate). The side walls stay as invisible rails. A fall into the dark puts her
        /// back in the airlock (PitReturn). The NavMesh leaves the tube out: no enemy follows her across.
        /// </summary>
        private static void HT(DemoRoom r)
        {
            GameObject tube = MenuLoopSetup.EnsureChild(r.Story, "Gate_Tube");
            FlagGate gate = MenuLoopSetup.EnsureComponent<FlagGate>(tube);
            gate.flag = TubeOut;
            gate.showWhenRaised = true;
            Transform floor = r.Room.transform.Find("Floor");
            if (floor != null)
            {
                floor.name = "Tube_Floor";
                floor.SetParent(tube.transform, true);
                MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(floor.gameObject).ignoreFromBuild = true;
                floor.GetComponent<Renderer>().sharedMaterial = DemoRoom.Colour("tube_floor", new Color(0.55f, 0.62f, 0.66f));
            }
            for (float x = TubeX0 + 0.3f; x < TubeX1; x += 0.6f)
                Visual(r, tube, "Rib_" + x.ToString("0.0"), new Vector3(x, 1.5f, TubeZ1 - 0.05f), new Vector3(0.06f, 3f, 0.06f), new Color(0.7f, 0.82f, 0.88f), "tube_rib");
            MenuLoopSetup.EnsureComponent<GlorifiedBody.Rooms.Room>(r.Root).open = true; // the rails are no walls: the tube's cameras see the hall
            foreach (Transform child in r.Room.transform)
            {
                if (!child.name.StartsWith("Wall_N") && !child.name.StartsWith("Wall_S")) continue;
                Object.DestroyImmediate(child.GetComponent<Renderer>()); // a rail she cannot see: she rides straight across
                child.gameObject.layer = 2; // Ignore Raycast (2026-11-16): the side shot sees through it; the ride's own check (Rideable) still meets it
            }
            // The side shot (yaw 0: from the south, at her height): the first part of the crossing, between the close-up (it looks west)
            // and the front shot (it looks east), so no cut flips her direction. Out in the dark of the hall, past the invisible rail.
            r.ExtraCamera("side", new Vector3(0.75f, 1.9f, 31.2f), new Vector3(0.75f, 1.0f, DoorZ), 60f, new Vector3(0.75f, 1.5f, DoorZ), new Vector3(6.5f, 3f, TubeWidth));
            // The front shot of the rest of the crossing: a camera of the landing (DemoHold.H6), where it stands.
            var pitObj = new GameObject("Pit_Return");
            pitObj.transform.SetParent(r.Story.transform, false);
            pitObj.transform.position = new Vector3((TubeX0 + TubeX1) * 0.5f, -1.1f, DoorZ);
            PitReturn pit = pitObj.AddComponent<PitReturn>();
            pit.size = new Vector2(TubeX1 - TubeX0 + 0.2f, TubeWidth);
            pit.floorAbove = 1.1f;
            pit.guide = 0f;
            var back = new GameObject("Pit_Back");
            back.transform.SetParent(pitObj.transform, false);
            back.transform.position = new Vector3(8.2f, 0f, 34.0f);
            pit.back = back.transform;
            EditorUtility.SetDirty(pit);
        }

        // ── H6, the landing ───────────────────────────────────────────

        private static void H6(DemoRoom r)
        {
            // The front shot of the crossing (yaw 90: from the landing, through its doorway, at her as she comes; Bruno, 2026-11-16):
            // the camera stands here, its zone is the far half of the tube (x -8 to -2.5). The side shot covers the near half (HT).
            r.ExtraCamera("front", new Vector3(-10.0f, 2.3f, DoorZ), new Vector3(-3.0f, 1.0f, DoorZ), 55f, new Vector3(-5.25f, 1.5f, DoorZ), new Vector3(5.5f, 3f, TubeWidth));
            r.Prop("Tube_Collar", new Vector3(LandingX1 - 0.35f, 0f, 37f - 0.2f), new Vector3(0.4f, 3f, 0.3f), 0.5f);
            // The tube's control console (Bruno, 2026-11-15: "a button on a computer on the other side"): the way back to the Hold.
            r.Prop("Tube_Console", new Vector3(LandingX1 - 0.325f, 0f, 33.6f), new Vector3(0.35f, 1.0f, 0.9f), 0.2f); // the button on its top; she reaches it from 0.4 m (HoldTests)
            r.Sign("Sign_Tube_Control", "TUBE CONTROL", new Vector3(LandingX1 - 0.17f, 1.75f, 33.6f), Vector3.left, new Vector2(0.9f, 0.22f), 30);
            r.Switch("Extend_Button", new Vector3(LandingX1 - 0.35f, 1.2f, 33.6f), TubeOut, "Extend the tube?", "extend the tube", "");
            // A checkpoint right after EXTEND (Bruno, 2026-11-16: "needs a checkpoint right after extending the tube"): a checkpoint box
            // at the console, shown by the tube's flag. She stands in it as she presses the button, so it saves at once.
            GameObject afterExtend = MenuLoopSetup.EnsureChild(r.Story, "Gate_Checkpoint_Extend");
            FlagGate extendGate = MenuLoopSetup.EnsureComponent<FlagGate>(afterExtend);
            extendGate.flag = TubeOut;
            extendGate.showWhenRaised = true;
            SaveAssets.Checkpoint("Checkpoint_H6_Extend", new Vector3(LandingX1 - 1.2f, 0f, 33.9f), 90f, new Vector3(2.4f, 2.5f, 2.6f)).transform.SetParent(afterExtend.transform, true);
            // The card door and the scan C11 of its reader were here until 2026-11-16: they are in the airlock H5 now, on her side of the
            // gap (DemoHold.H5). The way from the landing to the gallery H7 is open.
        }

        // ── H7, the gallery ───────────────────────────────────────────

        /// <summary>The arena (beat 5d): the three armed scientists of W2 (round 118) and a guard with a shield, crates to throw.</summary>
        private static void H7(DemoRoom r)
        {
            GameObject arena = MenuLoopSetup.EnsureChild(r.Figures, "Group_Arena");
            r.Figure("Scientist_A", "labworker_pistol", new Vector3(9.5f, 0f, 26.4f), 270f, parent: arena);
            r.Figure("Scientist_B", "labworker_knife", new Vector3(6.0f, 0f, 24.4f), 270f, parent: arena);
            r.Figure("Scientist_C", "labworker_knife", new Vector3(6.5f, 0f, 27.8f), 270f, parent: arena);
            r.Figure("Guard_H7", "guard_shield", new Vector3(11.5f, 0f, 25.0f), 270f, parent: arena);
            PropAssets.Crate("Crate_H7_A", new Vector3(-0.5f, 0f, 26.6f), 10f, 0.5f);
            PropAssets.Crate("Crate_H7_B", new Vector3(2.5f, 0f, 24.0f), 40f, 0.5f);
            PropAssets.Crate("Crate_H7_C", new Vector3(4.0f, 0f, 28.2f), 0f, 0.5f);
            Visual(r, r.Props, "Control_Window", new Vector3(4f, 1.8f, 28.84f), new Vector3(16f, 1.1f, 0.02f), new Color(0.05f, 0.06f, 0.09f), "hall_window");
            r.Prop("Console_Row", new Vector3(4f, 0f, 28.5f), new Vector3(10f, 0.85f, 0.5f), 0.25f);
        }

        // ── H8, the save room ─────────────────────────────────────────

        private static void H8(DemoRoom r)
        {
            SaveAssets.SavePoint("Save_H8", new Vector3(6.4f, 0f, 21f), 270f).transform.SetParent(r.Props.transform, true);
            r.Prop("Cot", new Vector3(1.9f, 0f, 21.2f), new Vector3(0.8f, 0.45f, 1.9f), 0.5f);
            r.Prop("Sink", new Vector3(2.0f, 0f, 19.4f), new Vector3(0.5f, 0.85f, 0.4f), 0.55f);
            r.Capsule("Capsule_H8_Warspite", DrugType.Nalcon, new Vector3(5.2f, 0.15f, 22.4f));
            r.Capsule("Capsule_H8_Erebus", DrugType.NalconFire, new Vector3(5.6f, 0.15f, 22.4f));
            r.Capsule("Capsule_H8_Orzabal", DrugType.NalconLift, new Vector3(6.0f, 0.15f, 22.4f));
        }

        // ── H9, the office of Dr. Colton ──────────────────────────────

        /// <summary>
        /// The office (beat 5e): the hidden door from the save room has a push bar on the Hold side only (a lever on the
        /// H8 face); when she is in the office it shuts behind her and jams (OfficeShut): a wall again. The printer holds
        /// Stevens' sheet L1. The desk: the plan of his trip, a photo face down.
        /// </summary>
        private static void H9(DemoRoom r)
        {
            r.Prop("Desk", new Vector3(4f, 0f, 16.6f), new Vector3(2.0f, 0.75f, 0.9f), 0.12f);
            r.Prop("Trip_Plan", new Vector3(3.6f, 0.75f, 16.6f), new Vector3(0.3f, 0.01f, 0.22f), 0.85f);
            r.Prop("Photo_Face_Down", new Vector3(4.6f, 0.75f, 16.8f), new Vector3(0.15f, 0.02f, 0.2f), 0.2f);
            r.Prop("Printer", new Vector3(6.4f, 0f, 18.4f), new Vector3(0.5f, 0.9f, 0.4f), 0.35f);
            r.Item("L1_Printout", DemoItems.Plan(), new Vector3(6.4f, 0.95f, 18.4f), new Vector3(0.24f, 0.02f, 0.32f));
            // Round 379 (Bruno: "slightly changing the room itself to make it more readable"): 1.2 m high (it was 2.6): the tall panel by the
            // door to H8 filled the frame of the camera that shows that door.
            r.Prop("Lacquer_Panel", new Vector3(2.2f, 0f, 18.8f), new Vector3(1.6f, 1.2f, 0.1f), 0.05f);
            r.Beat("H9_Shut", "demo_h9_shut", Vector3.zero, Vector3.zero, ScriptStep.Wait(1.2f), ScriptStep.Raise(OfficeShut));
        }

        // ── After all rooms ───────────────────────────────────────────

        /// <summary>
        /// The wiring across rooms (after every room is built): the guards of H3 open the doors of the stores and of H2 when
        /// the first scientist is dead and the second had time to run and cower (round 118: "when he cowers, the guards of
        /// H3 open the door and come for her"), the theater's door opens on its release, and the black hall around the box.
        /// </summary>
        /// <param name="hall">False in the real level (Act1World): it builds the hall at the stretched size of the box.</param>
        public static void Wire(Dictionary<string, DemoRoom> rooms, bool hall = true)
        {
            foreach (FireDoor door in rooms["H2"].Root.transform.parent.GetComponentsInChildren<FireDoor>(true))
            {
                string flag = Joins(door.name, "H2b", "H3") ? GuardsOpen        // the guards' way in
                    : Joins(door.name, "H2", "H2b") ? RunnerOut + "," + GuardsOpen // the runner's way out, then the guards'
                    : Joins(door.name, "H3b", "H4") ? TheaterRelease : null;
                if (flag == null) continue;
                door.openFlag = flag;
                EditorUtility.SetDirty(door);
            }
            // The softlock restore (rounds 303, 307 and 314; DEMO_PLAN §10.6 item 2): not the frame of H1 (round 297) any more, but the
            // airlock H5: she at her spot, the gurney by her at the edge of the gap, the glass door kept open, the spare capsule counted.
            if (rooms.TryGetValue("H5", out DemoRoom h5r))
                foreach (DemoRoom roomR in rooms.Values) foreach (HoldSoftlock softR in roomR.Root.GetComponentsInChildren<HoldSoftlock>(true))
                {
                    softR.herSpot = h5r.Story.transform.Find(SoftlockHerSpot);
                    softR.gurneySpot = h5r.Story.transform.Find(SoftlockGurneySpot);
                    softR.door = h5r.Root.GetComponentsInChildren<LockedDoor>(true).FirstOrDefault(d => d.openedFlag == AirlockOpen);
                    softR.spareCapsule = h5r.Root.GetComponentsInChildren<ItemPickup>(true).FirstOrDefault(p => p.name == SpareCapsule);
                    LostProp lostR = softR.GetComponent<LostProp>();
                    if (lostR != null) { lostR.herSpot = softR.herSpot; EditorUtility.SetDirty(lostR); }
                    EditorUtility.SetDirty(softR);
                    if (softR.herSpot == null || softR.gurneySpot == null || softR.door == null || softR.spareCapsule == null)
                        Debug.LogWarning($"[DemoHold] the softlock of {softR.name} misses a part: her spot {softR.herSpot != null}, the gurney spot {softR.gurneySpot != null}, the door {softR.door != null}, the capsule {softR.spareCapsule != null}");
                }
            GameObject scientist = rooms["H2"].Figures.transform.Find("Group_Scientist").gameObject;
            GameObject guards = rooms["H3"].Figures.transform.Find("Group_Guards").gameObject;
            GameObject first = guards.transform.GetChild(0).gameObject;
            var come = new List<ScriptStep>
            {
                ScriptStep.WaitDead(scientist),
                ScriptStep.Wait(8f), // the runner's door opens, he runs into the stores, he cowers, the door shuts behind him
                ScriptStep.Raise(GuardsOpen),
                ScriptStep.Wait(0.8f),
                ScriptStep.Say(first, "h3_enter", Bark("h3_enter")),
                ScriptStep.Alert(guards),
            };
            rooms["H2"].Beat("H3_Guards_Come", GuardsDone, Vector3.zero, Vector3.zero, come.ToArray());
            if (hall) Hall(rooms["HT"]); // under the tube: drawn when the gap is in view
        }

        /// <summary>The fire door between the two rooms, by its name (FireDoor_A_B, either order).</summary>
        private static bool Joins(string name, string a, string b) => name == $"FireDoor_{a}_{b}" || name == $"FireDoor_{b}_{a}";

        /// <summary>The black hall of the Hold (§5.0): no window, about 12 m high, the box hangs in it. Visual only.</summary>
        private static void Hall(DemoRoom r)
        {
            GameObject hall = MenuLoopSetup.EnsureChild(r.Root, "[Hall]");
            Color black = new Color(0.02f, 0.02f, 0.025f);
            const float x0 = LandingX0 - 0.3f, x1 = 32.3f, z0 = 29f, z1 = TheaterZ1 + 1f, y0 = -9f, y1 = 9f;
            Visual(r, hall, "Hall_Pit", new Vector3((x0 + x1) * 0.5f, y0, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.2f, z1 - z0), black, "hall_black");
            Visual(r, hall, "Hall_North", new Vector3((x0 + x1) * 0.5f, 0f, z1), new Vector3(x1 - x0, y1 - y0, 0.2f), black, "hall_black");
            Visual(r, hall, "Hall_East", new Vector3(x1, 0f, (z0 + z1) * 0.5f), new Vector3(0.2f, y1 - y0, z1 - z0), black, "hall_black");
            Visual(r, hall, "Hall_South", new Vector3((-2f + x1) * 0.5f, 0f, 29.3f), new Vector3(x1 + 2f, y1 - y0, 0.2f), black, "hall_black");
            Visual(r, hall, "Hall_Top", new Vector3((x0 + x1) * 0.5f, y1, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.2f, z1 - z0), black, "hall_black");
            Visual(r, hall, "Hall_West", new Vector3(x0, 0f, (z0 + z1) * 0.5f), new Vector3(0.2f, y1 - y0, z1 - z0), black, "hall_black");
            foreach (float x in new[] { 5f, 25f })
                foreach (float z in new[] { 33.2f, 48.8f })
                    Visual(r, hall, $"Cable_{x:0}_{z:0}", new Vector3(x, 6f, z), new Vector3(0.05f, 6f, 0.05f), new Color(0.4f, 0.4f, 0.42f), "hall_cable");
            foreach (Renderer rend in hall.GetComponentsInChildren<Renderer>()) rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ── The writer's barks ────────────────────────────────────────

        /// <summary>
        /// A scripted line of game/barks.csv by its old id (h2_runner_1 ...). Since round 135 the file has no ids: the id names an
        /// enemy, a situation and the place of the row in it (BarkBookSetup.Scripted). Missing: a PLACEHOLDER with the id.
        /// </summary>
        /// <summary>Round 591 (CANON): the vinyl on the glass card door of the airlock H5, and the button of the H4 booth with its plate.</summary>
        public const string CardDoorSign = "AIRLOCK. CARD ACCESS ONLY.", ReleaseQuestion = "Press the door release?", ReleasePlate = "THEATER DOOR RELEASE";
        public static readonly Vector2 ReleasePlateSize = new Vector2(0.5f, 0.1f);

        public static string Bark(string id)
        {
            switch (id)
            {
                case "h2_runner_1": return BarkBookSetup.Scripted("labworker", "h2: runner", 0, "PLACEHOLDER " + id);
                case "h2_runner_2": return BarkBookSetup.Scripted("labworker", "h2: runner", 1, "PLACEHOLDER " + id);
                // Round 633: the nurse of the booth says these now. Her rows (round 638, CANON: RFab takes A2 and B1) come first; the old
                // rows of the runner stand in only when barks.csv has no nurse row.
                case "h2_deny_card":
                case "h2_give_card": return BarkBookSetup.Scripted("nurse", id, 0, BarkBookSetup.Scripted("labworker", id, 0, "PLACEHOLDER " + id));
                case "h3_deny_card": return BarkBookSetup.Scripted("guard", "h3_deny_card", 0, "PLACEHOLDER " + id);
                case "h3_enter": return BarkBookSetup.Scripted("guard", "h3_enter", 0, "PLACEHOLDER " + id);
                case "h4_booth_1": return BarkBookSetup.Scripted("nurse", "h4: booth", 0, "PLACEHOLDER " + id);
                case "h4_booth_2": return BarkBookSetup.Scripted("nurse", "h4: booth", 1, "PLACEHOLDER " + id);
                case "h4_ask_card": return BarkBookSetup.Scripted("nurse", "h4_ask_card", 0, "PLACEHOLDER " + id);
                // Round 135 cut the squad leader's call with the old generic rows (old_generic_rows.md, row 124), but the README
                // of barks_v2 keeps it: a question for the writer. Until then the old line of rounds 124 and 125.
                case "armour_call": return BarkBookSetup.Scripted("soldier", "armour_call", 0, "We're at half! Send the heavy out! Send it now!");
                // The armour's first row; in play HeavyArrival takes a row of his own personality.
                case "armour_enter": return BarkBookSetup.Scripted("armour", "armour_enter", 0, "PLACEHOLDER " + id);
                default: return "PLACEHOLDER " + id;
            }
        }
    }
}
#endif
