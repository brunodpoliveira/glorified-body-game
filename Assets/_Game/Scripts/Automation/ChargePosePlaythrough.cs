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
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The charge pose bot (round 320, 2026-11-21): in the training room she charges a blast at a dummy, and the bot takes
    /// the pose mid-charge through the fixed camera and from close cameras (front, the temple side, the head, the back), in
    /// each outfit. Each shot is its own part charge, so a full circle never fires. It logs the temple numbers (PowerArm)
    /// and the size of her head from the skin. Shots: shots/pose_&lt;n&gt;_&lt;outfit&gt;_&lt;view&gt;.png.
    /// Active only when BotArgs.Bot == "chargepose": tools/unity.sh play TrainingRoom Main_Menu chargepose 300
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class ChargePosePlaythrough : MonoBehaviour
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

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;
        private int shotIndex;
        private VirtualPad pad;
        private PadDriver padDriver;
        private PsychicPowers powers;
        private PsychicStats stats;
        private PowerArm arm;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "chargepose", StringComparison.OrdinalIgnoreCase) || SargonRequested || EstateRequested || SweepRequested;
        /// <summary>A sweep of lucy_guard's temple profile (round 365), numbers only: tools/unity.sh play TrainingRoom Main_Menu templesweep 600</summary>
        public static bool SweepRequested => string.Equals(BotArgs.Bot, "templesweep", StringComparison.OrdinalIgnoreCase);
        /// <summary>The mk_estate shots (round 334): tools/unity.sh play EstateTest Main_Menu estate 300</summary>
        public static bool EstateRequested => string.Equals(BotArgs.Bot, "estate", StringComparison.OrdinalIgnoreCase);
        /// <summary>The mk_sargon shots (round 324): tools/unity.sh play SargonTest Main_Menu sargon 300</summary>
        public static bool SargonRequested => string.Equals(BotArgs.Bot, "sargon", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested) return;
            if (FindFirstObjectByType<ChargePosePlaythrough>() != null) return;
            var go = new GameObject("[ChargePosePlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<ChargePosePlaythrough>();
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
            string line = $"[ChargePoseBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private IEnumerator Run()
        {
            if (SargonRequested) { yield return RunSargon(); yield break; }
            if (EstateRequested) { yield return RunEstate(); yield break; }
            if (SweepRequested) { yield return RunSweep(); yield break; }
            yield return BotClock.Wait(1f);
            Directory.CreateDirectory(Path.Combine(BotArgs.RunDir, "shots"));
            GameManager gm = GameManager.Instance;
            gm.LoadLevel("TrainingRoom");
            float t0 = BotClock.Now;
            while ((SceneManager.GetActiveScene().name != "TrainingRoom" || !gm.IsPlaying) && BotClock.Now - t0 < 30f) yield return null;
            yield return BotClock.Wait(0.5f);
            foreach (DummyShooter shooter in FindObjectsByType<DummyShooter>(FindObjectsSortMode.None)) shooter.enabled = false;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            padDriver = new GameObject("[ChargePosePad]").AddComponent<PadDriver>();
            DontDestroyOnLoad(padDriver.gameObject);
            padDriver.Pad = pad;
            TankController tank = lucy.GetComponent<TankController>();
            powers = lucy.GetComponent<PsychicPowers>();
            stats = lucy.GetComponent<PsychicStats>();
            LockOnController lockOn = lucy.GetComponent<LockOnController>();
            arm = lucy.GetComponent<PowerArm>();
            lucy.GetComponentInChildren<Core.Health>().SetInvulnerable(true);
            GameObject dummyObject = GameObject.Find("Dummy_A");
            LockOnTargetable dummy = dummyObject != null ? dummyObject.GetComponent<LockOnTargetable>() : null;
            if (dummy == null || arm == null) { Record("pieces", false, $"dummy={dummy != null} arm={arm != null}"); Finish(); yield break; }
            foreach (Core.Health h in FindObjectsByType<Core.Health>(FindObjectsSortMode.None)) h.SetInvulnerable(true);

            // She stands 4 m from the dummy, square to it: the right arm aims, the left hand goes to the temple.
            Vector3 at = dummy.transform.position;
            Vector3 away = Vector3.ProjectOnPlane(Camera.main != null ? Camera.main.transform.position - at : Vector3.back, Vector3.up);
            away = Quaternion.AngleAxis(35f, Vector3.up) * (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.back);
            Vector3 stand = at + away * 4f;
            stand.y = lucy.transform.position.y;
            Vector3 to = at - stand;
            tank.Teleport(stand, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            yield return BotClock.Wait(0.6f);
            lockOn.SetTarget(dummy);

            foreach (string outfit in new[] { "lucy_bare", "lucy_guard" })
            {
                if (LucyModel.Current(lucy) != outfit) LucyModel.Wear(lucy, outfit);
                yield return BotClock.Wait(0.6f);
                LogHead(lucy, outfit);
                yield return Charged(outfit, "fixed", null);
                Vector3 chest = lucy.transform.position + Vector3.up * 1.3f;
                Vector3 f = lucy.transform.forward, r = lucy.transform.right;
                yield return Charged(outfit, "front", () => (chest + f * 2.4f + r * 0.5f + Vector3.up * 0.1f, chest + Vector3.up * 0.05f));
                yield return Charged(outfit, "side_temple", () => (chest - r * 2.3f + f * 0.4f + Vector3.up * 0.1f, chest + f * 0.3f));
                yield return Charged(outfit, "side_arm", () => (chest + r * 2.3f + f * 0.6f + Vector3.up * 0.1f, chest + f * 0.3f));
                yield return Charged(outfit, "head", () =>
                {
                    Vector3 head = arm.Head + Vector3.up * 0.08f;
                    return (head + f * 0.75f - r * 0.45f + Vector3.up * 0.05f, head - r * 0.05f);
                });
                yield return Charged(outfit, "back", () => (chest - f * 2.0f - r * 0.5f + Vector3.up * 0.3f, chest + f * 1.5f));
            }
            Finish();
        }

        // SARGON TEST: the HUD with mk_sargon selected and every bar empty, the refusal at low HP, and the bolts of the held key
        // (the charge pose, no freeze). Through the room's fixed camera, with the HUD, and close.
        private IEnumerator RunSargon()
        {
            yield return BotClock.Wait(1f);
            Directory.CreateDirectory(Path.Combine(BotArgs.RunDir, "shots"));
            GameManager gm = GameManager.Instance;
            gm.LoadLevel("SargonTest");
            float t0 = BotClock.Now;
            while ((SceneManager.GetActiveScene().name != "SargonTest" || !gm.IsPlaying) && BotClock.Now - t0 < 30f) yield return null;
            yield return BotClock.Wait(1f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            padDriver = new GameObject("[SargonPad]").AddComponent<PadDriver>();
            DontDestroyOnLoad(padDriver.gameObject);
            padDriver.Pad = pad;
            powers = lucy.GetComponent<PsychicPowers>();
            stats = lucy.GetComponent<PsychicStats>();
            arm = lucy.GetComponent<PowerArm>();
            ShortController shortController = lucy.GetComponent<ShortController>();
            Core.Health health = lucy.GetComponentInChildren<Core.Health>();
            GlorifiedBody.UI.PlayerHud hud = FindFirstObjectByType<GlorifiedBody.UI.PlayerHud>();
            float[] bars = { stats.Mk(PowerKind.Blast), stats.Mk(PowerKind.Fire), stats.Mk(PowerKind.Telekinesis), stats.Mk(PowerKind.Domination) };
            yield return Shot("sargon_hud_selected");
            Record("sargon_selected_bars_empty", PsychicPowers.SargonUnlocked && powers.Selected.kind == PowerKind.Sargon && bars.All(b => b <= 0.001f)
                && hud != null && hud.SelectedSymbol == PowerKind.Sargon && !hud.ShortBarShown,
                $"flag={PsychicPowers.SargonUnlocked} selected={powers.Selected.kind} bars={string.Join(",", bars.Select(b => b.ToString("0")))} symbols={hud?.PowerSymbolsShown} short_bar={hud?.ShortBarShown}");

            // Round 339: at low HP the press is refused ("HP TOO LOW"), and it costs nothing. Then her HP back for the rest.
            health.SetInvulnerable(false);
            health.TakeDamage(health.CurrentHealth - 3f); // under the line: one bolt's HP plus 1
            float low = health.CurrentHealth;
            yield return BotClock.Wait(0.3f);
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return BotClock.Wait(0.4f);
            yield return Shot("sargon_refused_hp_too_low");
            Record("sargon_refused_at_low_hp", powers.LastResult == "hp_too_low" && !shortController.IsActive && Mathf.Abs(health.CurrentHealth - low) < 0.01f && powers.Charge <= 0f,
                $"hp={health.CurrentHealth:0} line={shortController.SelfPerShock + 1f:0.0} result={powers.LastResult} charge={powers.Charge:0.00}");
            pad.SetHeld(InputManager.GameAction.Charge, false);
            health.Heal(health.MaxHealth);
            yield return BotClock.Wait(0.6f);

            // The bolts (Bruno, 2026-11-23): the press fires at once, the held key keeps the pace of the short, the pose shows.
            float hp0 = health.CurrentHealth;
            int bolts0 = shortController.Bolts;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            t0 = BotClock.Now;
            while (shortController.Bolts == bolts0 && BotClock.Now - t0 < 1f) yield return null;
            Record("sargon_bolt_at_once", shortController.Bolts > bolts0 && BotClock.Now - t0 < 0.1f && !shortController.IsActive && powers.Charge <= 0f,
                $"after {BotClock.Now - t0:0.000} s, short_active={shortController.IsActive} charge={powers.Charge:0.00}");
            for (int i = 0; i < 3; i++)
            {
                int bolts = shortController.Bolts;
                while (shortController.Bolts == bolts && BotClock.Now - t0 < 4f) yield return null; // the frame of a bolt: its arc shows
                yield return Shot($"sargon_bolt_{i + 1}");
            }
            Vector3 chest = lucy.transform.position + Vector3.up * 1.3f;
            Vector3 f = lucy.transform.forward, r = lucy.transform.right;
            yield return Shot("sargon_bolt_close", chest + f * 2.4f - r * 0.6f + Vector3.up * 0.1f, chest + Vector3.up * 0.05f);
            Record("sargon_charge_pose", arm.Weight > 0.9f && arm.TempleGap < 0.02f, $"firing={powers.SargonFiring} weight={arm.Weight:0.00} temple_gap_cm={arm.TempleGap * 100f:0.0}");
            pad.SetHeld(InputManager.GameAction.Charge, false);
            float held = BotClock.Now - t0;
            int fired = shortController.Bolts - bolts0;
            yield return BotClock.Wait(0.8f);
            Record("sargon_release_stops", shortController.Bolts - bolts0 == fired && !powers.SargonFiring, $"bolts={fired} in {held:0.00} s, after the release {shortController.Bolts - bolts0}");
            Record("sargon_costs_hp_not_mk", health.CurrentHealth < hp0 && stats.Short <= 0.001f && bars.All(b => b <= 0.001f),
                $"hp {hp0:0}->{health.CurrentHealth:0} bolts={fired} short_bar={stats.Short:0} victim={(shortController.LastBoltVictim != null ? shortController.LastBoltVictim.name : "none")}");
            Finish();
        }

        // The sweep: lucy_guard in the training room, a short charge for each candidate profile, one line of numbers for each.
        private IEnumerator RunSweep()
        {
            yield return BotClock.Wait(1f);
            GameManager gm = GameManager.Instance;
            gm.LoadLevel("TrainingRoom");
            float t0 = BotClock.Now;
            while ((SceneManager.GetActiveScene().name != "TrainingRoom" || !gm.IsPlaying) && BotClock.Now - t0 < 30f) yield return null;
            yield return BotClock.Wait(0.5f);
            foreach (DummyShooter shooter in FindObjectsByType<DummyShooter>(FindObjectsSortMode.None)) shooter.enabled = false;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            padDriver = new GameObject("[SweepPad]").AddComponent<PadDriver>();
            DontDestroyOnLoad(padDriver.gameObject);
            padDriver.Pad = pad;
            TankController tank = lucy.GetComponent<TankController>();
            powers = lucy.GetComponent<PsychicPowers>();
            stats = lucy.GetComponent<PsychicStats>();
            arm = lucy.GetComponent<PowerArm>();
            LockOnController lockOn = lucy.GetComponent<LockOnController>();
            lucy.GetComponentInChildren<Core.Health>().SetInvulnerable(true);
            LockOnTargetable dummy = GameObject.Find("Dummy_A").GetComponent<LockOnTargetable>();
            Vector3 at = dummy.transform.position, stand = at + Vector3.back * 4f;
            stand.y = lucy.transform.position.y;
            tank.Teleport(stand, 0f);
            yield return BotClock.Wait(0.6f);
            lockOn.SetTarget(dummy);
            LucyModel.Wear(lucy, "lucy_guard");
            yield return BotClock.Wait(0.6f);
            int n = 0, good = 0;
            foreach (float back in new[] { -0.35f, -0.6f, -0.85f })
            foreach (float inward in new[] { 0.45f, 0.15f })
            foreach (float depth in new[] { 0.55f, 0.7f })
            foreach (float height in new[] { 0.52f, 0.62f })
            foreach (float down in new[] { -0.33f, -0.6f })
            {
                arm.Temple = new PowerArm.TempleProfile
                {
                    height = height, depth = depth, maxDrop = 0.04f,
                    fingers = new Vector3(0.8f, back, inward), elbow = new Vector3(0.12f, down, 0.94f),
                };
                stats.FillMk(PowerKind.Blast);
                powers.Select(PowerKind.Blast);
                pad.SetHeld(InputManager.GameAction.Charge, true);
                float c0 = BotClock.Now;
                while (arm.Weight < 0.999f && BotClock.Now - c0 < 1f) yield return null;
                yield return null;
                yield return null;
                Vector3 side = arm.LeftArm ? lucy.transform.right : -lucy.transform.right;
                Vector3 d = arm.TempleElbowNow - arm.TempleShoulder;
                float under = -Vector3.Dot(d, Vector3.up), fwd = Vector3.Dot(d, lucy.transform.forward), outw = Vector3.Dot(d, side);
                bool ok = under >= 0.08f && fwd >= 0.18f && arm.TempleForearmFromVertical <= 55f && arm.TempleForearmFromVertical >= 30f && arm.TempleGap < 0.02f;
                if (ok) good++;
                Debug.Log($"[TempleSweep] {(ok ? "GOOD" : "    ")} back={back:0.00} in={inward:0.00} depth={depth:0.00} height={height:0.00} down={down:0.00} | under={under:0.00} out={outw:0.00} fwd={fwd:0.00} forearm={arm.TempleForearmFromVertical:0} drop={arm.TempleDrop:0.00} tip_share={arm.TempleTipHeightShare:0.00} tip_over_shoulder={arm.TempleTip.y - arm.TempleShoulder.y:0.00} gap_cm={arm.TempleGap * 100f:0.0} fingers_up={arm.TempleFingersUp:0}");
                pad.SetHeld(InputManager.GameAction.Charge, false);
                yield return BotClock.Wait(0.35f);
                n++;
            }
            Record("sweep", true, $"candidates={n} good={good}");
            Finish();
        }

        // ESTATE TEST: the HUD with mk_estate selected, the drain at the press (the red streaks, no circle), and the grey
        // bodies after it.
        private IEnumerator RunEstate()
        {
            yield return BotClock.Wait(1f);
            Directory.CreateDirectory(Path.Combine(BotArgs.RunDir, "shots"));
            GameManager gm = GameManager.Instance;
            gm.LoadLevel("EstateTest");
            float t0 = BotClock.Now;
            while ((SceneManager.GetActiveScene().name != "EstateTest" || !gm.IsPlaying) && BotClock.Now - t0 < 30f) yield return null;
            t0 = BotClock.Now;
            while (!GlorifiedBody.DebugTools.EstateTestStart.Ready && BotClock.Now - t0 < 15f) yield return null;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            padDriver = new GameObject("[EstatePad]").AddComponent<PadDriver>();
            DontDestroyOnLoad(padDriver.gameObject);
            padDriver.Pad = pad;
            powers = lucy.GetComponent<PsychicPowers>();
            stats = lucy.GetComponent<PsychicStats>();
            arm = lucy.GetComponent<PowerArm>();
            Core.Health health = lucy.GetComponentInChildren<Core.Health>();
            GlorifiedBody.UI.PlayerHud hud = FindFirstObjectByType<GlorifiedBody.UI.PlayerHud>();
            yield return Shot("estate_hud_selected");
            Record("estate_selected", PsychicPowers.EstateUnlocked && powers.Selected.kind == PowerKind.Estate && hud != null && hud.SelectedSymbol == PowerKind.Estate && !hud.MkBarShown,
                $"flag={PsychicPowers.EstateUnlocked} selected={powers.Selected.kind} symbols={hud?.PowerSymbolsShown} mk_bar={hud?.MkBarShown} hp={health.CurrentHealth:0}");
            float hp0 = health.CurrentHealth;
            float mk0 = stats.Mk(PowerKind.Blast);
            pad.SetHeld(InputManager.GameAction.Charge, true);
            t0 = BotClock.Now;
            while (powers.LastResult != "estate" && BotClock.Now - t0 < 3f) yield return null; // the press drains at once (2026-11-23)
            Record("estate_at_once", powers.LastResult == "estate" && BotClock.Now - t0 < 0.1f && powers.Charge <= 0f, $"after {BotClock.Now - t0:0.000} s");
            pad.SetHeld(InputManager.GameAction.Charge, false);
            yield return Shot("estate_drain");
            Vector3 mid = lucy.transform.position + new Vector3(-2f, 0f, 3f);
            yield return Shot("estate_drain_close", mid + new Vector3(3.5f, 4.5f, -6f), mid + Vector3.up * 0.5f);
            Estate.Haul haul = powers.LastEstate;
            Record("estate_drained", powers.LastResult == "estate" && haul.bodies == 4 && health.CurrentHealth > hp0 && stats.Mk(PowerKind.Blast) > mk0,
                $"bodies={haul.bodies} hp {hp0:0}->{health.CurrentHealth:0} (+{haul.hp:0}) mk +{haul.mk:0} blast {mk0:0}->{stats.Mk(PowerKind.Blast):0}");
            yield return BotClock.Wait(1.6f);
            yield return Shot("estate_after_grey_bodies", mid + new Vector3(3.5f, 4.5f, -6f), mid + Vector3.up * 0.5f);
            yield return Shot("estate_after_hud");
            Finish();
        }

        // A part charge: the key held until the pose is in, the shot, the key up. The MK stays full.
        private IEnumerator Charged(string outfit, string view, Func<(Vector3 from, Vector3 at)> place)
        {
            stats.FillMk(PowerKind.Blast);
            powers.Select(PowerKind.Blast);
            pad.SetHeld(InputManager.GameAction.Charge, true);
            float t0 = BotClock.Now;
            while (arm.Weight < 0.999f && BotClock.Now - t0 < 1f) yield return null;
            yield return null;
            float charge = powers.Charge;
            string numbers = $"charge={charge:0.00} weight={arm.Weight:0.00} aim_off={arm.AimError:0.0} temple_gap_cm={arm.TempleGap * 100f:0.0} temple_fingers_up={arm.TempleFingersUp:0} aim_hand_to_head={Vector3.Distance(arm.AimHand, arm.Head):0.00} left_arm_aims={arm.LeftArm} head_top={arm.HeadTop:0.00} tip_over_shoulder={arm.TempleTip.y - arm.TempleShoulder.y:0.00} elbow_over_shoulder={arm.TempleElbowNow.y - arm.TempleShoulder.y:0.00} elbow_out={Vector3.Dot(arm.TempleElbowNow - arm.TempleShoulder, arm.LeftArm ? arm.transform.right : -arm.transform.right):0.00} elbow_forward={Vector3.Dot(arm.TempleElbowNow - arm.TempleShoulder, arm.transform.forward):0.00} temple_drop={arm.TempleDrop:0.00} forearm_from_vertical={arm.TempleForearmFromVertical:0}";
            if (place == null) yield return Shot($"{outfit}_{view}");
            else
            {
                (Vector3 from, Vector3 at) = place();
                yield return Shot($"{outfit}_{view}", from, at);
            }
            Record($"{outfit}_{view}", arm.Weight > 0.99f && charge < 1f && arm.TempleGap < 0.02f, numbers);
            pad.SetHeld(InputManager.GameAction.Charge, false);
            yield return BotClock.Wait(1.3f);
        }

        // The size of her head from the skin: the points of the head bone, in her frame, from the head bone (cm).
        private void LogHead(GameObject lucy, string outfit)
        {
            Animator animator = lucy.GetComponentInChildren<Animator>();
            Transform head = animator != null ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head == null) return;
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            int count = 0;
            foreach (SkinnedMeshRenderer skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Mesh mesh = skin.sharedMesh;
                int bone = skin.bones != null ? Array.IndexOf(skin.bones, head) : -1;
                if (mesh == null || bone < 0) continue;
                Vector3[] v = mesh.vertices;
                BoneWeight[] w = mesh.boneWeights;
                if (w.Length != v.Length) continue;
                Matrix4x4 bind = mesh.bindposes[bone];
                for (int i = 0; i < v.Length; i++)
                {
                    if (w[i].boneIndex0 != bone || w[i].weight0 < 0.5f) continue;
                    Vector3 p = lucy.transform.InverseTransformDirection(head.TransformPoint(bind.MultiplyPoint3x4(v[i])) - head.position);
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                    count++;
                }
            }
            Debug.Log($"[ChargePoseBot] {outfit}: head bone at {lucy.transform.InverseTransformPoint(head.position) * 100f:F1} cm from her root; the head skin ({count} points) from the head bone, her frame, cm: x {min.x * 100f:0.0}..{max.x * 100f:0.0}, y {min.y * 100f:0.0}..{max.y * 100f:0.0}, z {min.z * 100f:0.0}..{max.z * 100f:0.0}");
        }

        private IEnumerator Shot(string moment, Vector3 from, Vector3 at)
        {
            Camera main = Camera.main;
            var obj = new GameObject("[ShotCamera]");
            Camera cam = obj.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.05f;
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
            var canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.isRootCanvas && c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay).ToList();
            var old = canvases.Select(c => (c.renderMode, c.worldCamera, c.planeDistance)).ToList();
            if (own == null)
                foreach (Canvas c in canvases)
                {
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    c.planeDistance = cam.nearClipPlane + 0.05f;
                }
            Canvas.ForceUpdateCanvases();
            try
            {
                ShotRenderer.Render(cam, Path.Combine(BotArgs.RunDir, "shots", $"pose_{shotIndex:00}_{moment}.png"), useTargetTexture: true);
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
            if (padDriver != null) { GameInput.ClearBotSource(padDriver.Pad); Destroy(padDriver.gameObject); }
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"").Append(SargonRequested ? "sargon" : EstateRequested ? "estate" : SweepRequested ? "templesweep" : "chargepose").Append("\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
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
            Debug.Log($"[ChargePoseBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("chargepose_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
