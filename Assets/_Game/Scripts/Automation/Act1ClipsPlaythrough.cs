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
                    case "dining": yield return DiningWalk(); break;
                    case "death": yield return SoldierDeath(); break;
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

        /// <summary>
        /// dining_hall_cuts (devlog 8, section 30): she walks the Dining Hall G18 end to end, west to east along its long side, through
        /// its own fixed cameras (no override: the director cuts as in play). The figures of the level stand down, so no fight starts.
        /// </summary>
        private IEnumerator DiningWalk()
        {
            yield return Freed();
            Room g18 = Room.Of("G18");
            if (g18 == null) { Record("dining_walk", false, "no room G18"); yield break; }
            int off = 0;
            foreach (SoldierBrain b in FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None)) { b.gameObject.SetActive(false); off++; }
            Vector4 r = g18.rect;
            Vector3 o = g18.transform.position;
            bool alongX = (r.z - r.x) >= (r.w - r.y);
            float across0 = alongX ? o.z + r.y : o.x + r.x, across1 = alongX ? o.z + r.w : o.x + r.z;
            float line = (across0 + across1) * 0.5f;
            Vector3 At(float along, float across) => alongX ? new Vector3(along, o.y, across) : new Vector3(across, o.y, along);
            float a0 = (alongX ? o.x + r.x : o.z + r.y) + 1.5f, a1 = (alongX ? o.x + r.z : o.z + r.w) - 1.5f;
            Vector3 start = Floor(At(a0, line)), goal = Floor(At(a1, line));
            tank.Teleport(start, Quaternion.LookRotation(goal - start).eulerAngles.y);
            yield return BotClock.Wait(1.5f);
            int cams = g18.GetComponentsInChildren<FixedCamera>(true).Length;
            Record("dining_start", RoomTracker.CurrentId == "G18", $"room {RoomTracker.CurrentId}, {(r.z - r.x):0.0} x {(r.w - r.y):0.0} m, {cams} cameras in G18, at {lucy.transform.position}, goal {goal}, {off} figures off");
            FrameRecorder.OverlayProvider = DevlogClip.AllOverlays;
            DevlogClip.Room("dining_hall_cuts");
            yield return BotClock.Wait(0.8f);
            var seen = new List<string>();
            float walk0 = BotClock.Now;
            // The path goes around the tables and chairs (PropFreePath): the NavMesh does not hold them, and she pushes what she walks into.
            List<Vector3> around = PropFreePath(g18, lucy.transform.position, goal);
            yield return WalkTo(goal, 40f, around, () =>
            {
                string cam = FixedCameraDirector.Instance != null ? FixedCameraDirector.Instance.CurrentName : "";
                if (seen.Count == 0 || seen[seen.Count - 1] != cam) seen.Add(cam);
            });
            float walked = BotClock.Now - walk0;
            yield return BotClock.Wait(1.2f);
            yield return DevlogClip.End();
            FrameRecorder.OverlayProvider = null;
            Record("dining_walk", BotSteering.PlanarDistance(lucy.transform.position, goal) < 1.5f && seen.Count >= 3,
                $"walk {walked:0.0} s, end {lucy.transform.position}, room {RoomTracker.CurrentId}, {seen.Count} cuts: {string.Join(" > ", seen)}");
        }

        /// <summary>
        /// death_screen_soldier (devlog 8, section 32): a rifle soldier kills her, and the death screen of today's build plays (the killer
        /// alone, the camera in, his line, the hint). The clip ends before the screen's time is up, so before the reload or a menu.
        /// Setup: one soldier of the level stands 7 m from her in her room, alerted; she has 1 HP and no second wind left (the bot sets
        /// both, as the tests do: the 1 HP rule would make the first lethal round leave her at 1 HP).
        /// </summary>
        private IEnumerator SoldierDeath()
        {
            yield return Freed();
            DummyShooter shooter = Resources.FindObjectsOfTypeAll<DummyShooter>()
                .Where(d => d != null && d.gameObject.scene.IsValid() && d.EnemyId.StartsWith("soldier") && d.GetComponent<SoldierBrain>() != null)
                .OrderBy(d => d.EnemyId == "soldier_rifle" ? 0 : 1).FirstOrDefault();
            if (shooter == null) { Record("death", false, "no soldier in the level"); yield break; }
            foreach (SoldierBrain b in FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None)) if (b.gameObject != shooter.gameObject) b.gameObject.SetActive(false);
            // His place: on the NavMesh, 5 to 7 m from her, where the game's own camera of her place sees both of them (2026-12-03,
            // run 1: the camera picked by the line test saw him, but a lamp with no collider hid her).
            Vector3 her = lucy.transform.position, at = her;
            Camera view = Camera.main;
            float bestScore = -1f;
            Vector3 herOnMesh = NavMesh.SamplePosition(her, out NavMeshHit onMesh, 1.5f, NavMesh.AllAreas) ? onMesh.position : her;
            for (int i = 0; i < 16; i++)
            {
                // The tables cut holes in the NavMesh (run 2: no 5.5 m line was free), so he stands where the line stops, 3 to 7 m out.
                Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                float free = NavMesh.Raycast(herOnMesh, herOnMesh + dir * 7.5f, out NavMeshHit wall, NavMesh.AllAreas) ? wall.distance : 7.5f;
                float d = Mathf.Min(7f, free - 0.5f);
                if (d < 3f) continue;
                Vector3 p = Floor(herOnMesh + dir * d);
                bool seen = view == null || (InView(view, her + Vector3.up) && InView(view, p + Vector3.up));
                float score = (seen ? 100f : 0f) + d;
                if (score > bestScore) { bestScore = score; at = p; }
            }
            bool bothSeen = bestScore >= 100f;
            Debug.Log($"[Act1Clips] death: camera {FixedCameraDirector.Instance?.CurrentName}, her {her}, him {at}, both in view {bothSeen}");
            NavMeshAgent agent = shooter.GetComponent<NavMeshAgent>();
            shooter.gameObject.SetActive(true);
            if (agent != null && agent.isOnNavMesh) agent.Warp(at); else shooter.transform.position = at;
            shooter.transform.rotation = Quaternion.LookRotation(her - at);
            yield return BotClock.Wait(0.5f);
            Vector3 toHim = at - her;
            yield return FaceYaw(Mathf.Atan2(toHim.x, toHim.z) * Mathf.Rad2Deg, 3f);
            Health hp = lucy.GetComponentInChildren<Health>();
            hp.SetInvulnerable(false);
            hp.SetSecondWindEnabled(false);
            hp.SetHealth(1f);
            GlorifiedBody.Subtitles.SubtitleService.Clear(); // no line left from the walk before
            if (bothSeen) DevlogClip.Room("death_screen_soldier"); // the camera a player has here
            else Film("death_screen_soldier", new[] { lucy.transform.position + Vector3.up, shooter.transform.position + Vector3.up });
            FrameRecorder.OverlayProvider = DevlogClip.AllOverlays;
            yield return BotClock.Wait(0.6f);
            shooter.GetComponent<SoldierBrain>().Alert("bot", callOthers: false);
            float t0 = BotClock.Now;
            while (!hp.IsDead && BotClock.Now - t0 < 20f) yield return null;
            bool dead = hp.IsDead;
            float killedAt = BotClock.Now - t0;

            // The death screen counts real time (Time.unscaledTime). In a record run a frame takes about 0.4 s of real time, so the
            // 7.7 s screen would be about 20 frames of video. Video only: each frame the bot puts the screen's clock, the camera
            // move and his animator on the video clock (1/30 s a frame), as a player sees them at 30 frames a second. It also
            // stops the screen's bot shots (OverlayShot), which open the Escape menu 0.3 s in. The game code stays as it is.
            DeathMenuUI screen = null;
            var elapsedSetter = typeof(DeathMenuUI).GetProperty("Elapsed")?.GetSetMethod(true);
            var startField = typeof(DeathStage).GetField("startTime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var speakField = typeof(DeathStage).GetField("speakUntil", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            float shownAt = -1f, speakLength = 0f;
            Animator his = null;
            int screenFrames = 0;
            t0 = BotClock.Now;
            while (BotClock.Now - t0 < 15f)
            {
                if (screen == null) screen = FindFirstObjectByType<DeathMenuUI>();
                if (screen != null && screen.MenuOpen) break;
                if (screen != null && screen.Stage != null && GameManager.Instance.IsGameOver)
                {
                    if (shownAt < 0f)
                    {
                        shownAt = BotClock.Now;
                        if (FrameRecorder.Enabled) screen.StopAllCoroutines();
                        speakLength = startField != null && speakField != null ? (float)speakField.GetValue(screen.Stage) - (float)startField.GetValue(screen.Stage) : 0f;
                        his = screen.Stage.Figure != null ? screen.Stage.Figure.GetComponentInChildren<Animator>() : null;
                    }
                    float video = BotClock.Now - shownAt;
                    screenFrames++;
                    if (FrameRecorder.Enabled)
                    {
                        elapsedSetter?.Invoke(screen, new object[] { video });
                        if (startField != null) startField.SetValue(screen.Stage, Time.unscaledTime - video);
                        if (speakField != null) speakField.SetValue(screen.Stage, Time.unscaledTime - video + speakLength);
                        if (his != null) his.speed = Mathf.Clamp((1f / FrameRecorder.Fps) / Mathf.Max(0.001f, Time.unscaledDeltaTime), 0.01f, 1f);
                    }
                    // The clip ends before the screen's time is up: an Update with a long real frame would reach Duration first.
                    if (screen.Duration > 0f && video >= screen.Duration - 0.7f) break;
                }
                yield return null;
            }
            string line = string.Join(" | ", GlorifiedBody.Subtitles.SubtitleService.Lines.Select(GlorifiedBody.Subtitles.SubtitleService.Format));
            yield return DevlogClip.End();
            FrameRecorder.OverlayProvider = null;
            if (his != null) his.speed = 1f;
            if (FixedCameraDirector.Instance != null) FixedCameraDirector.Instance.Override(null);
            Record("death", dead && screen != null && screen.Stage != null && !screen.MenuOpen,
                $"killer {DeathMenuUI.LastKillerId} ({shooter.name}) after {killedAt:0.0} s, stage {(screen?.Stage != null ? screen.Stage.ClassId : "none")}, " +
                $"screen {(shownAt >= 0f ? BotClock.Now - shownAt : 0f):0.0} s of video in {screenFrames} frames, screen clock {screen?.Elapsed:0.0} of {screen?.Duration:0.0} s, " +
                $"hint '{screen?.HintShown}', line '{line}', menu {screen?.MenuOpen}, camera {(bothSeen ? "the game's" : "override")}");
        }

        /// <summary>
        /// A path around the props of a room (2026-12-03, devlog 8: the NavMesh does not hold the tables and chairs, and she pushes the
        /// props she walks into, so a NavMesh path took a round table with her for 40 s). A 0.4 m grid over the room; a cell is free
        /// when a capsule of her size (0.32 m, from 0.35 m to 1.5 m over the floor) touches nothing; a walk over the free cells (8 ways),
        /// then only the turns where a line of her width is not clear. Null when no path.
        /// </summary>
        private List<Vector3> PropFreePath(Room room, Vector3 start, Vector3 goal)
        {
            const float cell = 0.4f, radius = 0.32f;
            Vector4 r = room.rect;
            Vector3 o = room.transform.position;
            float x0 = o.x + r.x + 0.4f, z0 = o.z + r.y + 0.4f;
            int nx = Mathf.FloorToInt((r.z - r.x - 0.8f) / cell) + 1, nz = Mathf.FloorToInt((r.w - r.y - 0.8f) / cell) + 1;
            float y = start.y;
            bool Clear(Vector3 p) => !Physics.CheckCapsule(p + Vector3.up * (0.35f + radius), p + Vector3.up * (1.5f - radius), radius, ~0, QueryTriggerInteraction.Ignore)
                || Physics.OverlapCapsule(p + Vector3.up * (0.35f + radius), p + Vector3.up * (1.5f - radius), radius, ~0, QueryTriggerInteraction.Ignore).All(c => c.GetComponentInParent<TankController>() != null);
            var free = new bool[nx, nz];
            int freeCount = 0;
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    free[i, k] = Clear(new Vector3(x0 + i * cell, y, z0 + k * cell));
                    if (free[i, k]) freeCount++;
                }
            (int, int) CellOf(Vector3 p) => (Mathf.Clamp(Mathf.RoundToInt((p.x - x0) / cell), 0, nx - 1), Mathf.Clamp(Mathf.RoundToInt((p.z - z0) / cell), 0, nz - 1));
            Vector3 PointOf(int i, int k) => new Vector3(x0 + i * cell, y, z0 + k * cell);
            var (si, sk) = CellOf(start);
            var (gi, gk) = CellOf(goal);
            free[si, sk] = true;
            free[gi, gk] = true;
            // A Dijkstra over the grid (diagonal 1.41), with a small cost near a blocked cell so the path keeps off the props.
            var cost = new float[nx, nz];
            var from = new (int, int)[nx, nz];
            for (int i = 0; i < nx; i++) for (int k = 0; k < nz; k++) { cost[i, k] = float.MaxValue; from[i, k] = (-1, -1); }
            cost[si, sk] = 0f;
            var open = new SortedSet<(float, int, int)>();
            open.Add((0f, si, sk));
            int[] di = { 1, -1, 0, 0, 1, 1, -1, -1 }, dk = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (open.Count > 0)
            {
                var (c, i, k) = open.Min;
                open.Remove(open.Min);
                if (i == gi && k == gk) break;
                if (c > cost[i, k]) continue;
                for (int n = 0; n < 8; n++)
                {
                    int a = i + di[n], b = k + dk[n];
                    if (a < 0 || b < 0 || a >= nx || b >= nz || !free[a, b]) continue;
                    if (n >= 4 && (!free[i + di[n], k] || !free[i, k + dk[n]])) continue; // no corner cut past a prop
                    float near = 0f;
                    for (int m = 0; m < 4; m++)
                    {
                        int u = a + di[m], v = b + dk[m];
                        if (u >= 0 && v >= 0 && u < nx && v < nz && !free[u, v]) near += 0.6f;
                    }
                    float step = (n >= 4 ? 1.414f : 1f) + near;
                    if (c + step < cost[a, b])
                    {
                        cost[a, b] = c + step;
                        from[a, b] = (i, k);
                        open.Add((cost[a, b], a, b));
                    }
                }
            }
            if (from[gi, gk].Item1 < 0 && !(gi == si && gk == sk))
            {
                Debug.LogWarning($"[Act1Clips] no prop-free path in {room.id} ({freeCount} of {nx * nz} cells free)");
                return null;
            }
            var cells = new List<Vector3>();
            for (var p = (gi, gk); p.Item1 >= 0; p = from[p.Item1, p.Item2]) cells.Add(PointOf(p.Item1, p.Item2));
            cells.Reverse();
            // Only the turns: from each point, the farthest point of the path that a line of her width reaches with nothing in the way.
            bool Line(Vector3 a, Vector3 b)
            {
                Vector3 d = b - a;
                for (float t = 0f; t <= d.magnitude; t += cell * 0.5f)
                    if (!Clear(a + d.normalized * t)) return false;
                return true;
            }
            var path = new List<Vector3>();
            int at = 0;
            while (at < cells.Count - 1)
            {
                int next = at + 1;
                for (int j = cells.Count - 1; j > at + 1; j--) if (Line(cells[at], cells[j])) { next = j; break; }
                path.Add(cells[next]);
                at = next;
            }
            path[path.Count - 1] = goal;
            Debug.Log($"[Act1Clips] prop-free path in {room.id}: {freeCount} of {nx * nz} cells free, {path.Count} turns, {string.Join(" > ", path.Select(p => p.ToString("0.0")))}");
            return path;
        }

        /// <summary>A point in a camera's frame with a margin, and no wall between (a person's body still counts as seen).</summary>
        private static bool InView(Camera c, Vector3 p)
        {
            Vector3 v = c.WorldToViewportPoint(p);
            if (v.z < 0.5f || v.x < 0.1f || v.x > 0.9f || v.y < 0.12f || v.y > 0.88f) return false;
            return !(Physics.Linecast(c.transform.position, p, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Animator>() == null);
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
        private IEnumerator WalkTo(Vector3 goal, float max, Action perFrame) => WalkTo(goal, max, null, perFrame);

        /// <param name="given">The turns to walk through, or null for a NavMesh path.</param>
        private IEnumerator WalkTo(Vector3 goal, float max, List<Vector3> given, Action perFrame)
        {
            var path = new NavMeshPath();
            List<Vector3> corners;
            if (given != null && given.Count > 0) corners = given;
            else if (NavMesh.SamplePosition(lucy.transform.position, out NavMeshHit a, 1.5f, NavMesh.AllAreas) && NavMesh.SamplePosition(goal, out NavMeshHit b, 1.5f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                corners = path.corners.Skip(1).ToList();
            else
            {
                Debug.LogWarning("[Act1Clips] no NavMesh path: a straight walk");
                corners = new List<Vector3> { goal };
            }
            Debug.Log($"[Act1Clips] walk corners: {string.Join(" > ", corners.Select(p => p.ToString("0.0")))}");
            float t0 = BotClock.Now, nextLog = 0f, leftUp = -9f, rightUp = -9f, forwardUp = -9f;
            bool walking = false, left = false, right = false;
            bool Key(InputManager.GameAction action, bool down, bool press, bool release, ref float upAt)
            {
                if (down && release) { down = false; upAt = BotClock.Now; }
                else if (!down && press && BotClock.Now - upAt >= 0.5f) down = true;
                pad.SetHeld(action, down);
                return down;
            }
            for (int k = 0; k < corners.Count; k++)
            {
                Vector3 corner = corners[k];
                // A corner on the way is reached at 0.9 m, the goal at 0.45 m (2026-12-03: at 0.45 m she circled a corner of G18
                // for 40 s; the tank's turning circle at a walk is about 0.6 m).
                float reach = k < corners.Count - 1 ? 0.9f : 0.45f;
                float dist;
                while (BotClock.Now - t0 < max && (dist = BotSteering.PlanarDistance(lucy.transform.position, corner)) > reach)
                {
                    Vector3 to = corner - lucy.transform.position; to.y = 0f;
                    Vector3 fwd = lucy.transform.forward; fwd.y = 0f;
                    float signed = Vector3.SignedAngle(fwd, to, Vector3.up);
                    // A key goes down again only 0.5 s after it came up: a release and a press inside the double-tap window
                    // (0.4 s) is a dodge (2026-12-03, Dining Hall run 6: the turn keys flicked at the 3 degree limit and she
                    // dodged left three times). A turn key goes down past 6 degrees and comes up under 2 degrees.
                    left = Key(InputManager.GameAction.TurnLeft, left, signed < -6f, signed > -2f, ref leftUp);
                    right = Key(InputManager.GameAction.TurnRight, right, signed > 6f, signed < 2f, ref rightUp);
                    // The walk key stays down unless the corner is far to the side (a release and a press within the double-tap window is a dodge).
                    // She stops and turns in place when the corner is more than 25 degrees to the side, so she does not circle it
                    // (2026-12-03, Dining Hall run 5: with a 70 degree limit her turn circle was larger than the 1.5 m slow zone).
                    walking = Key(InputManager.GameAction.Forward, walking, Mathf.Abs(signed) < 8f, Mathf.Abs(signed) > 25f, ref forwardUp);
                    if (BotClock.Now >= nextLog)
                    {
                        nextLog = BotClock.Now + 1f;
                        Debug.Log($"[Act1Clips] walk t {BotClock.Now - t0:0.0} at {lucy.transform.position:0.00} yaw {lucy.transform.eulerAngles.y:0} turn {k} {corner:0.0} dist {dist:0.00} angle {signed:0} walk {walking} left {left} right {right}");
                    }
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
