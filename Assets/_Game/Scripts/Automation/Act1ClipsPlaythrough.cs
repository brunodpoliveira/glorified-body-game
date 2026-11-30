using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Map;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The devlog 7 clips in the real level, Act1.unity (2026-11-30, Bruno: "All five clips"). The bot name lists the parts in order:
    /// act1clips_map, act1clips_restraint_fire, act1clips_blast_ride, act1clips_gurney. Each part films one clip (tools/unity.sh record):
    ///   map       map_corner_walk: she walks the north corridor W2 with the corner map on.
    ///   restraint hold_restraint_presses: the twelve presses that free her in H1.
    ///   fire      hold_theater_exit_fire: locked in the Theater, fire on the nurse in the booth; the alarm releases the doors.
    ///   blast     hold_theater_exit_blast: locked in the Theater, two blasts break the booth's glass.
    ///   gurney    hold_theater_exit_gurney: locked in the Theater, she throws the gurney at the glass.
    ///   ride      hold_gap_ride: in the airlock she lifts the gurney, lowers it over the 12 m gap, steps on, and floats across.
    /// The bot drives the keys where the game reads them (Interact, Charge, the walk and turn keys) and calls the held thing's
    /// SteerBy as the mouse and the wheel do. Bot-only: no game code changes. Saves go to a temp folder.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class Act1ClipsPlaythrough : MonoBehaviour
    {
        [Serializable]
        private class Step
        {
            public string name;
            public bool ok;
            public string detail;
            public float t;
        }

        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad Pad;
            private void Update() => Pad?.Commit();
        }

        private const string Prefix = "act1clips";
        private const string World = "Act1";

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;
        private VirtualPad pad;
        private PadDriver padDriver;
        private GameObject lucy;
        private TankController tank;
        private PsychicPowers powers;
        private PsychicStats stats;
        private LockOnController lockOn;
        private Interactor hand;
        private bool free;

        public static bool IsRequested => !string.IsNullOrEmpty(BotArgs.Bot) && BotArgs.Bot.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

        private static string[] Parts => BotArgs.Bot.Substring(Prefix.Length).Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.ToLowerInvariant()).ToArray();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested) return;
            if (FindFirstObjectByType<Act1ClipsPlaythrough>() != null) return;
            var go = new GameObject("[Act1ClipsPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<Act1ClipsPlaythrough>();
        }

        private void Start()
        {
            startTime = Time.unscaledTime;
            StartCoroutine(Run());
            StartCoroutine(Watchdog());
        }

        private IEnumerator Watchdog()
        {
            float limit = BotArgs.TimeoutSeconds;
            while (!finished && Time.unscaledTime - startTime < limit) yield return null;
            if (!finished)
            {
                Record("timeout", false, $"bot did not finish in {limit:0}s");
                Finish();
            }
        }

        private void Record(string name, bool ok, string detail = "")
        {
            steps.Add(new Step { name = name, ok = ok, detail = detail, t = Time.unscaledTime - startTime });
            string line = $"[Act1Clips] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1f);
            string[] parts = Parts;
            Record("parts", parts.Length > 0, string.Join(",", parts));
            // The bot's saves (the airlock checkpoint) never touch the player's save folder.
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_act1clips");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            GameManager.Instance.LoadLevel(World);
            float t0 = Time.realtimeSinceStartup;
            while ((SceneManager.GetActiveScene().name != World || !GameManager.Instance.IsPlaying) && Time.realtimeSinceStartup - t0 < 120f) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            lucy = GameObject.FindGameObjectWithTag("Player");
            if (SceneManager.GetActiveScene().name != World || lucy == null)
            {
                Record("scene", false, $"scene={SceneManager.GetActiveScene().name} lucy={(lucy != null)}");
                Finish();
                yield break;
            }
            tank = lucy.GetComponent<TankController>();
            powers = lucy.GetComponent<PsychicPowers>();
            stats = lucy.GetComponent<PsychicStats>();
            lockOn = lucy.GetComponent<LockOnController>();
            hand = lucy.GetComponent<Interactor>();
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            Record("scene", true, $"loaded in {Time.realtimeSinceStartup - t0:0.0} s");

            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            padDriver = new GameObject("[Act1ClipsPad]").AddComponent<PadDriver>();
            DontDestroyOnLoad(padDriver.gameObject);
            padDriver.Pad = pad;

            // The wake: cutscene 01 skipped; she hangs in the frame.
            float tw = Time.realtimeSinceStartup;
            while (!CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - tw < 8f) yield return null;
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            while (CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - tw < 20f) yield return null;
            yield return new WaitForSecondsRealtime(1f);

            foreach (string part in parts)
            {
                switch (part)
                {
                    case "map": yield return MapWalk(); break;
                    case "restraint": yield return Restraint(); break;
                    case "fire": yield return TheaterExit("fire"); break;
                    case "blast": yield return TheaterExit("blast"); break;
                    case "gurney": yield return TheaterExit("gurney"); break;
                    case "ride": yield return GapRide(); break;
                    default: Record("part_" + part, false, "no such part"); break;
                }
                pad.ReleaseAll();
                yield return null;
            }
            Finish();
        }

        // ── The parts ─────────────────────────────────────────────────

        /// <summary>map_corner_walk: W2, the north corridor (24 x 3 m), east from the H9 end with the corner map on.</summary>
        private IEnumerator MapWalk()
        {
            yield return Freed();
            Room w2 = Room.Of("W2");
            if (w2 == null) { Record("map_walk", false, "no room W2"); yield break; }
            // No fight may close the map: the figures of the level stand down for this part (none stands in W2).
            int off = 0;
            foreach (SoldierBrain b in FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None)) { b.gameObject.SetActive(false); off++; }
            Vector4 r = w2.rect;
            Vector3 o = w2.transform.position;
            float midZ = o.z + (r.y + r.w) * 0.5f;
            Vector3 start = Floor(new Vector3(o.x + r.x + 1.4f, o.y, midZ));
            Vector3 goal = Floor(new Vector3(o.x + r.z - 1.6f, o.y, midZ));
            tank.Teleport(start, Quaternion.LookRotation(goal - start).eulerAngles.y);
            yield return BotClock.Wait(1.5f);
            Record("map_start", RoomTracker.CurrentId == "W2", $"room {RoomTracker.CurrentId}, at {lucy.transform.position}, goal {goal}, {off} figures off");

            PlayerHud hud = FindFirstObjectByType<PlayerHud>();
            MapScreen map = MapScreen.Instance;
            FrameRecorder.OverlayProvider = () =>
            {
                var list = new List<Canvas>();
                if (hud != null && hud.Canvas != null) list.Add(hud.Canvas);
                if (map != null && map.Canvas != null) list.Add(map.Canvas);
                return list;
            };
            DevlogClip.Room("map_corner_walk");
            yield return BotClock.Wait(1.0f);
            pad.Tap(InputManager.GameAction.Map);
            yield return BotClock.Wait(0.3f);
            if (map != null && !map.IsOpen) { Debug.Log("[Act1Clips] the Map key did not open the map: Open()"); map.Open(); }
            bool opened = map != null && map.IsOpen;
            yield return BotClock.Wait(1.2f);
            float walk0 = BotClock.Now;
            int closed = 0;
            yield return WalkTo(goal, 30f, () => { if (map != null && !map.IsOpen) closed++; });
            float walked = BotClock.Now - walk0;
            yield return BotClock.Wait(1.5f);
            yield return DevlogClip.End();
            FrameRecorder.OverlayProvider = null;
            Record("map_walk", opened && closed == 0 && BotSteering.PlanarDistance(lucy.transform.position, goal) < 1.2f,
                $"map open {opened}, closed frames {closed}, walk {walked:0.0} s, end {lucy.transform.position}, room {RoomTracker.CurrentId}, rooms on the map {map?.ShownRooms.Count}");
            map?.Close();
        }

        /// <summary>hold_restraint_presses: the twelve Interact presses, one every 0.7 s, through the H1 camera.</summary>
        private IEnumerator Restraint()
        {
            UprightRestraint frame = FindFirstObjectByType<UprightRestraint>();
            float t0 = BotClock.Now;
            while ((frame == null || !frame.Holding) && BotClock.Now - t0 < 10f) { frame = FindFirstObjectByType<UprightRestraint>(); yield return null; }
            if (frame == null || !frame.Holding) { Record("restraint", false, "she is not in the frame"); yield break; }
            yield return BotClock.Wait(0.5f);
            DevlogClip.Room("hold_restraint_presses");
            yield return BotClock.Wait(2f);
            int byKey = 0, byCall = 0;
            for (int i = 0; i < UprightRestraint.PressesNeeded && !frame.Broken; i++)
            {
                int before = frame.Presses;
                pad.Tap(InputManager.GameAction.Interact);
                yield return BotClock.Wait(0.15f);
                if (frame.Presses > before || frame.Broken) byKey++;
                else { frame.Confirm(hand); byCall++; }
                yield return BotClock.Wait(0.55f);
            }
            float tf = BotClock.Now;
            while (!StoryFlags.Has("demo_h1_wake") && BotClock.Now - tf < 3f) yield return null;
            yield return BotClock.Wait(3.5f);
            yield return DevlogClip.End();
            free = StoryFlags.Has("demo_h1_wake");
            Record("restraint", frame.Broken && free && !tank.MovementLocked,
                $"{frame.Presses} presses ({byKey} by the key, {byCall} by a call), broken {frame.Broken}, room {RoomTracker.CurrentId}");
        }

        /// <summary>One of the three ways out of the locked Theater, filmed by the fixed camera that sees her and the booth.</summary>
        private IEnumerator TheaterExit(string way)
        {
            yield return Freed();
            FireDoor theaterDoor = FindObjectsByType<FireDoor>(FindObjectsSortMode.None).FirstOrDefault(d => d.name == "FireDoor_H3b_H4" || d.name == "FireDoor_H4_H3b");
            GlassDoor glass = FindFirstObjectByType<GlassDoor>();
            GameObject nurseGo = GameObject.Find("Nurse_Booth");
            GameObject gurney = GameObject.Find("Steel_Gurney");
            if (theaterDoor == null || glass == null || nurseGo == null || gurney == null)
            {
                Record("theater_" + way, false, $"door {theaterDoor != null} glass {glass != null} nurse {nurseGo != null} gurney {gurney != null}");
                yield break;
            }
            // Into the Theater past the lock line: the door shuts and jams behind her (HoldTests.LockedInTheTheater).
            Vector3 stand = way == "gurney" ? new Vector3(14.4f, 0f, 43.6f) : new Vector3(11f, 0f, 43.9f);
            float yaw = way == "gurney" ? 270f : 0f;
            tank.Teleport(new Vector3(11f, 0f, 43.9f), 0f);
            float t0 = BotClock.Now;
            while (theaterDoor.Current != FireDoor.State.Jammed && BotClock.Now - t0 < 5f) yield return null;
            if (way == "gurney") tank.Teleport(stand, yaw);
            yield return BotClock.Wait(1.5f);
            bool locked = theaterDoor.Current == FireDoor.State.Jammed;
            LockOnTargetable nurse = nurseGo.GetComponentInChildren<LockOnTargetable>();
            Vector3 her = lucy.transform.position + Vector3.up * 1.2f;
            Vector3 booth = glass.leaf != null ? glass.leaf.position : glass.transform.position;
            // Her point counts three times: the camera must show who fires (the first fire take showed the nurse alone).
            var points = new List<Vector3> { her, her + Vector3.up * 0.4f, her - Vector3.up * 0.6f, booth + Vector3.up * 0.2f, nurseGo.transform.position + Vector3.up * 1.2f };
            if (way == "gurney") points.Add(gurney.transform.position + Vector3.up * 0.6f);
            Film("hold_theater_exit_" + way, points);
            yield return BotClock.Wait(1.5f);
            string detail;
            bool ok;
            if (way == "fire")
            {
                FireAlarm alarm = FindFirstObjectByType<FireAlarm>();
                yield return ChargeAt(PowerKind.Fire, nurse, () => StoryFlags.Has("hold_h4_alarm") || (alarm != null && alarm.Ringing), 5f);
                float ta = BotClock.Now;
                while (theaterDoor.Current != FireDoor.State.Open && BotClock.Now - ta < 4f) yield return null;
                yield return BotClock.Wait(3.5f);
                ok = StoryFlags.Has("hold_h4_alarm") && glass.IsOpen && theaterDoor.Current == FireDoor.State.Open;
                detail = $"alarm {StoryFlags.Has("hold_h4_alarm")}, booth open {glass.IsOpen}, theater door {theaterDoor.Current}, {powers.LastResult}";
            }
            else if (way == "blast")
            {
                // The glass is a prop: the lock drops it and a blast never aims at a prop (PsychicPowers.Release). The player locks the
                // nurse behind it, and the blast meets the glass on its way. If the glass does not count it, the bot fires at the
                // glass as HoldTests does (FireAt).
                LockOnTargetable target = glass.GetComponent<LockOnTargetable>();
                yield return ChargeAt(PowerKind.Blast, nurse, () => glass.Blasts >= 1 || glass.IsBroken, 4f, target);
                int first = glass.Blasts;
                yield return BotClock.Wait(1.2f);
                yield return ChargeAt(PowerKind.Blast, nurse, () => glass.IsBroken, 4f, target);
                yield return BotClock.Wait(3f);
                ok = glass.IsBroken;
                detail = $"blasts {first} then {glass.Blasts}, broken {glass.IsBroken}, {powers.LastResult}";
            }
            else
            {
                powers.Select(PowerKind.Telekinesis);
                stats.FillMk(PowerKind.Telekinesis);
                stats.AddShort(-PsychicStats.MaxShort);
                lockOn.SetTarget(gurney.GetComponent<LockOnTargetable>());
                yield return BotClock.Wait(0.4f);
                pad.Tap(InputManager.GameAction.Charge);
                float tl = BotClock.Now;
                while (powers.HeldLift == null && BotClock.Now - tl < 2f) yield return null;
                bool lifted = powers.HeldLift != null;
                yield return BotClock.Wait(1.5f);
                bool thrown = lifted && powers.HeldLift != null && powers.HeldLift.Launch(glass.leaf.position, null);
                float tb = BotClock.Now;
                while (!glass.IsBroken && BotClock.Now - tb < 4f) yield return null;
                yield return BotClock.Wait(3f);
                ok = lifted && thrown && glass.IsBroken;
                detail = $"lifted {lifted}, thrown {thrown}, broken {glass.IsBroken}, gurney at {gurney.transform.position}";
            }
            yield return EndFilm();
            Record("theater_" + way, locked && ok, $"locked {locked}; {detail}");
        }

        /// <summary>hold_gap_ride: the ride over the 12 m gap as it is today (plain physics, 2026-11-16): she lifts the gurney, the mouse
        /// takes it over the gap, the wheel lowers it level with the floor, she walks onto it, the mouse floats it across, she walks off.</summary>
        private IEnumerator GapRide()
        {
            yield return Freed();
            GameObject gurney = GameObject.Find("Steel_Gurney");
            PitReturn pit = FindObjectsByType<PitReturn>(FindObjectsSortMode.None).FirstOrDefault(p => p.name == "Pit_Return");
            LockedDoor airlock = FindObjectsByType<LockedDoor>(FindObjectsSortMode.None).FirstOrDefault(d => d.GetComponentInParent<Room>() != null && d.GetComponentInParent<Room>().id == "H5");
            Transform herSpot = GameObject.Find("Softlock_Her_Spot")?.transform, gurneySpot = GameObject.Find("Softlock_Gurney_Spot")?.transform;
            if (gurney == null || pit == null || airlock == null)
            {
                Record("ride", false, $"gurney {gurney != null} pit {pit != null} airlock door {airlock != null}");
                yield break;
            }
            // Off camera: the guards of the Hold lie dead by now, the voice has spoken, the card opened the glass door.
            foreach (SoldierBrain b in FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None)) b.gameObject.SetActive(false);
            foreach (string flag in new[] { "demo_h5_voice_urge", "demo_h5_voice_fed", "hold_airlock_open" }) StoryFlags.Raise(flag);
            airlock.Open(true);
            Vector3 gStart = gurneySpot != null ? gurneySpot.position : new Vector3(5.85f, 0f, 36.45f);
            Quaternion gTurn = gurneySpot != null ? gurneySpot.rotation : Quaternion.Euler(0f, 270f, 0f);
            Rigidbody body = gurney.GetComponent<Rigidbody>();
            if (body != null) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; body.position = gStart; body.rotation = gTurn; }
            gurney.transform.SetPositionAndRotation(gStart, gTurn);
            Vector3 pc = pit.transform.position;
            float east = pc.x + pit.size.x * 0.5f, west = pc.x - pit.size.x * 0.5f, lane = pc.z;
            // She stands on the gap's centre line, east of the gurney's spot, facing the gap (take 1: from her own spot off the
            // line, the gurney turned across the tube's round door and caught on it).
            Vector3 hStart = Floor(new Vector3(gStart.x + 1.7f, 0f, lane));
            tank.Teleport(new Vector3(hStart.x, 0f, hStart.z), 270f);
            Physics.SyncTransforms();
            Collider deck = gurney.GetComponent<Collider>();
            yield return BotClock.Wait(2f);
            Record("ride_setup", RoomTracker.CurrentId == "H5", $"room {RoomTracker.CurrentId}, her {lucy.transform.position}, gurney {gurney.transform.position} {gurney.transform.eulerAngles.y:0} bounds {deck?.bounds.size}, the gap x {west:0.0} to {east:0.0} at z {lane:0.0} (size {pit.size}), pit rot {pit.transform.eulerAngles.y:0}");

            DevlogClip.Room("hold_gap_ride");
            yield return BotClock.Wait(1.2f);
            // 1. The left press lifts it (mk_orzabal, no charge).
            powers.Select(PowerKind.Telekinesis);
            stats.FillMk(PowerKind.Telekinesis);
            stats.AddShort(-PsychicStats.MaxShort);
            lockOn.SetTarget(gurney.GetComponent<LockOnTargetable>());
            yield return BotClock.Wait(0.4f);
            pad.Tap(InputManager.GameAction.Charge);
            float t0 = BotClock.Now;
            while (powers.HeldLift == null && BotClock.Now - t0 < 2f) yield return null;
            TelekinesisLift lift = powers.HeldLift;
            if (lift == null) { yield return DevlogClip.End(); Record("ride", false, $"no lift: {powers.LastResult}"); yield break; }
            yield return BotClock.Wait(0.8f);
            // 2. The wheel takes it low, the mouse brings it onto the centre line, then west through the round door over the gap.
            float tlow = BotClock.Now;
            while (BotClock.Now - tlow < 1.0f && powers.HeldLift == lift) { lift.SteerBy(Vector3.zero, -0.8f * Time.deltaTime, powers.Selected.range); yield return null; }
            float halfLong = deck != null ? Mathf.Max(deck.bounds.extents.x, deck.bounds.extents.z) : 1f;
            yield return SteerTo(lift, new Vector3(gurney.transform.position.x, 0f, lane), 1.2f, 4f);
            Debug.Log($"[Act1Clips] ride: on the line, gurney {gurney.transform.position} {gurney.transform.eulerAngles.y:0}, deck {deck?.bounds.min} to {deck?.bounds.max}");
            Vector3 over = new Vector3(east - halfLong - 0.12f, 0f, lane);
            yield return SteerTo(lift, over, 1.6f, 8f);
            Debug.Log($"[Act1Clips] ride: over the gap, gurney {gurney.transform.position} {gurney.transform.eulerAngles.y:0}, deck {deck?.bounds.min} to {deck?.bounds.max}, target {over}");
            // 3. The wheel lowers it until the deck is level with the floor.
            float tl = BotClock.Now;
            while (deck != null && deck.bounds.max.y > 0.02f && BotClock.Now - tl < 6f && powers.HeldLift == lift)
            {
                lift.SteerBy(Vector3.zero, -0.9f * Time.deltaTime, powers.Selected.range);
                yield return null;
            }
            yield return BotClock.Wait(0.6f);
            float deckTop = deck != null ? deck.bounds.max.y : -1f;
            Debug.Log($"[Act1Clips] ride: lowered, deck top {deckTop:0.00}, deck {deck?.bounds.min} to {deck?.bounds.max}, her {lucy.transform.position} yaw {lucy.transform.eulerAngles.y:0}");
            // 4. She turns to the gap and walks straight onto it. One smooth turn (TankController.FaceTowards, as her turn to a lift),
            // then the walk key only: takes 2 and 3 steered with the turn keys, and a second press of one key inside 0.4 s is a
            // side dodge (TankController.DoubleTap), so she dodged south into the wall.
            Vector3 west3 = new Vector3(-50f, lucy.transform.position.y, lane);
            float tf = BotClock.Now;
            while (BotClock.Now - tf < 2f && Mathf.Abs(tank.FaceTowards(west3, 150f)) > 0.5f) yield return null;
            yield return BotClock.Wait(0.3f);
            float tw = BotClock.Now;
            pad.SetHeld(InputManager.GameAction.Forward, true);
            while (BotClock.Now - tw < 7f && deck != null && lucy.transform.position.x > deck.bounds.center.x + 0.3f) yield return null;
            pad.SetHeld(InputManager.GameAction.Forward, false);
            yield return BotClock.Wait(0.8f);
            bool onDeck = deck != null && lucy.transform.position.x < deck.bounds.max.x && lucy.transform.position.x > deck.bounds.min.x && lucy.transform.position.y > deckTop - 0.25f;
            Debug.Log($"[Act1Clips] ride: on the deck {onDeck}, her {lucy.transform.position}, deck {deck?.bounds.min} to {deck?.bounds.max}");
            if (!onDeck)
            {
                // What stops her at the mouth of the tube (takes 1 and 2 stopped at x 4.53): every collider there, and what a ray hits.
                int herLayer = lucy.layer;
                var found = new List<string>();
                foreach (Collider c in Physics.OverlapBox(new Vector3(east + 0.2f, 0.9f, lane), new Vector3(0.5f, 0.85f, 1.4f), Quaternion.identity, ~0, QueryTriggerInteraction.Collide))
                    if (!c.transform.IsChildOf(lucy.transform))
                        found.Add($"{c.name}({LayerMask.LayerToName(c.gameObject.layer)}{(c.isTrigger ? ",trigger" : "")}{(Physics.GetIgnoreLayerCollision(herLayer, c.gameObject.layer) ? ",ignored" : "")}) {c.bounds.min:F2}-{c.bounds.max:F2}");
                string ray = Physics.Raycast(new Vector3(east + 0.8f, 0.5f, lane), Vector3.left, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore)
                    ? $"{hit.collider.name}({LayerMask.LayerToName(hit.collider.gameObject.layer)}) at {hit.point:F2}" : "nothing";
                CharacterController cc = lucy.GetComponent<CharacterController>();
                Debug.LogWarning($"[Act1Clips] ride: blocked at the mouth: her layer {LayerMask.LayerToName(herLayer)}, radius {(cc != null ? cc.radius : -1f):0.00}, step {(cc != null ? cc.stepOffset : -1f):0.00}; the ray west hits {ray}; colliders: {string.Join("; ", found)}");
            }
            // 5. The mouse floats it west with her on it, until its west end meets the landing.
            float tr = BotClock.Now, lowest = 9f;
            while (BotClock.Now - tr < 14f && powers.HeldLift == lift && deck != null && deck.bounds.min.x > west + 0.12f)
            {
                lift.SteerBy(new Vector3(-2.0f * Time.deltaTime, 0f, (lane - gurney.transform.position.z) * Time.deltaTime), 0f, powers.Selected.range);
                lowest = Mathf.Min(lowest, lucy.transform.position.y);
                yield return null;
            }
            float rideSeconds = BotClock.Now - tr;
            Debug.Log($"[Act1Clips] ride: across in {rideSeconds:0.0} s, her {lucy.transform.position}, deck {deck?.bounds.min} to {deck?.bounds.max}, held {powers.HeldLift == lift}");
            yield return BotClock.Wait(0.5f);
            // 6. She walks off onto the landing.
            float tf2 = BotClock.Now;
            while (BotClock.Now - tf2 < 1.5f && Mathf.Abs(tank.FaceTowards(new Vector3(-50f, lucy.transform.position.y, lane), 150f)) > 0.5f) yield return null;
            pad.SetHeld(InputManager.GameAction.Forward, true);
            yield return BotClock.Wait(1.6f);
            pad.SetHeld(InputManager.GameAction.Forward, false);
            yield return BotClock.Wait(2f);
            yield return DevlogClip.End();
            bool across = lucy.transform.position.x < west - 0.3f && lucy.transform.position.y > -0.3f;
            Record("ride", onDeck && across,
                $"deck {deckTop:0.00} m, on the deck {onDeck}, ride {rideSeconds:0.0} s, lowest foot {lowest:0.00} m, her at {lucy.transform.position}, room {RoomTracker.CurrentId}, still held {powers.HeldLift == lift}, falls {pit.Returns}");
        }

        // ── Helpers ───────────────────────────────────────────────────

        /// <summary>The world, the wake skipped, the restraint broken (as the last press), the world running (HoldTests.Freed).</summary>
        private IEnumerator Freed()
        {
            if (free) yield break;
            float t0 = BotClock.Now;
            while (BotClock.Now - t0 < 20f)
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                if (StoryFlags.Has("demo_h1_wake") && !CutscenePlayer.IsPlaying && Time.timeScale > 0f) break;
                yield return null;
            }
            free = StoryFlags.Has("demo_h1_wake");
            yield return BotClock.Wait(0.5f);
        }

        /// <summary>A charge on the target with the Charge key held; a full circle fires by itself. A call to FireAt only when the key did not fire.</summary>
        private IEnumerator ChargeAt(PowerKind kind, LockOnTargetable target, Func<bool> done, float max, LockOnTargetable fallback = null)
        {
            powers.Select(kind);
            stats.FillMk(kind);
            stats.AddShort(-PsychicStats.MaxShort); // a full SHORT bar would turn the press into the short
            lockOn.SetTarget(target);
            yield return BotClock.Wait(0.3f);
            pad.SetHeld(InputManager.GameAction.Charge, true);
            float t0 = BotClock.Now;
            while (!done() && BotClock.Now - t0 < max) yield return null;
            pad.SetHeld(InputManager.GameAction.Charge, false);
            yield return BotClock.Wait(0.3f);
            if (!done())
            {
                Debug.LogWarning($"[Act1Clips] the Charge key did not do it ({kind} on {target?.name}, lock {lockOn.TargetName}, {powers.LastResult}): FireAt");
                powers.FireAt(powers.Selected, 1f, fallback != null ? fallback : target);
                float t1 = BotClock.Now;
                while (!done() && BotClock.Now - t1 < 2f) yield return null;
            }
            else Debug.Log($"[Act1Clips] {kind} by the Charge key: {powers.LastResult} in {BotClock.Now - t0:0.0} s");
        }

        /// <summary>The mouse moves the held thing toward a point at a speed (m/s).</summary>
        private IEnumerator SteerTo(TelekinesisLift lift, Vector3 point, float speed, float max)
        {
            float t0 = BotClock.Now;
            while (BotClock.Now - t0 < max && powers.HeldLift == lift)
            {
                Vector3 to = point - lift.transform.position;
                to.y = 0f;
                if (to.magnitude < 0.08f) yield break;
                lift.SteerBy(Vector3.ClampMagnitude(to, speed * Time.deltaTime), 0f, powers.Selected.range);
                yield return null;
            }
        }

        /// <summary>The turn keys until she faces the yaw.</summary>
        private IEnumerator FaceYaw(float yaw, float max)
        {
            float t0 = BotClock.Now;
            while (BotClock.Now - t0 < max)
            {
                float d = Mathf.DeltaAngle(lucy.transform.eulerAngles.y, yaw);
                if (Mathf.Abs(d) < 3f) break;
                pad.SetHeld(InputManager.GameAction.TurnRight, d > 0f);
                pad.SetHeld(InputManager.GameAction.TurnLeft, d < 0f);
                yield return null;
            }
            pad.SetHeld(InputManager.GameAction.TurnRight, false);
            pad.SetHeld(InputManager.GameAction.TurnLeft, false);
            yield return null;
        }

        /// <summary>A walk on the NavMesh with the tank keys: she turns to each corner, then walks; the walk key stays down between corners.</summary>
        private IEnumerator WalkTo(Vector3 goal, float max, Action perFrame)
        {
            var path = new NavMeshPath();
            List<Vector3> corners;
            if (NavMesh.SamplePosition(lucy.transform.position, out NavMeshHit a, 1.5f, NavMesh.AllAreas) && NavMesh.SamplePosition(goal, out NavMeshHit b, 1.5f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                corners = path.corners.Skip(1).ToList();
            else
            {
                Debug.LogWarning("[Act1Clips] no NavMesh path: a straight walk");
                corners = new List<Vector3> { goal };
            }
            float t0 = BotClock.Now;
            bool walking = false;
            foreach (Vector3 corner in corners)
            {
                while (BotClock.Now - t0 < max && BotSteering.PlanarDistance(lucy.transform.position, corner) > 0.45f)
                {
                    Vector3 to = corner - lucy.transform.position; to.y = 0f;
                    Vector3 fwd = lucy.transform.forward; fwd.y = 0f;
                    float signed = Vector3.SignedAngle(fwd, to, Vector3.up);
                    pad.SetHeld(InputManager.GameAction.TurnLeft, signed < -3f);
                    pad.SetHeld(InputManager.GameAction.TurnRight, signed > 3f);
                    // The walk key stays down unless the corner is far to the side (a release and a press within the double-tap window is a dodge).
                    if (!walking && Mathf.Abs(signed) < 30f) walking = true;
                    if (walking && Mathf.Abs(signed) > 70f) walking = false;
                    pad.SetHeld(InputManager.GameAction.Forward, walking);
                    perFrame?.Invoke();
                    yield return null;
                }
            }
            pad.SetHeld(InputManager.GameAction.Forward, false);
            pad.SetHeld(InputManager.GameAction.TurnLeft, false);
            pad.SetHeld(InputManager.GameAction.TurnRight, false);
            yield return null;
        }

        /// <summary>A clip through the fixed camera of the level that sees the most of the points (a game camera, held for the clip).</summary>
        private static void Film(string name, IList<Vector3> points)
        {
            if (!FrameRecorder.Enabled) return;
            FixedCamera cam = DevlogClip.BestCamera(points);
            Debug.Log($"[Act1Clips] clip {name}: camera {(cam != null ? cam.cameraName : "none (her room's camera)")}");
            if (cam != null && FixedCameraDirector.Instance != null) FixedCameraDirector.Instance.Override(cam);
            DevlogClip.Room(name);
        }

        private static IEnumerator EndFilm()
        {
            yield return DevlogClip.End();
            if (FixedCameraDirector.Instance != null) FixedCameraDirector.Instance.Override(null);
        }

        private static Vector3 Floor(Vector3 p) => NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas) ? hit.position : p;

        private void Finish()
        {
            if (finished) return;
            finished = true;
            if (padDriver != null) { GameInput.ClearBotSource(padDriver.Pad); Destroy(padDriver.gameObject); }
            SaveSystem.Folder = null;
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"").Append(Esc(BotArgs.Bot)).Append("\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
            for (int i = 0; i < steps.Count; i++)
            {
                Step s = steps[i];
                sb.Append("    {\"name\": \"").Append(Esc(s.name)).Append("\", \"ok\": ").Append(s.ok ? "true" : "false")
                  .Append(", \"t\": ").Append(s.t.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                  .Append(", \"detail\": \"").Append(Esc(s.detail)).Append("\"}").Append(i < steps.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            string dir = BotArgs.RunDir;
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "playthrough.json"), sb.ToString());
            }
            Debug.Log($"[Act1Clips] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
