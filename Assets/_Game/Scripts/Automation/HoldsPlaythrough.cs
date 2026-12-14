using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Characters;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Subtitles;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The gun holds bot (2026-10-31, the animation check): close shots of each armed figure's hands while it aims (the
    /// pistol in front of the fingers, the long-gun arms). AI TEST by default, LAB TEST with that level. Shots:
    /// shots/holds_&lt;n&gt;_&lt;figure&gt;_hands.png. Active only when BotArgs.Bot == "holds": tools/unity.sh play AiTest Main_Menu holds 300
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class HoldsPlaythrough : MonoBehaviour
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

        /// <summary>
        /// The walk's every frame (2026-11-27, the T70 Guard's walk low ready): after all the LateUpdates of the frame (EnemyGun
        /// is 30, the cable 40), the depth through the trunk (Through, the same reading as the Arms check), the trunk's lean and
        /// his speed. The check reads in the bot's coroutine on the next frame: LastDepth is the same frame's pose, the proof
        /// that the check reads what the frame shows.
        /// </summary>
        [DefaultExecutionOrder(10000)]
        private sealed class LateProbe : MonoBehaviour
        {
            public Animator Animator;
            public Enemy.EnemyGun Gun;
            public bool Recording;
            public float LastDepth;
            public int LastFrame = -1, Frames, Over;
            public float Limit;
            public string LastLean = "", Worst = "", LastDeepest = "";
            public float WorstDepth = -1f, MinLean = float.MaxValue, MaxLean = float.MinValue;
            private Vector3 lastPlace;

            private void LateUpdate()
            {
                if (Animator == null || Gun == null || Gun.Dropped) return;
                Vector3 place = Animator.transform.position;
                float speed = Time.deltaTime > 0f ? Vector3.ProjectOnPlane(place - lastPlace, Vector3.up).magnitude / Time.deltaTime : 0f;
                lastPlace = place;
                if (!Recording) return;
                LastDepth = Through(Animator, Gun, out LastDeepest);
                LastFrame = Time.frameCount;
                float lean = Lean(Animator, out LastLean);
                LastLean += string.Format(System.Globalization.CultureInfo.InvariantCulture, ", {0:0.0} m/s", speed);
                MinLean = Mathf.Min(MinLean, lean);
                MaxLean = Mathf.Max(MaxLean, lean);
                Frames++;
                if (LastDepth > Limit) Over++;
                if (LastDepth > WorstDepth) { WorstDepth = LastDepth; Worst = $"{LastDepth:0.000} m{LastDeepest} at {LastLean}, the raise {Gun.RaiseWeight:0.00}, the gun's roll {Gun.Roll:0} deg, {Gun.LeftElbowNow}, reach {Gun.LeftReach:0.000} of {Gun.LeftArm:0.000} m"; }
            }
        }

        /// <summary>The trunk's lean ahead (degrees, the hips to the neck against the vertical, in his forward plane), its lean to the side, and the hips' twist under the shoulders.</summary>
        private static float Lean(Animator animator, out string text)
        {
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips), neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            Transform ru = animator.GetBoneTransform(HumanBodyBones.RightUpperArm), lu = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform rl = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg), ll = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Vector3 forward = Vector3.ProjectOnPlane(animator.transform.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, forward);
            Vector3 up = neck.position - hips.position;
            float ahead = Mathf.Atan2(Vector3.Dot(up, forward), up.y) * Mathf.Rad2Deg, side = Mathf.Atan2(Vector3.Dot(up, right), up.y) * Mathf.Rad2Deg;
            float twist = Vector3.SignedAngle(Vector3.ProjectOnPlane(ru.position - lu.position, Vector3.up), Vector3.ProjectOnPlane(rl.position - ll.position, Vector3.up), Vector3.up);
            bool crouched = false;
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.type == AnimatorControllerParameterType.Bool && p.name == "IsCrouching") crouched = animator.GetBool(p.nameHash);
            text = string.Format(System.Globalization.CultureInfo.InvariantCulture, "lean ahead {0:0} deg, to the side {1:0} deg, hips {2:0} deg under the shoulders, hips {3:0.00} m up{4}",
                ahead, side, twist, hips.position.y - animator.transform.position.y, crouched ? ", crouched" : "");
            return ahead;
        }

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;
        private int shotIndex;
        private VirtualPad pad;
        private PadDriver padDriver;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "holds", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested) return;
            if (FindFirstObjectByType<HoldsPlaythrough>() != null) return;
            var go = new GameObject("[HoldsPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<HoldsPlaythrough>();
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
            string line = $"[HoldsBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private IEnumerator Run()
        {
            yield return BotClock.Wait(1f);
            Directory.CreateDirectory(Path.Combine(BotArgs.RunDir, "shots"));
            GameManager gm = GameManager.Instance;
            string room = BotArgs.Level == "LabTest" ? "LabTest" : "AiTest";
            gm.LoadLevel(room);
            float t0 = BotClock.Now;
            while ((SceneManager.GetActiveScene().name != room || !gm.IsPlaying) && BotClock.Now - t0 < 30f) yield return null;
            yield return BotClock.Wait(1f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            if (room == "AiTest")
            {
                yield return Lineup(lucy);
                Finish();
                yield break;
            }
            if (room == "LabTest")
            {
                // The armed lab worker at rest, then the room reduced to him, with her in his sight.
                GameObject gunman = GameObject.Find("Lab_Gun2");
                Vector3 restChest = gunman.transform.position + Vector3.up * 1.2f;
                yield return Shot("Lab_Gun2_rest_side", restChest + gunman.transform.right * 2.1f, restChest);
                yield return Shot("Lab_Gun2_rest_front", restChest + gunman.transform.forward * 2.2f + gunman.transform.right * 0.9f, restChest);
                foreach (string other in new[] { "Lab_Knife", "Lab_Gun1" }) GameObject.Find(other)?.SetActive(false);
                lucy.GetComponent<TankController>().Teleport(gunman.transform.position + gunman.transform.forward * 6f, 0f);
                gunman.GetComponent<Enemy.SoldierBrain>().Alert("bot", callOthers: false);
            }
            int seen = 0;
            var done = new HashSet<Enemy.EnemyGun>();
            t0 = BotClock.Now;
            // Each armed figure, close at its hands while it aims at her (the telegraph): the grip of the gun.
            while (BotClock.Now - t0 < 40f)
            {
                foreach (Enemy.EnemyGun gun in FindObjectsByType<Enemy.EnemyGun>(FindObjectsSortMode.None))
                {
                    if (done.Contains(gun) || gun.Model == null) continue;
                    Enemy.DummyShooter shooter = gun.GetComponent<Enemy.DummyShooter>();
                    if (shooter == null || !shooter.HoldsSlot || shooter.CurrentAttack == Enemy.DummyShooter.Attack.Melee) continue;
                    Animator body = gun.GetComponent<Animator>();
                    Transform hand = body != null ? body.GetBoneTransform(HumanBodyBones.RightHand) : null;
                    if (hand == null) continue;
                    done.Add(gun);
                    yield return BotClock.Wait(0.4f); // the raise
                    Vector3 side = gun.transform.right;
                    yield return Shot($"{gun.name}_hands", hand.position + side * 0.7f + gun.transform.forward * 0.15f + Vector3.up * 0.1f, hand.position);
                    Vector3 chest = gun.transform.position + Vector3.up * 1.3f;
                    if (gun.name != "Guard_B") Debug.Log($"[HoldsBot] {gun.name} along the barrel from the grip point: {Along(gun, body)}");
                    if (gun.name != "Guard_B") Record($"{gun.name}_long_gun_hold", gun.RightGap < 0.03f && gun.LeftGap < 0.05f && gun.RightElbowLift < 0f, $"right gap {gun.RightGap:0.000} left gap {gun.LeftGap:0.000} elbow {gun.RightElbowLift:0.00} m; left arm {gun.LeftArm:0.000} m, shoulder to the wrist's target {gun.LeftReach:0.000} m, the grip {gun.LeftGripAlong:0.000} m ahead of the butt, the left shoulder forward {gun.LeftShoulderTurn:0} deg");
                    // The others hide for the two body shots (two soldiers overlapped).
                    var hidden = new List<Renderer>();
                    foreach (Enemy.EnemyGun other in FindObjectsByType<Enemy.EnemyGun>(FindObjectsSortMode.None))
                        if (other != gun) foreach (Renderer r in other.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
                    yield return Shot($"{gun.name}_side", chest + side * 2.1f + Vector3.up * 0.1f, chest);
                    yield return Shot($"{gun.name}_front", chest + gun.transform.forward * 2.2f + side * 0.9f + Vector3.up * 0.2f, chest);
                    foreach (Renderer r in hidden) if (r != null) r.enabled = true;
                    seen++;
                    if (gun.Model != null && gun.name.Contains("Guard"))
                        Record($"{gun.name}_pistol_grip_in_the_palm", gun.RightGap < 0.03f, $"gap {gun.RightGap:0.000}");
                }
                yield return null;
            }
            Record("hands_seen", seen > 0, $"guns={seen}");
            Finish();
        }

        /// <summary>Every armed kind (InvectorEnemyFactory.Kinds), the rifle soldier and the pistol guard first.</summary>
        public static readonly string[] LineupKinds =
        {
            "soldier_rifle", "guard_pistol", "guard_shield", "soldier_gas", "labworker_pistol", "power_armour_guns", "power_armour",
            "toll_guard_pistol", "labworker_knife", "soldier_pistol", "soldier_shotgun", "soldier_grenades", "soldier_shield",
            "soldier_laser", // T66, the Guard laser rifle and its cable (round 453)
        };

        /// <summary>
        /// The lineup (option B, 2026-11-17): the room's figures go, then every armed kind stands alone at the same place.
        /// Shots at the same angles from the figure: its first pose (rest), then with her 6 m ahead, while it aims (or
        /// winds up a strike): the hands, the side, the front. The hold is measured against Invector's grip (HoldOffsets,
        /// HoldCalibration): the turn of each hand from that grip, the gaps, the barrel against the line to its aim point.
        /// </summary>
        private IEnumerator Lineup(GameObject lucy)
        {
            Enemy.EnemyGun first = FindObjectsByType<Enemy.EnemyGun>(FindObjectsSortMode.InstanceID).FirstOrDefault();
            Vector3 spot = first != null ? first.transform.position : Vector3.zero;
            Quaternion facing = first != null ? Quaternion.Euler(0f, first.transform.eulerAngles.y, 0f) : Quaternion.identity;
            foreach (Enemy.DummyShooter figure in FindObjectsByType<Enemy.DummyShooter>(FindObjectsSortMode.None)) figure.gameObject.SetActive(false);
            foreach (Enemy.CivilianBrain figure in FindObjectsByType<Enemy.CivilianBrain>(FindObjectsSortMode.None)) figure.gameObject.SetActive(false);
            var tank = lucy.GetComponent<TankController>();
            int seen = 0;
            // GB_HOLD_KINDS (a list with commas, 2026-11-26): only these kinds stand in the lineup (a fit of one new gun leaves the others' fits as they are).
            string[] only = (Environment.GetEnvironmentVariable("GB_HOLD_KINDS") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            string[] lineup = only.Length > 0 ? LineupKinds.Where(k => only.Contains(k)).ToArray() : LineupKinds;
            if (only.Length > 0) Debug.Log($"[HoldsBot] GB_HOLD_KINDS: {string.Join(", ", lineup)}");
            foreach (string kind in lineup)
            {
                if (Resources.Load<GameObject>(Enemy.EnemySpawn.Folder + kind) == null) { Record($"{kind}_prefab", false, "no prefab (InvectorEnemyFactory.BuildEnemyPrefabs)"); continue; }
                tank.Teleport(spot - facing * Vector3.forward * 7f, 0f);
                string label = "Hold_" + kind;
                var marker = new GameObject(label);
                marker.SetActive(false);
                marker.transform.SetPositionAndRotation(spot, facing);
                marker.AddComponent<Enemy.EnemySpawn>().kind = kind;
                marker.SetActive(true); // the figure takes the marker's place and name
                yield return null;
                GameObject body = GameObject.Find(label);
                Enemy.EnemyGun gun = body != null ? body.GetComponent<Enemy.EnemyGun>() : null;
                Enemy.DummyShooter shooter = body != null ? body.GetComponent<Enemy.DummyShooter>() : null;
                Animator animator = body != null ? body.GetComponent<Animator>() : null;
                if (gun == null || shooter == null || animator == null) { Record($"{kind}_spawn", false, "no armed figure"); if (body != null) Destroy(body); continue; }
                yield return BotClock.Wait(0.8f);
                // The right firearm: our stock model under the vendor root, and the pod gun (nine bores) for every power armour.
                bool stock = gun.UpperBody == 0 || FindDeep(gun.Model, "StockModel") != null;
                bool pod = FindDeep(gun.Model, "barrel_8") != null;
                bool armour = kind.StartsWith("power_armour");
                Record($"{kind}_firearm", stock && pod == armour, $"stock model {stock}, the pod gun {pod}, set {gun.UpperBody}, hold of {gun.HoldEntry?.weapon}");
                bool moves = MotionKinds.Contains(kind);
                string fit = Environment.GetEnvironmentVariable("GB_HOLD_FIT"); // "1": all; "rest": the low ready and the strike (not the aim); "strike": the strike only; "aim": the aim only
#if UNITY_EDITOR
                // The fit is editor code (EnemyGunFit.cs): a player has no RequestFit or FitLog, and ignores GB_HOLD_FIT.
                if (gun.UpperBody != 0 && (((fit == "1" || fit == "rest") && gun.HoldEntry != null && (gun.HasLeftGrip || shooter.CanMelee)) || (fit == "strike" && gun.HoldEntry != null && shooter.CanMelee && !shooter.Slaps)))
                {
                    // The search of the low ready and of the strike (EnemyGun.RunFit): it writes hold_offsets.asset.
                    gun.RequestFit(fit == "strike");
                    float wait0 = BotClock.Now;
                    while (gun.FitLog == null && BotClock.Now - wait0 < 20f) yield return null;
                    if (gun.FitLog == null) Record($"{kind}_fit", false, "no fit in 20 s");
                    Debug.Log($"[HoldsBot] FIT {kind}: {gun.FitLog}");
                    fitted = true;
                    yield return BotClock.Wait(0.3f);
                }
#endif
                yield return Views(kind, "rest", animator);
                if (gun.HasLeftGrip) yield return HandViews(kind, "rest", animator);
                Arms(kind, "rest", animator, gun);
                if (gun.HasLeftGrip && gun.HoldEntry != null)
                    Record($"{kind}_rest_lean", true, string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "INFORMATION ONLY: the chest's lean ahead at rest {0:0.0} deg; the low ready tilts with it {1} (from {2:0.0} deg)",
                        gun.ChestLean, gun.HoldEntry.restTilts, gun.HoldEntry.restLeanZero));
                if (moves) Clear(kind, "rest", animator, gun);
                yield return CableViews(kind, "rest", gun);
                if (moves)
                {
                    // The walk: she stands far ahead, he comes for her.
                    tank.Teleport(body.transform.position + body.transform.forward * 14f, 0f);
                    body.GetComponent<Enemy.SoldierBrain>()?.Alert("bot", callOthers: false);
                    Vector3 from = body.transform.position;
                    float w0 = BotClock.Now;
                    while (BotClock.Now - w0 < 8f && Vector3.Distance(from, body.transform.position) < 0.8f) yield return null;
                    yield return BotClock.Wait(0.3f);
                    yield return Views(kind, "walk", animator);
                    Arms(kind, "walk", animator, gun);
                    Clear(kind, "walk", animator, gun);
                }
                bool melee = shooter.WeaponKind == Enemy.DummyShooter.Weapon.Knife;
                // A gun that comes for her from afar aims on the way (the shield guard keeps his distance): wait for it first.
                float a0 = BotClock.Now;
                while (moves && !melee && BotClock.Now - a0 < 4f && !(shooter.HoldsSlot && shooter.CurrentAttack != Enemy.DummyShooter.Attack.Melee)) yield return null;
                if (!(shooter.HoldsSlot && (shooter.CurrentAttack == Enemy.DummyShooter.Attack.Melee) == melee))
                {
                    tank.Teleport(InFrontOn(body.transform, 6f), 0f); // round 502: on the floor, not past it
                    body.GetComponent<Enemy.SoldierBrain>()?.Alert("bot", callOthers: false);
                }
                float t0 = BotClock.Now, again = BotClock.Now;
                while (BotClock.Now - t0 < 30f && !(shooter.HoldsSlot && (shooter.CurrentAttack == Enemy.DummyShooter.Attack.Melee) == melee))
                {
                    if (!melee && BotClock.Now - again > 4f)
                    {
                        // He walked off to a firing spot: she stands in front of him again.
                        again = BotClock.Now;
                        tank.Teleport(InFrontOn(body.transform, 6f), 0f); // round 502: on the floor, not past it
                    }
                    yield return null;
                }
                if (!shooter.HoldsSlot)
                {
                    // Round 483: the state behind a miss (it failed in 2 of 4 runs of the shield guard).
                    var brain = body.GetComponent<Enemy.SoldierBrain>();
                    string why = $"shooter {shooter.Current}, attack {shooter.CurrentAttack}, brain {(brain != null ? brain.Current.ToString() : "-")} alerted {(brain != null && brain.Alerted)} engaged {(brain != null && brain.Engaged)}, " +
                                 $"her distance {Vector3.Distance(body.transform.position, tank.transform.position):0.0} m, shooters aiming {Enemy.ShooterScheduler.ActiveCount}, asleep {Enemy.FigureSleep.Asleep}; " +
                                 $"her at {tank.transform.position}, him at {body.transform.position} facing {body.transform.forward}, his spot {(brain != null ? brain.Spot.ToString() : "-")}, cover {(brain != null && brain.HeldCover != null ? brain.HeldCover.Position.ToString() : "none")}";
                    Record($"{kind}_aims", false, "no aim in 30 s; " + why);
                    Destroy(body); yield return null; continue;
                }
                yield return BotClock.Wait(melee ? 0.25f : 0.6f);
                if ((fit == "1" || fit == "aim") && gun.HasLeftGrip && !kind.StartsWith("power_armour"))
                {
                    // The search of the aim (the pod gun's aim stays: Bruno's picks of round 274).
                    float f0 = BotClock.Now;
#if UNITY_EDITOR
                    gun.RequestFit();
                    while (gun.FitLog == null && BotClock.Now - f0 < 20f) yield return null;
                    Debug.Log($"[HoldsBot] FIT {kind}: {gun.FitLog ?? "no aim"}");
#endif
                    yield return null;
                    yield return null;
                    while (!(shooter.HoldsSlot && shooter.CurrentAttack != Enemy.DummyShooter.Attack.Melee) && BotClock.Now - f0 < 40f) yield return null;
                    yield return BotClock.Wait(0.4f);
                }
                bool ok = MeasureHold(kind, gun, shooter, animator, melee, out string detail);
                if (!melee) detail += Fists(animator, gun);
                Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                float scale = Scale(animator);
                yield return Shot($"{kind}_aim_hands", hand.position + body.transform.right * 0.7f * scale + body.transform.forward * 0.15f * scale + Vector3.up * 0.1f * scale, hand.position);
                if (gun.HasLeftGrip)
                {
                    // The left hand on the gun, close (2026-11-18, the support grips): from his left, and from the front under it.
                    Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                    Vector3 r = body.transform.right, f = body.transform.forward;
                    yield return Shot($"{kind}_aim_left", leftHand.position + (-r * 0.45f + f * 0.12f + Vector3.up * 0.05f) * scale, leftHand.position);
                    yield return Shot($"{kind}_aim_left_under", leftHand.position + (f * 0.4f + r * 0.15f - Vector3.up * 0.2f) * scale, leftHand.position);
                }
                yield return Views(kind, "aim", animator);
                Arms(kind, "aim", animator, gun);
                if (moves) Clear(kind, "aim", animator, gun);
                Record($"{kind}_hold", ok, detail);
                yield return CableViews(kind, "aim", gun);
                if (!moves)
                {
                    // The low ready on the move (after the aim: the walk takes him off the lineup's place).
                    tank.Teleport(body.transform.position + body.transform.forward * 14f, 0f);
                    Vector3 from = body.transform.position;
                    float w0 = BotClock.Now;
                    // Every frame of the move, from 0.3 s after he lowers the gun (the raise's blend is gone) to the check's reading.
                    LateProbe probe = gun.HasLeftGrip ? body.AddComponent<LateProbe>() : null;
                    if (probe != null) { probe.Animator = animator; probe.Gun = gun; probe.Limit = MaxThrough * Scale(animator); }
                    float lowered = -1f;
                    while (BotClock.Now - w0 < 12f && (shooter.HoldsSlot || Vector3.Distance(from, body.transform.position) < 0.8f))
                    {
                        if (!shooter.HoldsSlot && lowered < 0f) lowered = BotClock.Now;
                        if (probe != null && lowered >= 0f && BotClock.Now - lowered > 0.3f) probe.Recording = true;
                        yield return null;
                    }
                    if (!shooter.HoldsSlot)
                    {
                        if (probe != null) probe.Recording = true;
                        yield return BotClock.Wait(0.3f);
                        yield return Views(kind, "walk", animator);
                        // The frame order: the check below reads the bones in the coroutine, after this frame's Update and before
                        // its animation. They still hold the last frame's whole pose (after EnemyGun's LateUpdate, 30): the
                        // probe (10000) read the same pose at the end of that frame.
                        if (probe != null) probe.Recording = false;
                        float now = Through(animator, gun, out string nowDeepest);
                        Lean(animator, out string leanNow);
                        Arms(kind, "walk", animator, gun);
                        if (probe != null)
                            // Every frame of the move against the same limit as the Arms check (2026-11-27): one reading after the
                            // shots landed on any phase of his run, so a forearm through the chest on a few frames passed or failed by chance.
                            // Round 730 (Bruno: "armour clipping is fine"): the power armour's plates overlap, so its depth is recorded and
                            // does not fail (the same exemption as the Arms check).
                            Record($"{kind}_walk_frames", probe.Frames > 0 && (probe.Over == 0 || kind.StartsWith("power_armour")), string.Format(System.Globalization.CultureInfo.InvariantCulture,
                                "{0} frames of the move after the lowered gun, {1} over {2:0.000} m; the deepest {3}; the lean ahead {4:0} to {5:0} deg; " +
                                "the check's reading (frame {6}): {7:0.000} m{8} at {9}; the end of frame {10} (after every LateUpdate): {11:0.000} m{12}",
                                probe.Frames, probe.Over, probe.Limit, probe.Worst, probe.MinLean, probe.MaxLean,
                                Time.frameCount, now, nowDeepest, leanNow, probe.LastFrame, probe.LastDepth, probe.LastDeepest));
                        yield return CableViews(kind, "walk", gun);
                    }
                    if (probe != null) Destroy(probe);
                }
                if (shooter.CanMelee && !shooter.Slaps)
                {
                    // The strike: she stands in his reach.
                    // Every frame from the wind-up to the end of the swing is checked (2026-11-17). One sample at 0.12 s
                    // plus the shots landed anywhere from 0.24 to 0.46 s into a 0.35 s swing, so it passed or failed by
                    // the frame time.
                    int swings = gun.MeleeSwings;
                    var strike = new StrikeSamples();
                    tank.Teleport(body.transform.position + body.transform.forward * 1.3f, 0f);
                    float s0 = BotClock.Now;
                    while (BotClock.Now - s0 < 12f && !(shooter.HoldsSlot && shooter.CurrentAttack == Enemy.DummyShooter.Attack.Melee && shooter.TelegraphProgress > 0.8f) && gun.MeleeSwings == swings) yield return null;
                    if (gun.MeleeSwings == swings)
                    {
                        // The raised pose, held for the shots: the game stands still.
                        float pace = Time.timeScale;
                        Time.timeScale = 0.01f;
                        yield return HandViews(kind, "windup", animator);
                        yield return Views(kind, "windup", animator);
                        Arms(kind, "windup", animator, gun);
                        Time.timeScale = pace;
                    }
                    while (BotClock.Now - s0 < 12f && gun.MeleeSwings == swings)
                    {
                        yield return null;
                        if (shooter.HoldsSlot && shooter.CurrentAttack == Enemy.DummyShooter.Attack.Melee)
                            strike.Add($"wind-up {shooter.TelegraphProgress:0.00}", ClearAt(animator, gun, out string d), d);
                    }
                    if (gun.MeleeSwings == swings) Record($"{kind}_strikes", false, "no strike in 12 s");
                    else
                    {
                        StartCoroutine(SampleSwing(strike, animator, gun));
                        var twists = new StrikeTwists();
                        StartCoroutine(SampleTwists(twists, animator, gun));
                        yield return BotClock.Wait(0.12f);
                        yield return Views(kind, "strike", animator);
                        yield return HandViews(kind, "strike", animator);
                        bool armsRead = Arms(kind, "strike", animator, gun, out bool armsOk, out string armsText);
                        while (!strike.Done || !twists.Done) yield return null;
                        Record($"{kind}_strike_clear", strike.Bad == 0, strike.Summary());
                        if (armsRead) Record($"{kind}_strike_arms", armsOk && twists.Ok, armsText + twists.Summary());
                    }
                }
                if (gun.Model != null && gun.Model.GetComponent<Enemy.GunCable>() != null)
                {
                    // The cable when the gun falls from his hands: it hangs from the pack, or the plug pops out.
                    gun.Drop();
                    // The test's drop lands on the floor (2026-11-27, Bruno: "Yes, fix the test"): the falling gun passes through
                    // his own colliders (the capsule, the ragdoll's bones). On his foot it came to rest about 0.17 m up in half
                    // the runs, the cable hung nearly straight and its lowest point was its own end. The game's drop stays as it is.
                    int ignored = IgnoreOwnBody(gun.Model, body);
                    // The test's drop lands in a set place (the first runs of the fix, 2026-11-27): the gun on its side, 0.15 m
                    // over the floor, under the cable's socket. Where it came to rest on its own, the plug stayed 0.17 to 0.29 m up
                    // and the pack's socket 1.3 m over it: 1.5 m of cable hung with too little slack to dip under its lower end, and
                    // too much to be taut (the check's two ways to pass). Under the socket the slack lies on the floor.
                    Enemy.GunCable laid = gun.Model.GetComponent<Enemy.GunCable>();
                    Rigidbody falling = gun.Model.GetComponent<Rigidbody>();
                    // Drop's push (AddForce, a velocity change) lands in the next physics step: the gun is laid after it.
                    yield return new WaitForFixedUpdate();
                    if (laid != null && laid.Socket != null && falling != null)
                    {
                        Vector3 under = laid.Socket.position;
                        under.y = body.transform.position.y + 0.15f;
                        falling.linearVelocity = Vector3.zero;
                        falling.angularVelocity = Vector3.zero;
                        // The barrel along his right, the gun on its left side (its up along his forward).
                        falling.position = under + body.transform.right * 0.1f;
                        falling.rotation = Quaternion.LookRotation(body.transform.right, body.transform.forward);
                        gun.Model.SetPositionAndRotation(falling.position, falling.rotation);
                        Physics.SyncTransforms();
                    }
                    yield return BotClock.Wait(2.5f);
                    Collider gunBox = gun.Model.GetComponent<Collider>();
                    float rest = gunBox != null ? gunBox.bounds.min.y - body.transform.position.y : float.NaN;
                    Enemy.GunCable dropped = gun.Model.GetComponent<Enemy.GunCable>();
                    float lowest = dropped != null && dropped.Joints != null ? dropped.Joints.Min(p => p.y) - body.transform.position.y : float.NaN;
                    Record($"{kind}_drop_rest", true, string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "INFORMATION ONLY: the gun's lowest point {0:0.000} m over his floor, the plug {3:0.000} m, the cable's lowest joint {1:0.000} m, the socket {4:0.000} m; {2} of his colliders ignored by the falling gun",
                        rest, lowest, ignored, dropped != null && dropped.Plug != null ? dropped.Plug.position.y - body.transform.position.y : float.NaN,
                        dropped != null && dropped.Socket != null ? dropped.Socket.position.y - body.transform.position.y : float.NaN));
                    yield return CableViews(kind, "drop", gun);
                }
                seen++;
                Destroy(body);
                yield return null;
            }
            Record("hands_seen", seen == lineup.Length, $"figures={seen} of {lineup.Length}");
        }

        /// <summary>
        /// Round 502: a point at this distance from him that has the floor (the NavMesh at his height): in front of him first, then
        /// around him. The point 6 m in front of him can lie past the test room's floor (the shield guard stands at cover and faces
        /// the wall): she fell to 40 m under the floor, his move went to her place under it, and guard_shield_aims failed in about
        /// half the runs (no aim in 30 s).
        /// </summary>
        private static Vector3 InFrontOn(Transform him, float metres)
        {
            foreach (float turn in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 135f, -135f, 180f })
            {
                Vector3 p = him.position + Quaternion.Euler(0f, turn, 0f) * him.forward * metres;
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 0.75f, UnityEngine.AI.NavMesh.AllAreas)
                    && Mathf.Abs(hit.position.y - him.position.y) < 0.5f) return hit.position;
            }
            return him.position + him.forward * metres;
        }

        /// <summary>The test's drop: the falling gun ignores every collider of its holder (his capsule, his ragdoll's bones). The count.</summary>
        private static int IgnoreOwnBody(Transform gunModel, GameObject holder)
        {
            if (gunModel == null || holder == null) return 0;
            int n = 0;
            foreach (Collider g in gunModel.GetComponentsInChildren<Collider>(true))
                foreach (Collider c in holder.GetComponentsInChildren<Collider>(true))
                {
                    if (c == g || c.transform.IsChildOf(gunModel)) continue;
                    Physics.IgnoreCollision(g, c, true);
                    n++;
                }
            return n;
        }

        /// <summary>
        /// The power cable of the laser rifle (T66, round 447): a chain of links from the plug to the pack on his back. The
        /// check: every joint is a number, no link stretches more than 10 % (15 % after the drop), the cable sags under its
        /// lower end or lies on the floor (after the drop it can also be taut), no joint is inside his torso. A shot from his right and behind.
        /// </summary>
        private IEnumerator CableViews(string kind, string phase, Enemy.EnemyGun gun)
        {
            Enemy.GunCable cable = gun != null && gun.Model != null ? gun.Model.GetComponent<Enemy.GunCable>() : null;
            if (cable == null) yield break;
            Vector3[] j = cable.Joints;
            if (j == null || j.Length != cable.Links + 1) { Record($"{kind}_cable_{phase}", false, $"joints {(j == null ? 0 : j.Length)} for {cable.Links} links"); yield break; }
            bool finite = j.All(p => !float.IsNaN(p.x) && !float.IsInfinity(p.x) && !float.IsNaN(p.y) && !float.IsInfinity(p.y) && !float.IsNaN(p.z) && !float.IsInfinity(p.z));
            float worst = 0f, length = 0f;
            int worstLink = 0;
            for (int i = 0; i < cable.Links; i++)
            {
                float d = Vector3.Distance(j[i], j[i + 1]);
                length += d;
                float off = Mathf.Abs(d / cable.LinkLength - 1f);
                if (off > worst) { worst = off; worstLink = i; }
            }
            float lowest = j.Min(p => p.y), lowEnd = Mathf.Min(j[0].y, j[j.Length - 1].y);
            float inside = 0f;
            if (cable.TorsoLow != null && cable.TorsoHigh != null)
            {
                Vector3 a = cable.TorsoLow.position, ab = cable.TorsoHigh.position - a;
                for (int i = 1; i < j.Length - 1; i++)
                {
                    Vector3 c = a + ab * Mathf.Clamp01(Vector3.Dot(j[i] - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                    inside = Mathf.Max(inside, cable.TorsoRadius - Vector3.Distance(j[i], c));
                }
            }
            // Under its ends, or on his floor. After the drop a taut cable also passes (the gun lies as far off as the cable reaches).
            bool taut = Vector3.Distance(j[0], j[j.Length - 1]) > 0.95f * cable.Links * cable.LinkLength;
            bool sags = lowest < lowEnd - 0.03f || lowest < gun.transform.position.y + 0.06f || (phase == "drop" && taut);
            bool ok = finite && worst < (phase == "drop" ? 0.15f : 0.10f) && sags && inside < 0.02f && cable.Socket != null;
            Record($"{kind}_cable_{phase}", ok, string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0} links of {1:0.000} m, along the joints {2:0.00} m, the worst stretch {3:0.0} % (link {9}, link 0 at the plug), the lowest joint {4:0.00} m (the lower end {5:0.00} m), {6:0.0} cm inside the torso at most, plug {7}, socket {8}",
                cable.Links, cable.LinkLength, length, worst * 100f, lowest, lowEnd, Mathf.Max(0f, inside) * 100f, cable.Released ? "OUT" : "in", cable.Socket != null ? "on the pack" : "NONE", worstLink));
            Vector3 mid = j[j.Length / 2];
            Vector3 r = gun.transform.right, f = gun.transform.forward;
            if (cable.Socket != null) { Transform pack = cable.Socket.parent; r = pack.right; f = pack.forward; }
            yield return Shot($"{kind}_{phase}_cable", mid + (r * 1.1f - f * 1.0f + Vector3.up * 0.35f), mid);
        }

        /// <summary>The kinds the lineup also shows walking and striking (the shield and the knife, Bruno 2026-11-17: "Yes, fix them first").</summary>
        public static readonly HashSet<string> MotionKinds = new HashSet<string> { "guard_shield", "soldier_shield", "labworker_knife" };

        /// <summary>
        /// Nothing cuts through the body: no point of his head, chest or right arm (and the gun) inside the shield's box
        /// (1 cm margin), and no point of the right arm or the knife across his face (a box ahead of the head, 0.12 m
        /// each side, 0.15 m up and down, 0.45 m forward, in a 1.8 m man).
        /// </summary>
        private void Clear(string kind, string moment, Animator animator, Enemy.EnemyGun gun)
        {
            bool ok = ClearAt(animator, gun, out string detail);
            Record($"{kind}_{moment}_clear", ok, detail);
        }

        /// <summary>The strike's samples: each frame's phase and verdict, the first and the worst cut.</summary>
        private sealed class StrikeSamples
        {
            public int Count, Bad;
            public bool Done;
            private string firstBad, lastGood = "";
            private float minPhase = float.MaxValue, maxPhase = float.MinValue;

            public void Add(string phase, bool ok, string detail)
            {
                Count++;
                if (ok) { lastGood = detail; return; }
                Bad++;
                if (firstBad == null) firstBad = $"{phase}: {detail}";
            }

            public void Swing(float phase) { minPhase = Mathf.Min(minPhase, phase); maxPhase = Mathf.Max(maxPhase, phase); }

            public string Summary()
            {
                string range = maxPhase >= minPhase ? $", swing {minPhase:0.00} to {maxPhase:0.00}" : "";
                return Bad == 0
                    ? $"{Count} frames clear{range}; last: {lastGood}"
                    : $"{Bad} of {Count} frames cut{range}; first at {firstBad}";
            }
        }

        /// <summary>Checks every frame of the swing, from its start to its end (EnemyGun.SwingPhase 0 to 1), then the next frame.</summary>
        private IEnumerator SampleSwing(StrikeSamples strike, Animator animator, Enemy.EnemyGun gun)
        {
            while (animator != null && gun != null)
            {
                float phase = gun.SwingPhase;
                strike.Swing(phase);
                strike.Add($"swing {phase:0.00}", ClearAt(animator, gun, out string d), d);
                if (phase >= 1f) break;
                yield return null;
            }
            strike.Done = true;
        }

        /// <summary>The worst twist muscle of both arms on every frame of a strike, the way back included.</summary>
        private sealed class StrikeTwists
        {
            public bool Done;
            public int Count;
            private float worst;
            private string worstName = "", worstAt = "";
            public bool Ok => Mathf.Abs(worst) <= MaxMuscle;

            public void Add(string name, float value, float phase)
            {
                if (Mathf.Abs(value) <= Mathf.Abs(worst)) return;
                worst = value;
                worstName = name;
                worstAt = phase.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            }

            public string Summary() => string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "; every frame of the swing and the way back ({0}): the worst twist {1} {2:0.00}{3} at swing {4}",
                Count, worstName, worst, Ok ? "" : "!", worstAt);
        }

        /// <summary>
        /// The twist muscles on every frame from the swing's start until the strike pose is gone (2026-11-26). The one
        /// reading of the Arms check falls after the shots, so the frame time moved it on or off the peak: the vendor punch
        /// under the fitted strike twisted the left upper arm to 1.53 at the end of the swing, and the check saw 1.13 or 1.44.
        /// </summary>
        private IEnumerator SampleTwists(StrikeTwists twists, Animator animator, Enemy.EnemyGun gun)
        {
            var pose = new HumanPose();
            var muscles = new List<(string name, int index)>();
            foreach (string side in new[] { "Right", "Left" })
                foreach (string muscle in ArmMuscles)
                    if (muscle.Contains("Twist"))
                    {
                        int index = Array.IndexOf(HumanTrait.MuscleName, side + " " + muscle);
                        if (index >= 0) muscles.Add((side + " " + muscle, index));
                    }
            Enemy.EnemyShield strap = animator.GetComponent<Enemy.EnemyShield>();
            float last = gun.SwingPhase, t0 = Time.realtimeSinceStartup;
            // The strike's weight falls at 6 a second after the swing (EnemyGun.StrikeRate): gone at swing 1.48.
            while (last < 1.6f && Time.realtimeSinceStartup - t0 < 5f)
            {
                yield return null;
                if (animator == null || gun == null) break;
                // Here the bones hold the last frame's whole pose (after its LateUpdate), so it belongs to the last phase.
                using (var handler = new HumanPoseHandler(animator.avatar, animator.transform)) handler.GetHumanPose(ref pose);
                foreach ((string name, int index) in muscles)
                    if (!(name.StartsWith("Left") && strap != null && strap.IsUp)) twists.Add(name, pose.muscles[index], last);
                twists.Count++;
                last = gun.SwingPhase;
            }
            twists.Done = true;
        }

        private readonly Dictionary<Animator, Vector3> headForward = new Dictionary<Animator, Vector3>(); // the face's line in the head bone, from his rest

        private bool ClearAt(Animator animator, Enemy.EnemyGun gun, out string detail)
        {
            float s = Scale(animator);
            Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
            var body = new List<(string, Vector3)>();
            foreach (var b in new[] { HumanBodyBones.Head, HumanBodyBones.Neck, HumanBodyBones.UpperChest, HumanBodyBones.Chest, HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm })
                if (B(b) != null) body.Add((b.ToString(), B(b).position));
            Transform ru = B(HumanBodyBones.RightUpperArm), rl = B(HumanBodyBones.RightLowerArm), rh = B(HumanBodyBones.RightHand);
            var arm = new List<(string, Vector3)>();
            for (int i = 0; i <= 4; i++) arm.Add(($"right upper arm {i}", Vector3.Lerp(ru.position, rl.position, i / 4f)));
            for (int i = 0; i <= 4; i++) arm.Add(($"right forearm {i}", Vector3.Lerp(rl.position, rh.position, i / 4f)));
            if (gun.Model != null) arm.Add(("gun", gun.Model.position));
            if (gun.Muzzle != null) arm.Add(("muzzle", gun.Muzzle.position));
            if (gun.Model != null && gun.Muzzle != null) arm.Add(("blade middle", Vector3.Lerp(gun.Model.position, gun.Muzzle.position, 0.5f)));
            var cuts = new List<string>();
            Enemy.EnemyShield shield = animator.GetComponent<Enemy.EnemyShield>();
            MeshFilter face = shield != null && shield.Model != null && shield.Model.gameObject.activeInHierarchy ? shield.Model.GetComponentInChildren<MeshFilter>() : null;
            if (face != null && face.sharedMesh != null)
            {
                Bounds box = face.sharedMesh.bounds;
                foreach (var (name, point) in body.Concat(arm))
                {
                    Vector3 local = face.transform.InverseTransformPoint(point);
                    Vector3 margin = new Vector3(0.01f / Mathf.Max(1e-4f, face.transform.lossyScale.x), 0.01f / Mathf.Max(1e-4f, face.transform.lossyScale.y), 0.01f / Mathf.Max(1e-4f, face.transform.lossyScale.z));
                    Bounds grown = box;
                    grown.Expand(margin * 2f);
                    if (grown.Contains(local)) cuts.Add("shield/" + name);
                }
            }
            Transform head = B(HumanBodyBones.Head);
            if (gun.UpperBody == 0 && head != null) // the knife
            {
                Vector3 forward = Vector3.ProjectOnPlane(animator.transform.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, forward);
                // The turns of his head and chest from his root (a cut by the turned body, not by the arm, shows here).
                if (!headForward.TryGetValue(animator, out Vector3 headLocal))
                    headForward[animator] = headLocal = Quaternion.Inverse(head.rotation) * forward; // the first check: rest, the head ahead
                Transform lu = B(HumanBodyBones.LeftUpperArm);
                float headYaw = Vector3.SignedAngle(forward, Vector3.ProjectOnPlane(head.rotation * headLocal, Vector3.up), Vector3.up);
                float chestYaw = lu != null ? Vector3.SignedAngle(forward, Vector3.Cross(Vector3.ProjectOnPlane(ru.position - lu.position, Vector3.up), Vector3.up), Vector3.up) : 0f;
                string turns = string.Format(System.Globalization.CultureInfo.InvariantCulture, " [head {0:0} deg, chest {1:0} deg from his front]", headYaw, chestYaw);
                foreach (var (name, point) in arm)
                {
                    Vector3 d = point - head.position;
                    if (Mathf.Abs(Vector3.Dot(d, right)) < 0.12f * s && Vector3.Dot(d, forward) > 0f && Vector3.Dot(d, forward) < 0.45f * s && Mathf.Abs(d.y) < 0.15f * s)
                        cuts.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "face/{0} (right {1:0.00}, ahead {2:0.00}, up {3:0.00} m)",
                            name, Vector3.Dot(d, right), Vector3.Dot(d, forward), d.y) + turns);
                }
            }
            string armNote = "";
            bool held = true;
            if (shield != null && shield.HasPoints && shield.IsUp)
            {
                // The shield on the forearm: the left wrist on the handle, the forearm through the strap.
                Transform lh = B(HumanBodyBones.LeftHand), ll = B(HumanBodyBones.LeftLowerArm);
                float grip = Vector3.Distance(lh.position, shield.HandAt);
                Vector3 along = lh.position - ll.position;
                float t = Mathf.Clamp01(Vector3.Dot(shield.ForearmAt - ll.position, along) / Mathf.Max(1e-6f, along.sqrMagnitude));
                float strap = Vector3.Distance(shield.ForearmAt, ll.position + along * t);
                held = grip < 0.03f * s && strap < 0.08f * s;
                armNote = $"; left wrist {grip:0.000} m from the handle, forearm {strap:0.000} m from the strap";
                // With finger bones: the palm against the shield (the palm side from the index and little knuckles).
                Transform mid = B(HumanBodyBones.LeftMiddleProximal), idx = B(HumanBodyBones.LeftIndexProximal), lit = B(HumanBodyBones.LeftLittleProximal);
                if (mid != null && idx != null && lit != null)
                {
                    Vector3 fingerLine = (mid.position - lh.position).normalized;
                    Vector3 palm = Vector3.Cross(idx.position - lit.position, fingerLine).normalized;
                    armNote += string.Format(System.Globalization.CultureInfo.InvariantCulture, ", palm {0:0} deg off the shield",
                        Vector3.Angle(palm, shield.Frame * Vector3.forward));
                }
            }
            detail = (cuts.Count == 0 ? "nothing through the body or across the face" : string.Join(", ", cuts)) + armNote;
            return cuts.Count == 0 && held;
        }

        /// <summary>
        /// Where the gloves sit on the gun (2026-11-17, Bruno: "both hands need to go lower"): the skinned vertices of each
        /// hand (weight over half on the hand bone), in the gun's frame (x right, y up, z along the barrel). The right
        /// fist from the gun's root (the grip), the left one from leftHandIK (the support point): the top and the bottom
        /// of each fist, in metres.
        /// </summary>
        private static string Fists(Animator animator, Enemy.EnemyGun gun)
        {
            if (gun.Model == null) return "";
            var sb = new StringBuilder();
            foreach (var (bone, label, from) in new[] { (HumanBodyBones.RightHand, "right fist", gun.Model), (HumanBodyBones.LeftHand, "left fist", FindDeep(gun.Model, "leftHandIK")) })
            {
                Transform hand = animator.GetBoneTransform(bone);
                if (hand == null || from == null) continue;
                float top = float.MinValue, bottom = float.MaxValue, knuckles = float.MinValue;
                float wristAlong = (Quaternion.Inverse(gun.Model.rotation) * (hand.position - from.position)).z;
                int n = 0;
                foreach (SkinnedMeshRenderer smr in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    int index = Array.IndexOf(smr.bones, hand);
                    if (index < 0 || smr.sharedMesh == null) continue;
                    var baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    Vector3[] v = baked.vertices;
                    BoneWeight[] w = smr.sharedMesh.boneWeights;
                    for (int i = 0; i < v.Length && i < w.Length; i++)
                    {
                        float weight = w[i].boneIndex0 == index ? w[i].weight0 : w[i].boneIndex1 == index ? w[i].weight1 : w[i].boneIndex2 == index ? w[i].weight2 : w[i].boneIndex3 == index ? w[i].weight3 : 0f;
                        if (weight < 0.5f) continue;
                        Vector3 local = Quaternion.Inverse(gun.Model.rotation) * (smr.transform.TransformPoint(v[i]) - from.position);
                        top = Mathf.Max(top, local.y);
                        if (local.z > wristAlong + 0.03f) knuckles = Mathf.Max(knuckles, local.y); // ahead of the wrist: the fingers, not the cuff
                        bottom = Mathf.Min(bottom, local.y);
                        n++;
                    }
                    Destroy(baked);
                }
                if (n > 0) sb.Append(string.Format(System.Globalization.CultureInfo.InvariantCulture, "; {0} top {1:+0.000;-0.000} (ahead of the wrist {3:+0.000;-0.000}) bottom {2:+0.000;-0.000} m", label, top, bottom, knuckles));
            }
            return sb.ToString();
        }

        /// <summary>The arm's muscles that a twisted hold breaks (HumanTrait names), with the side in front.</summary>
        private static readonly string[] ArmMuscles =
        {
            "Arm Down-Up", "Arm Front-Back", "Arm Twist In-Out", "Forearm Stretch", "Forearm Twist In-Out", "Hand Down-Up", "Hand In-Out",
        };

        /// <summary>
        /// The arms against a human body (Bruno, 2026-11-24: "one of his arms twisted into a weird shape"): the Humanoid
        /// muscles of both arms (a value past 1 is past the joint's limit), the elbow's height from its shoulder, the bend
        /// of the wrist, the left wrist's gap on a two-hand gun. The old checks looked at the hands in the aim only: the
        /// rifle's low ready had its elbow over the shoulder and passed.
        /// </summary>
        private void Arms(string kind, string moment, Animator animator, Enemy.EnemyGun gun)
        {
            if (Arms(kind, moment, animator, gun, out bool pass, out string text)) Record($"{kind}_{moment}_arms", pass, text);
        }

        /// <summary>The reading of Arms without its record (the strike adds every frame of the swing to it). False: no reading.</summary>
        private bool Arms(string kind, string moment, Animator animator, Enemy.EnemyGun gun, out bool pass, out string result)
        {
            pass = false;
            result = "";
            if (gun.Model == null || gun.UpperBody == 0) return false;
            float s = Scale(animator);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            bool ok = true;
            var pose = new HumanPose();
            using (var handler = new HumanPoseHandler(animator.avatar, animator.transform)) handler.GetHumanPose(ref pose);
            foreach (string side in new[] { "Right", "Left" })
            {
                Transform upper = animator.GetBoneTransform(side == "Right" ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
                Transform lower = animator.GetBoneTransform(side == "Right" ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
                Transform hand = animator.GetBoneTransform(side == "Right" ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
                Transform knuckle = animator.GetBoneTransform(side == "Right" ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
                float lift = lower.position.y - upper.position.y;
                float bend = knuckle != null ? Vector3.Angle(hand.position - lower.position, knuckle.position - hand.position) : 0f;
                text.Append(string.Format(inv, "{0}: elbow {1:+0.000;-0.000} m from the shoulder, wrist bend {2:0} deg,", side, lift, bend));
                bool raised = side == "Left" && moment == "windup"; // the hand on a raised gun is at the height of the shoulder
                if (lift > (raised ? 0.04f : MaxElbowLift) * s || bend > MaxBend) ok = false;
                foreach (string muscle in ArmMuscles)
                {
                    int index = Array.IndexOf(HumanTrait.MuscleName, side + " " + muscle);
                    if (index < 0) continue;
                    float v = pose.muscles[index];
                    // The hand's own muscles show only: their zero is not the straight wrist on our rigs (the bend checks it).
                    // The shield's forearm lies on its strap (EnemyShield): its own matter, it shows only.
                    Enemy.EnemyShield strap = animator.GetComponent<Enemy.EnemyShield>();
                    bool past = muscle.Contains("Twist") && Mathf.Abs(v) > MaxMuscle && !(side == "Left" && strap != null && strap.IsUp);
                    if (past) ok = false;
                    text.Append(string.Format(inv, " {0} {1:0.00}{2}", muscle, v, past ? "!" : ""));
                }
                text.Append("; ");
            }
            if (gun.HasLeftGrip && gun.FreeHandTo == null)
            {
                if (gun.LeftGripGap > 0.03f * s) ok = false;
                text.Append(string.Format(inv, "left wrist {0:0.000} m off the gun", gun.LeftGripGap));
            }
            Vector4 twists = gun.Twists;
            text.Append(string.Format(inv, "; twist wrist/elbow R {0:0}/{1:0} L {2:0}/{3:0} deg", twists.x, twists.y, twists.z, twists.w));
            Transform ru = animator.GetBoneTransform(HumanBodyBones.RightUpperArm), lu = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform rh = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Vector3 forward = Vector3.ProjectOnPlane(animator.transform.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, forward);
            Vector3 w = rh.position - ru.position, m = gun.Muzzle != null ? gun.Muzzle.forward : gun.Model.forward;
            text.Append(string.Format(inv, "; right wrist from its shoulder: right {0:0.000} up {1:0.000} ahead {2:0.000} m; barrel down {3:0} deg, left {4:0} deg",
                Vector3.Dot(w, right), w.y, Vector3.Dot(w, forward), -Mathf.Asin(Mathf.Clamp(m.y, -1f, 1f)) * Mathf.Rad2Deg,
                -Vector3.SignedAngle(forward, Vector3.ProjectOnPlane(m, Vector3.up), Vector3.up)));
            float depth = Through(animator, gun, out string deepest);
            if (depth > MaxThrough * s && !kind.StartsWith("power_armour")) ok = false; // the armour's plates overlap: the reading shows only
            text.Append(string.Format(inv, "; through the trunk {0:0.000} m{1}", depth, deepest));
            pass = ok;
            result = text.ToString();
            return true;
        }

        private static readonly HumanBodyBones[] Trunk =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
        };

        /// <summary>
        /// How deep the gun and the lower arms go into the trunk (the skin of the hips, the spine, the neck and the head), in
        /// metres: the point against the nearest trunk vertex and its normal. 0: all of it is outside.
        /// </summary>
        private static float Through(Animator animator, Enemy.EnemyGun gun, out string deepest)
        {
            deepest = "";
            var skinAt = new List<Vector3>();
            var skinOut = new List<Vector3>();
            foreach (SkinnedMeshRenderer smr in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.sharedMesh == null) continue;
                var trunk = new HashSet<int>();
                for (int i = 0; i < smr.bones.Length; i++)
                    foreach (HumanBodyBones b in Trunk)
                        if (smr.bones[i] != null && smr.bones[i] == animator.GetBoneTransform(b)) trunk.Add(i);
                if (trunk.Count == 0) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                Vector3[] v = baked.vertices, n = baked.normals;
                BoneWeight[] bw = smr.sharedMesh.boneWeights;
                for (int i = 0; i < v.Length && i < bw.Length && i < n.Length; i++)
                {
                    float share = (trunk.Contains(bw[i].boneIndex0) ? bw[i].weight0 : 0f) + (trunk.Contains(bw[i].boneIndex1) ? bw[i].weight1 : 0f)
                                + (trunk.Contains(bw[i].boneIndex2) ? bw[i].weight2 : 0f) + (trunk.Contains(bw[i].boneIndex3) ? bw[i].weight3 : 0f);
                    if (share < 0.7f) continue;
                    skinAt.Add(smr.transform.TransformPoint(v[i]));
                    skinOut.Add(smr.transform.TransformDirection(n[i]));
                }
                Destroy(baked);
            }
            if (skinAt.Count == 0) return 0f;
            var points = new List<(string, Vector3)>();
            foreach (MeshFilter mf in gun.Model.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                Vector3[] v = mf.sharedMesh.vertices;
                int step = Mathf.Max(1, v.Length / 150);
                for (int i = 0; i < v.Length; i += step) points.Add(("gun", mf.transform.TransformPoint(v[i])));
            }
            foreach (string side in new[] { "Right", "Left" })
            {
                Transform lower = animator.GetBoneTransform(side == "Right" ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
                Transform hand = animator.GetBoneTransform(side == "Right" ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
                Transform knuckle = animator.GetBoneTransform(side == "Right" ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
                for (int i = 1; i <= 4; i++) points.Add((side + $" forearm {i}/4", Vector3.Lerp(lower.position, hand.position, i / 4f)));
                if (knuckle != null) points.Add((side + " knuckles", knuckle.position));
            }
            float worst = 0f;
            foreach (var (name, point) in points)
            {
                int nearest = 0;
                float best = float.MaxValue;
                for (int i = 0; i < skinAt.Count; i++)
                {
                    float d = (skinAt[i] - point).sqrMagnitude;
                    if (d < best) { best = d; nearest = i; }
                }
                float inside = -Vector3.Dot(point - skinAt[nearest], skinOut[nearest]);
                if (inside > worst && inside < 0.25f) { worst = inside; deepest = $" ({name})"; }
            }
            return worst;
        }

        private const float MaxThrough = 0.03f;    // metres, a 1.8 m man: the gun and the forearms against the vest, PROPOSED

        private const float MaxElbowLift = -0.08f; // metres, a 1.8 m man: the elbow hangs under the shoulder, PROPOSED
        private const float MaxBend = 50f;         // degrees at the wrist, PROPOSED
        private const float MaxMuscle = 1.15f;     // of the joint's human limit, PROPOSED

        /// <summary>The figure's height against a 1.8 m man (the power armour stands 2.9 m).</summary>
        private static float Scale(Animator animator)
        {
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            return head != null ? Mathf.Max(0.5f, (head.position.y - animator.transform.position.y) / 1.62f) : 1f;
        }

        private bool fitted;

        /// <summary>The two hands close: the right one from his right, the left one from his left (the cuffs show a wrung wrist).</summary>
        private IEnumerator HandViews(string kind, string moment, Animator animator)
        {
            Transform t = animator.transform, rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand), leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            float s = Scale(animator);
            if (s > 1.3f) s *= 1.8f; // the gauntlets and the pod gun fill the frame of a glove
            yield return Shot($"{kind}_{moment}_hands", rightHand.position + (t.right * 0.65f + t.forward * 0.25f + Vector3.up * 0.1f) * s, rightHand.position);
            yield return Shot($"{kind}_{moment}_left", leftHand.position + (-t.right * 0.5f + t.forward * 0.4f + Vector3.up * 0.15f) * s, leftHand.position);
        }

        private IEnumerator Views(string kind, string moment, Animator animator)
        {
            Transform t = animator.transform;
            float s = Scale(animator);
            Vector3 chest = t.position + Vector3.up * 1.3f * s;
            yield return Shot($"{kind}_{moment}_side", chest + t.right * 2.1f * s + Vector3.up * 0.1f * s, chest);
            yield return Shot($"{kind}_{moment}_front", chest + t.forward * 2.2f * s + t.right * 0.9f * s + Vector3.up * 0.2f * s, chest);
            if (!kind.Contains("knife")) // from above on his left: the game's cameras (Bruno's shot of the twisted arm, 2026-11-24)
                yield return Shot($"{kind}_{moment}_above", chest + (-t.right * 1.2f + t.forward * 0.6f + Vector3.up * 1.3f) * s, chest);
            Enemy.EnemyShield shield = animator.GetComponent<Enemy.EnemyShield>();
            if (shield != null && shield.HasPoints && shield.IsUp) // the hand on the handle, from over his left shoulder
                yield return Shot($"{kind}_{moment}_shieldarm", shield.Grip - t.right * 0.9f * s - t.forward * 0.5f * s + Vector3.up * 0.55f * s, shield.Grip);
        }

        /// <summary>
        /// The hold against Invector's grip on the same gun (HoldOffsets): the right hand's turn from the grip and the gun's
        /// gap from it, the left hand's turn and gap on leftHandIK (two hands), the barrel against the line to the aim point.
        /// The knife: the blade against the forearm's line, and the handle against the palm.
        /// </summary>
        private static bool MeasureHold(string kind, Enemy.EnemyGun gun, Enemy.DummyShooter shooter, Animator animator, bool melee, out string detail)
        {
            Transform right = animator.GetBoneTransform(HumanBodyBones.RightHand), fore = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform model = gun.Model, muzzle = gun.Muzzle != null ? gun.Muzzle : gun.Model;
            var text = new StringBuilder();
            float palmAngle = gun.TryHandFrame(true, out Vector3 fingers, out Vector3 palm) ? Vector3.Angle(palm, model.position - right.position) : -1f;
            string classId = Enemy.HoldOffsets.ClassOf(animator);
            Enemy.HoldOffsets set = Enemy.HoldOffsets.Load();
            if (melee)
            {
                // The knife against Invector's sword grip (HoldOffsets, upper body 0): the grip point and the blade's line.
                Enemy.HoldOffsets.Entry sword = set != null ? set.Find(classId, 0) : null;
                Transform gripPoint = FindDeep(model, "grip") ?? model;
                float forearm = Vector3.Angle(muzzle.position - gripPoint.position, right.position - fore.position);
                text.Append($"blade to forearm {forearm:0.0} deg, handle {Vector3.Distance(gripPoint.position, right.position):0.000} m from the wrist");
                if (sword == null) { detail = text.Append("; no Invector sword grip measured").ToString(); return false; }
                float length = Vector3.Distance(right.position, fore.position);
                Vector3 wantGrip = right.position + right.rotation * sword.gripOffset * length;
                Vector3 wantBlade = right.rotation * sword.GripRotation * Vector3.forward;
                float bladeTurn = Vector3.Angle(muzzle.position - gripPoint.position, wantBlade), gripGap = Vector3.Distance(gripPoint.position, wantGrip);
                text.Append($"; blade {bladeTurn:0.0} deg from Invector's sword, grip {gripGap:0.000} m off it, blade {Vector3.Distance(gripPoint.position, muzzle.position):0.00} m");
                detail = text.ToString();
                return bladeTurn < 5f && gripGap < 0.02f;
            }
            Enemy.HoldOffsets.Entry entry = gun.HoldEntry ?? (set != null ? set.Find(classId, gun.UpperBody) : null);
            float aim = Vector3.Angle(muzzle.forward, shooter.AimPoint - muzzle.position);
            text.Append($"{classId} set {gun.UpperBody}, clip hold {gun.ClipHold}; barrel to the aim {aim:0.0} deg, the chest turned {gun.AimTurn:0.0} deg to it; palm to the grip {palmAngle:0.0} deg");
            if (entry == null) { detail = text.Append("; no Invector grip measured (HoldCalibration)").ToString(); return false; }
            float foreLength = Vector3.Distance(right.position, fore.position);
            Vector3 grip = right.position + right.rotation * entry.gripOffset * foreLength + model.rotation * entry.tuneGripOffset;
            float turnRight = Quaternion.Angle(right.rotation, model.rotation * Quaternion.Inverse(entry.GripRotation));
            float gapRight = Vector3.Distance(model.position, grip);
            text.Append($"; right hand {turnRight:0.0} deg from {(entry.gripFingers != null && entry.gripFingers.Length > 0 ? "our own finger grip" : "Invector's grip")}, gun {gapRight:0.000} m off it");
            if (entry.gripFingers != null && entry.gripFingers.Length > 0) text.Append($", the wrist bend {gun.WristBend:0} deg");
            bool ok = turnRight < 10f && gapRight < 0.03f && aim < 6f;
            Transform leftIK = FindDeep(model, "leftHandIK");
            if (leftIK != null && gun.FreeHandTo == null)
            {
                // A two-hand pistol with no support grip of its own (EnemyGun.SharedCup, 2026-12-13) puts the left hand in the lab worker's
                // cup, not on leftHandIK and the class's leftOffset and leftEuler (never measured for its pistol): the hand against the cup.
                bool cup = gun.SharedSupportCup;
                float turnLeft = Quaternion.Angle(left.rotation, cup ? gun.LeftHandGoal : entry.LeftHand(leftIK.rotation));
                float gapLeft = Vector3.Distance(left.position, cup ? gun.LeftWristAt : leftIK.position + model.rotation * (entry.leftOffset + entry.tuneLeftOffset));
                text.Append($"; left hand {turnLeft:0.0} deg from {(cup ? "the shared cup" : "the grip on leftHandIK")}, wrist {gapLeft:0.000} m off it");
                if (cup) text.Append($" ({gun.CupElbowLog})");
                Transform li = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal), lm = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal), ll = animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
                if (li != null && lm != null && ll != null)
                {
                    Vector3 leftPalm = Vector3.Cross(li.position - ll.position, lm.position - left.position).normalized;
                    Quaternion toModel = Quaternion.Inverse(model.rotation);
                    text.Append($", the left palm {(toModel * leftPalm).ToString("F2")} and fingers {(toModel * (lm.position - left.position).normalized).ToString("F2")} in the gun's axes");
                }
                ok &= turnLeft < 30f && gapLeft < 0.03f;
            }
            else text.Append("; one hand");
            detail = text.ToString();
            return ok;
        }

        /// <summary>
        /// Where the support hand and the forend (the vendor shotgun's "pump" mesh) lie along the barrel, in metres from the
        /// gun's grip point (leftHandIK), for the log: the pump's two ends, the left wrist and the left hand's middle.
        /// </summary>
        private static string Along(Enemy.EnemyGun gun, Animator body)
        {
            Transform grip = FindDeep(gun.Model, "leftHandIK"), muzzle = FindDeep(gun.Model, "muzzle"), pump = FindDeep(gun.Model, "pump");
            Transform wrist = body.GetBoneTransform(HumanBodyBones.LeftHand);
            if (grip == null || wrist == null) return "no grip point";
            Vector3 axis = muzzle != null ? (muzzle.position - gun.Model.position).normalized : gun.Model.forward;
            var text = new StringBuilder();
            MeshFilter mesh = pump != null ? pump.GetComponent<MeshFilter>() : null;
            if (mesh != null && mesh.sharedMesh != null)
            {
                Bounds b = mesh.sharedMesh.bounds;
                float lo = float.MaxValue, hi = float.MinValue;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    float a = Vector3.Dot(pump.TransformPoint(corner) - grip.position, axis);
                    lo = Mathf.Min(lo, a); hi = Mathf.Max(hi, a);
                }
                text.Append($"pump {lo:0.000} to {hi:0.000} m, ");
            }
            Transform knuckle = body.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            text.Append($"left wrist {Vector3.Dot(wrist.position - grip.position, axis):0.000} m");
            if (knuckle != null) text.Append($", left knuckles {Vector3.Dot(knuckle.position - grip.position, axis):0.000} m");
            return text.ToString();
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>The same through a camera of its own at the place, looking at the point (a close look at a screen).</summary>
        private IEnumerator Shot(string moment, Vector3 from, Vector3 at)
        {
            Camera main = Camera.main;
            var obj = new GameObject("[ShotCamera]");
            Camera cam = obj.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = 50f;
            obj.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            cam.enabled = false;
            yield return Shot(moment, cam);
            Destroy(obj);
        }

        private IEnumerator Shot(string moment, Camera own = null)
        {
            shotIndex++;
            yield return null; // not WaitForEndOfFrame: it never comes in a batch run
            Camera cam = own != null ? own : Camera.main;
            if (cam == null) yield break;
            var canvases = new List<Canvas>();
            if (SubtitleUI.Instance != null) canvases.Add(SubtitleUI.Instance.GetComponent<Canvas>());
            GlorifiedBody.UI.PlayerHud hud = FindFirstObjectByType<GlorifiedBody.UI.PlayerHud>();
            Canvas hudCanvas = hud != null ? hud.GetComponentInChildren<Canvas>() : null;
            if (hudCanvas != null) canvases.Add(hudCanvas);
            var old = canvases.Select(c => (c.renderMode, c.worldCamera, c.planeDistance)).ToList();
            foreach (Canvas c in canvases)
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.05f;
            }
            Canvas.ForceUpdateCanvases();
            try
            {
                ShotRenderer.Render(cam, Path.Combine(BotArgs.RunDir, "shots", $"holds_{shotIndex:00}_{moment}.png"), useTargetTexture: true);
            }
            finally
            {
                for (int i = 0; i < canvases.Count; i++)
                {
                    canvases[i].renderMode = old[i].renderMode;
                    canvases[i].worldCamera = old[i].worldCamera;
                    canvases[i].planeDistance = old[i].planeDistance;
                }
            }
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
#if UNITY_EDITOR
            if (fitted) UnityEditor.AssetDatabase.SaveAssetIfDirty(Enemy.HoldOffsets.Load());
#endif
            if (padDriver != null) { GameInput.ClearBotSource(padDriver.Pad); Destroy(padDriver.gameObject); }
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"screens\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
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
            Debug.Log($"[HoldsBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("holds_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
