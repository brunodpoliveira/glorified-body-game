using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using GlorifiedBody.Characters;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Destruction;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Subtitles;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The five clips of devlog 10 (2026-12-08, RULINGS round 646 item 5; the script devlog/ep10/long_v2.md, its "Clips" note).
    /// Each clip uses the set-up of its PlayMode test, in a fresh load of the room:
    ///   cast   AI TEST: the eleven classes walk one by one across one fixed camera, at the pace of each class (cast_walk).
    ///   baton  AI TEST, BatonTests: the overconfident guard takes the baton, walks at her, runs after her, walks again, she
    ///          hits him, the baton falls, he draws the pistol (baton_guard).
    ///   escort KIT TEST, CivilianEscortTests: a soldier leads the lab worker away, rifle at her, his hand on its back (escort_lead).
    ///   shield KIT TEST, HumanShieldTests: she holds the lab worker low, the soldier holds his fire and says why; she raises
    ///          the lab worker, he fires (human_shield).
    ///   wave   KIT TEST, WarspiteWaveTests: a blast across a crate and a table, the crate and the things on the table fly (warspite_wave).
    /// The clips film through a bot camera (fixed, or one that follows the action from the side), with the subtitles over it
    /// and no HUD (the HUD markers follow the game camera, not the bot camera). The bot hides the low cover and the pillars of
    /// AI TEST for the clips there (in the play scene only, the scene file does not change).
    /// Active when BotArgs.Bot starts with "devlog10": devlog10_ai (cast, baton), devlog10_kit (escort, shield, wave), or one
    /// clip: devlog10_cast, devlog10_baton, devlog10_escort, devlog10_shield, devlog10_wave.
    /// tools/unity.sh record AiTest Main_Menu devlog10_ai 1200; tools/unity.sh record KitTest Main_Menu devlog10_kit 1200.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class Devlog10Playthrough : MonoBehaviour
    {
        [Serializable]
        private class Step
        {
            public string name;
            public bool ok;
            public string detail;
            public float t;
        }

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;
        private VirtualPad pad;
        private Camera botCam;

        public static bool IsRequested => BotArgs.Bot != null && BotArgs.Bot.StartsWith("devlog10", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested) return;
            if (FindFirstObjectByType<Devlog10Playthrough>() != null) return;
            var go = new GameObject("[Devlog10Playthrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<Devlog10Playthrough>();
        }

        private void Start()
        {
            startTime = Time.unscaledTime;
            StartCoroutine(Run());
            StartCoroutine(Watchdog());
        }

        private void Update() => pad?.Commit();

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
            string line = $"[Devlog10Bot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private static string[] Clips()
        {
            string suffix = BotArgs.Bot.Length > "devlog10".Length ? BotArgs.Bot.Substring("devlog10".Length).TrimStart('_').ToLowerInvariant() : "";
            switch (suffix)
            {
                case "ai": return new[] { "cast", "baton" };
                case "kit": return new[] { "escort", "shield", "wave" };
                case "": return new[] { "cast", "baton", "escort", "shield", "wave" };
                default: return suffix.Split('+');
            }
        }

        private IEnumerator Run()
        {
            yield return BotClock.Wait(1f);
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_devlog10_bot"); // no save of the bot reaches the player's saves
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            Debug.Log($"[Devlog10Bot] clips {string.Join(", ", Clips())}, record {FrameRecorder.Enabled}, subtitles {(SettingsManager.Instance == null || SettingsManager.Instance.SubtitlesOn)}");
            var cam = new GameObject("[Devlog10Camera]");
            DontDestroyOnLoad(cam);
            botCam = cam.AddComponent<Camera>();
            botCam.enabled = false; // only the recorder renders it
            botCam.nearClipPlane = 0.05f;
            foreach (string clip in Clips())
            {
                IEnumerator body = clip switch
                {
                    "cast" => CastWalk(),
                    "baton" => Baton(),
                    "escort" => Escort(),
                    "shield" => Shield(),
                    "wave" => Wave(),
                    _ => null,
                };
                if (body == null) { Record(clip, false, "no such clip"); continue; }
                yield return body;
                yield return EndClip();
            }
            Finish();
        }

        // ── The room and the camera ───────────────────────────────────

        /// <summary>A fresh load of the room, as the PlayMode tests do: the menu, then the level.</summary>
        private IEnumerator Load(string room)
        {
            pad?.ReleaseAll();
            SceneManager.LoadScene("Main_Menu");
            float t0 = BotClock.Now;
            while (!(SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu) && BotClock.Now - t0 < 30f) yield return null;
            GameManager.Instance.LoadLevel(room);
            t0 = BotClock.Now;
            while (!(SceneManager.GetActiveScene().name == room && GameManager.Instance.IsPlaying) && BotClock.Now - t0 < 30f) yield return null;
            yield return null;
            yield return BotClock.Wait(0.5f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            if (pad == null) pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            Bark.ResetVoices();
            SubtitleService.Clear();
            botCam.CopyFrom(Camera.main);
            botCam.enabled = false;
            botCam.nearClipPlane = 0.05f;
        }

        /// <summary>Starts a clip through the bot camera, with the subtitles over it (no HUD).</summary>
        private void BeginClip(string name, Func<Camera> camera)
        {
            if (!FrameRecorder.Enabled) return;
            FrameRecorder.OverlayProvider = SubtitleCanvases;
            FrameRecorder.OverlaysOnOwnCamera = true;
            FrameRecorder.CameraProvider = camera;
            FrameRecorder.Ensure().Begin(name);
        }

        private static List<Canvas> SubtitleCanvases()
        {
            var list = new List<Canvas>();
            foreach (SubtitleUI ui in FindObjectsByType<SubtitleUI>(FindObjectsSortMode.None))
            {
                Canvas c = ui.GetComponent<Canvas>();
                if (c != null && c.enabled && c.gameObject.activeInHierarchy) list.Add(c);
            }
            return list;
        }

        private IEnumerator EndClip(float hold = 0f)
        {
            yield return DevlogClip.End(hold);
            FrameRecorder.OverlayProvider = null;
            FrameRecorder.OverlaysOnOwnCamera = false;
            FrameRecorder.CameraProvider = null;
        }

        /// <summary>A still camera at a place, looking at a point.</summary>
        private Func<Camera> Fixed(Vector3 at, Vector3 lookAt, float fieldOfView)
        {
            return () =>
            {
                botCam.fieldOfView = fieldOfView;
                botCam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(lookAt - at));
                return botCam;
            };
        }

        /// <summary>
        /// A camera beside the action: it stands across the line from a to b (the side toward the room's middle, kept for the
        /// clip), far enough to hold the focus points, inside the room, and it moves and turns smoothly (one frame is 1/30 s).
        /// </summary>
        private Func<Camera> Side(Func<IList<Vector3>> focus, Func<Vector3> a, Func<Vector3> b, Vector2 roomHalf, float minDistance, float height, float fieldOfView)
        {
            bool started = false;
            float sign = 1f;
            Vector3 pos = Vector3.zero, look = Vector3.zero;
            return () =>
            {
                IList<Vector3> points = focus();
                if (points == null || points.Count == 0) return null;
                Vector3 mid = Vector3.zero;
                foreach (Vector3 p in points) mid += p;
                mid /= points.Count;
                float spread = 0f;
                foreach (Vector3 p in points) spread = Mathf.Max(spread, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(mid.x, mid.z)));
                Vector3 line = b() - a();
                line.y = 0f;
                Vector3 across = line.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, line).normalized : Vector3.back;
                Vector3 flatMid = new Vector3(mid.x, 0f, mid.z);
                if (!started) sign = Vector3.Dot(across, -flatMid) >= 0f ? 1f : -1f; // toward the middle of the room
                float half = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * 16f / 9f;
                float distance = Mathf.Max(minDistance, (spread + 1.8f) / half);
                Vector3 want = flatMid + across * sign * distance;
                want.x = Mathf.Clamp(want.x, -roomHalf.x, roomHalf.x);
                want.z = Mathf.Clamp(want.z, -roomHalf.y, roomHalf.y);
                want.y = height;
                Vector3 target = new Vector3(mid.x, 1.0f, mid.z);
                if (!started) { pos = want; look = target; started = true; }
                float dt = 1f / FrameRecorder.Fps;
                pos = Vector3.Lerp(pos, want, 1f - Mathf.Exp(-dt * 3.0f));
                look = Vector3.Lerp(look, target, 1f - Mathf.Exp(-dt * 7.0f));
                botCam.fieldOfView = fieldOfView;
                botCam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
                return botCam;
            };
        }

        private static void HideObstacles(params string[] names)
        {
            foreach (string n in names)
            {
                GameObject o = GameObject.Find(n);
                if (o != null) o.SetActive(false);
            }
        }

        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        private static float YawTo(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(d).eulerAngles.y : 0f;
        }

        private static IEnumerator Until(Func<bool> condition, float seconds)
        {
            float t0 = BotClock.Now;
            while (!condition() && BotClock.Now - t0 < seconds) yield return null;
        }

        // ── 5. cast_walk ───────────────────────────────────────────────

        private IEnumerator CastWalk()
        {
            yield return Load("AiTest");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            foreach (SoldierBrain b in FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None)) b.gameObject.SetActive(false);
            HideObstacles("Cover_1", "Cover_2", "Pillar_1", "Pillar_2");
            tank.Teleport(new Vector3(-7f, 0f, -6f), 0f); // behind the camera, out of the frame
            foreach (Renderer r in lucy.GetComponentsInChildren<Renderer>()) r.enabled = false;
            yield return BotClock.Wait(0.5f);

            // The line: west to east along z 4.5, the north wall behind it. The camera 6 m south of it at eye height.
            const float lineZ = 4.5f, fromX = -4.6f, toX = 4.6f;
            float length = toX - fromX;
            Vector3 camAt = new Vector3(0f, 1.75f, lineZ - 6.2f);
            Func<Camera> camera = Fixed(camAt, new Vector3(0f, 1.5f, lineZ), 38f);

            CharacterCatalog catalog = CharacterCatalog.Load();
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            string[] ids = { "lucy_bare", "lucy_guard", "guard", "toll_guard", "soldier", "power_armour", "labworker", "nurse", "patient", "lodge_staff", "fireman" };
            var cast = new List<(string id, GameObject go, float speed, float start, float gap)>();
            float prevStart = 0f, prevSpeed = 0f, prevGap = 0f;
            foreach (string id in ids)
            {
                CharacterEntry entry = catalog != null ? catalog.Find(id) : null;
                if (entry == null || entry.prefab == null) { Record($"cast_{id}", false, "no catalog prefab"); continue; }
                GameObject figure = Instantiate(entry.prefab, new Vector3(fromX, 0f, lineZ), Quaternion.LookRotation(Vector3.right));
                foreach (Transform t in figure.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = enemyLayer;
                figure.SetActive(false);
                float speed = id.StartsWith("lucy") ? tank.WalkSpeed : ClassPace.FigureWalkSpeed;
                float gap = id == "power_armour" ? 3.4f : 2.6f; // the room each figure needs before the next one
                float start = 0f;
                if (cast.Count > 0)
                {
                    float g = Mathf.Max(gap, prevGap);
                    // The next one enters when the last one is g ahead, and if it is faster it does not reach it before the end.
                    start = prevStart + Mathf.Max(g / prevSpeed, length / prevSpeed - (length - g) / speed);
                }
                cast.Add((id, figure, speed, start, gap));
                prevStart = start; prevSpeed = speed; prevGap = gap;
            }
            float total = cast.Count > 0 ? cast.Last().start + length / cast.Last().speed : 0f;
            Debug.Log($"[Devlog10Bot] cast: {string.Join(", ", cast.Select(c => $"{c.id} {c.speed:0.00} m/s at {c.start:0.0} s"))}; about {total:0.0} s");

            BeginClip("cast_walk", camera);
            yield return BotClock.Wait(0.3f);
            float t0 = BotClock.Now;
            var walked = new HashSet<string>();
            while (BotClock.Now - t0 < total + 0.4f)
            {
                float now = BotClock.Now - t0;
                foreach (var c in cast)
                {
                    float x = fromX + (now - c.start) * c.speed;
                    bool on = now >= c.start && x <= toX + 0.5f;
                    if (on && !c.go.activeSelf)
                    {
                        c.go.SetActive(true);
                        Animator a = c.go.GetComponentInChildren<Animator>();
                        if (a != null) a.SetFloat("Speed", 0.5f);
                    }
                    if (c.go.activeSelf)
                    {
                        c.go.transform.position = new Vector3(Mathf.Min(x, toX + 0.5f), 0f, lineZ);
                        if (x > 0f) walked.Add(c.id);
                    }
                    if (!on && c.go.activeSelf && now > c.start) c.go.SetActive(false);
                }
                yield return null;
            }
            Record("cast_walk", walked.Count == cast.Count && cast.Count == ids.Length, $"{walked.Count} of {ids.Length} classes crossed the middle of the frame, {total:0.0} s");
            foreach (var c in cast) Destroy(c.go);
        }

        // ── 1. baton_guard ─────────────────────────────────────────────

        private IEnumerator Baton()
        {
            yield return Load("AiTest");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            HideObstacles("Cover_1", "Cover_2", "Pillar_1", "Pillar_2");
            tank.Teleport(new Vector3(4f, 0f, -5.5f), 180f);
            foreach (SoldierBrain b in FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None))
                if (b.name != "Guard_B") b.gameObject.SetActive(false);
            SoldierBrain guard = FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == "Guard_B");
            if (guard == null) { Record("baton", false, "no Guard_B"); yield break; }
            EnemyGun weapon = guard.GetComponent<EnemyGun>();
            UnityEngine.Random.InitState(1113);
            SoldierBrain.BatonEnabled = true; // off in batch runs by default
            BarkVoice.Of(guard.gameObject).SetPersonality(SoldierBrain.BatonPersonality);
            guard.GetComponent<Health>().SetMaxHealth(1000f, true); // her hit hurts him and does not kill him
            // Guard_B carries a shield, and from the front it stops her blast (the first record run, 2026-12-08: "shield_blocked",
            // no draw). The clip shows the overconfident guard of the level, the pistol and the baton, so the shield goes before it.
            EnemyShield shield = guard.GetComponent<EnemyShield>();
            if (shield != null)
            {
                if (shield.Model != null) shield.Model.gameObject.SetActive(false);
                shield.enabled = false;
            }
            yield return BotClock.Wait(0.4f);

            Transform her = lucy.transform, him = guard.transform;
            BeginClip("baton_guard", Side(() => new[] { her.position, him.position }, () => her.position, () => him.position, new Vector2(8.6f, 6.6f), 4.5f, 2.4f, 50f));
            yield return BotClock.Wait(0.6f);
            guard.Alert("sight", callOthers: false);
            Record("baton_out", guard.BatonOut && weapon.BatonShown, $"baton out {guard.BatonOut}, shown {weapon.BatonShown}, melee only {guard.Gun.MeleeOnly}");
            yield return Until(() => Flat(him.position, her.position) < 5f, 8f);
            Record("walks_at_her", Flat(him.position, her.position) < 5.5f, $"gap {Flat(him.position, her.position):0.0} m, chasing {guard.Chasing}");

            // She runs west: he runs after her.
            tank.Teleport(her.position, 270f);
            yield return null;
            pad.SetHeld(InputManager.GameAction.Run, true);
            pad.SetHeld(InputManager.GameAction.Forward, true);
            bool chased = false;
            float t0 = BotClock.Now;
            while (BotClock.Now - t0 < 3f && her.position.x > -7.5f)
            {
                yield return null;
                chased |= guard.Chasing;
            }
            pad.SetHeld(InputManager.GameAction.Forward, false);
            pad.SetHeld(InputManager.GameAction.Run, false);
            yield return Until(() => { chased |= guard.Chasing; return chased; }, 1f);
            Record("runs_after_her", chased, $"chases {guard.Chases}, she at x {her.position.x:0.0}");

            // She stops: he walks again.
            yield return Until(() => !guard.Chasing, 4f);
            Record("walks_again", !guard.Chasing && guard.BatonOut, $"chasing {guard.Chasing}, baton out {guard.BatonOut}");
            yield return BotClock.Wait(0.9f);

            // She hits him: the baton falls, he draws the pistol.
            tank.Teleport(her.position, YawTo(her.position, him.position));
            yield return BotClock.Wait(0.25f);
            stats.FillMk(PowerKind.Blast);
            powers.Select(PowerKind.Blast);
            LockOnTargetable target = guard.GetComponentInChildren<LockOnTargetable>();
            powers.FireAt(powers.Selected, 0.6f, target);
            yield return Until(() => !guard.BatonOut, 1.5f);
            Record("draws_the_gun", !guard.BatonOut && !weapon.BatonShown && !guard.Gun.MeleeOnly, $"reason '{guard.DrewReason}', baton shown {weapon.BatonShown}, his health {guard.GetComponent<Health>().CurrentHealth:0}");
            yield return BotClock.Wait(2.2f);
            SoldierBrain.BatonEnabled = !Application.isBatchMode;
        }

        // ── 2. escort_lead ─────────────────────────────────────────────

        private IEnumerator Escort()
        {
            yield return Load("KitTest");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            GameObject lab = GameObject.Find("Lab_K4");
            GameObject soldier = GameObject.Find("Soldier_K1");
            CivilianEscort escort = soldier != null ? soldier.GetComponent<CivilianEscort>() : null;
            if (lab == null || escort == null) { Record("escort", false, "no Lab_K4 or no escort on Soldier_K1"); yield break; }
            lucy.GetComponent<TankController>().Teleport(lab.transform.position + new Vector3(0f, 0f, -5f), 0f);
            if (NavMesh.SamplePosition(lab.transform.position + new Vector3(3f, 0f, 0f), out NavMeshHit near, 1.5f, NavMesh.AllAreas))
                soldier.GetComponent<NavMeshAgent>().Warp(near.position);
            yield return BotClock.Wait(0.3f);

            Transform her = lucy.transform, him = soldier.transform, civ = lab.transform;
            BeginClip("escort_lead", Side(() => new[] { him.position, civ.position }, () => her.position, () => him.position, new Vector2(9.4f, 6.5f), 4.6f, 2.5f, 48f));
            yield return BotClock.Wait(0.5f);
            foreach (SoldierBrain b in FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None)) b.Alert("test", false);
            float startGap = Flat(civ.position, her.position);
            yield return Until(() => escort.Current == CivilianEscort.Step.Lead, 8f);
            Record("escort_reaches", escort.Current == CivilianEscort.Step.Lead, $"escorts {escort.Escorts}, step {escort.Current}");
            float lead0 = BotClock.Now;
            float bestReach = float.MaxValue, worstFacing = 0f;
            EnemyGun gun = soldier.GetComponent<EnemyGun>();
            Animator anim = soldier.GetComponent<Animator>();
            while (escort.Active && BotClock.Now - lead0 < 12f)
            {
                yield return null;
                if (escort.Current == CivilianEscort.Step.Lead && gun.FreeHandTo.HasValue)
                {
                    bestReach = Mathf.Min(bestReach, Vector3.Distance(anim.GetBoneTransform(HumanBodyBones.LeftHand).position, gun.FreeHandTo.Value));
                    worstFacing = Mathf.Max(worstFacing, Vector3.Angle(Vector3.ProjectOnPlane(him.forward, Vector3.up), Vector3.ProjectOnPlane(her.position - him.position, Vector3.up)));
                }
            }
            Record("escort_lead", escort.Delivered >= 1, $"delivered {escort.Delivered}, the lead {BotClock.Now - lead0:0.0} s, the civilian {startGap:0.0} -> {Flat(civ.position, her.position):0.0} m from her, the hand {bestReach:0.00} m from the back at best, facing her within {worstFacing:0} deg");
            yield return BotClock.Wait(1.0f);
        }

        // ── 3. human_shield ────────────────────────────────────────────

        /// <summary>The hold-fire line is one of his personality's "civilians present" rows for a man or for anyone, picked at random:
        /// a row such as "Sir, don't stand up" does not tell the hold (2026-12-08). Up to four takes, each its own clip
        /// (human_shield, human_shield_2, ...), until the line is a hold-fire row with no CIV tag.</summary>
        private IEnumerator Shield()
        {
            for (int take = 1; take <= 4; take++)
            {
                shieldLine = "";
                yield return ShieldTake(take == 1 ? "human_shield" : $"human_shield_{take}", take);
                yield return EndClip();
                bool tells = BarkBook.RowsFor("soldier", "professional", BarkSituation.CiviliansPresent).Any(r => r.line == shieldLine && r.civ == "");
                Record($"shield_take_{take}", true, $"line '{shieldLine}', tells the hold {tells}");
                if (tells) yield break;
            }
        }

        private string shieldLine = "";

        private IEnumerator ShieldTake(string clipName, int take)
        {
            yield return Load("KitTest");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            LockOnController lockOn = lucy.GetComponent<LockOnController>();
            TankController tank = lucy.GetComponent<TankController>();
            GameObject lab = GameObject.Find("Lab_K4");
            GameObject soldier = GameObject.Find("Soldier_K2");
            if (lab == null || soldier == null) { Record("shield", false, "no Lab_K4 or Soldier_K2"); yield break; }
            HideObstacles("Soldier_K1", "Guard_K3", "Nurse_K5", "Barricade_K2"); // the others stay out of this clip; the barricade hid the bottom of the frame
            tank.Teleport(lab.transform.position + new Vector3(-2.2f, 0f, 0f), 90f);
            yield return BotClock.Wait(0.3f);

            // The soldier east of the civilian, his brain off: only his gun runs, on the line (the test's set-up).
            soldier.GetComponent<SoldierBrain>().enabled = false;
            NavMeshAgent agent = soldier.GetComponent<NavMeshAgent>();
            Vector3 away = Vector3.ProjectOnPlane(lab.transform.position - lucy.transform.position, Vector3.up).normalized;
            if (NavMesh.SamplePosition(lab.transform.position + away * 4.5f, out NavMeshHit onMesh, 1.5f, NavMesh.AllAreas))
            {
                if (agent != null) { agent.Warp(onMesh.position); agent.isStopped = true; }
                else soldier.transform.position = onMesh.position;
            }
            soldier.transform.rotation = Quaternion.LookRotation(-away);
            soldier.GetComponent<SoldierBrain>().Body.Suspend(true);
            BarkVoice.Of(soldier)?.SetPersonality("professional"); // the rows of round 162 that say the hold plainly
            UnityEngine.Random.InitState(162 + take);
            DummyShooter gun = soldier.GetComponent<DummyShooter>();
            gun.RequireLineOfSight = false;
            gun.HoldFire = true; // not yet: he fires after the lift
            yield return BotClock.Wait(0.3f);

            Vector3 her = lucy.transform.position, his = soldier.transform.position;
            Vector3 mid = (her + his) * 0.5f;
            BeginClip(clipName, Fixed(new Vector3(mid.x, 3.2f, mid.z - 6.6f), new Vector3(mid.x, 1.35f, mid.z), 46f));
            yield return BotClock.Wait(0.6f);

            // The lift: a press of the attack key with mk_orzabal (it lifts at once).
            stats.FillMk(PowerKind.Telekinesis);
            powers.Select(PowerKind.Telekinesis);
            lockOn.SetTarget(lab.GetComponentInChildren<LockOnTargetable>());
            yield return null;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return Until(() => powers.HeldLift != null, 2f);
            pad.SetHeld(InputManager.GameAction.Charge, false);
            TelekinesisLift held = powers.HeldLift;
            if (held == null) { Record("shield_lift", false, "no lift"); yield break; }
            yield return BotClock.Wait(0.6f);
            for (int i = 0; i < 80 && held.HeightOverFloor > 0.38f; i++) { held.SteerBy(Vector3.zero, -0.12f, 10f); yield return null; }
            yield return BotClock.Wait(0.4f);
            Record("held_low", HumanShield.Held() == lab, $"{held.HeightOverFloor:0.00} m over the floor");

            gun.HoldFire = false;
            int shots = gun.ShotsFired;
            yield return Until(() => gun.HeldForShield >= 2, 8f);
            string line = soldier.GetComponent<Bark>()?.Shown ?? "";
            shieldLine = line;
            Record("holds_fire", gun.HeldForShield >= 2 && gun.ShotsFired == shots, $"held {gun.HeldForShield}, fired {gun.ShotsFired - shots}, his line '{line}'");
            yield return BotClock.Wait(3.6f); // the line reads, he keeps holding

            // She raises the civilian: he fires.
            for (int i = 0; i < 80 && held.HeightOverFloor < 1.6f; i++) { held.SteerBy(Vector3.zero, 0.15f, 10f); yield return null; }
            yield return Until(() => gun.ShotsFired > shots, 6f);
            Record("fires_when_raised", gun.ShotsFired > shots, $"{held.HeightOverFloor:0.00} m over the floor, fired {gun.ShotsFired - shots}");
            yield return BotClock.Wait(2.6f);
        }

        // ── 4. warspite_wave ───────────────────────────────────────────

        private IEnumerator Wave()
        {
            yield return Load("KitTest");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            LockOnController lockOn = lucy.GetComponent<LockOnController>();
            TankController tank = lucy.GetComponent<TankController>();
            Breakable table = Breakable.All.FirstOrDefault(b => b.name == "Table_K2" || b.Id == "Table_K2");
            GameObject crate = GameObject.Find("Crate_K1");
            GameObject nurse = GameObject.Find("Nurse_K5");
            if (table == null || crate == null || nurse == null) { Record("wave", false, "no Table_K2, Crate_K1 or Nurse_K5"); yield break; }
            // The target: the second crate behind the table (the first record run blasted the nurse, as the test does: a knock-down
            // and blood on a civilian; the clip is about the things that fly).
            GameObject far = GameObject.Find("Crate_K2");
            if (far == null) { Record("wave", false, "no Crate_K2"); yield break; }
            Vector3 tableAt = table.Bounds.center;
            // Her south of the table, the crate on the floor between her and the table (both tests in one blast).
            Vector3 herAt = new Vector3(tableAt.x, 0f, -2.5f);
            Vector3 crateAt = new Vector3(tableAt.x, crate.transform.position.y, -0.9f);
            crate.transform.position = crateAt;
            Rigidbody body = crate.GetComponent<Rigidbody>();
            if (body != null) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            far.transform.position = new Vector3(tableAt.x, far.transform.position.y, tableAt.z + 2.2f);
            Rigidbody farBody = far.GetComponent<Rigidbody>();
            if (farBody != null) { farBody.linearVelocity = Vector3.zero; farBody.angularVelocity = Vector3.zero; }
            Physics.SyncTransforms();
            tank.Teleport(herAt, YawTo(herAt, far.transform.position));
            Greeble[] things = Greeble.All.Where(g => Vector3.Distance(g.transform.position, tableAt) < 1.2f).ToArray();
            yield return BotClock.Wait(0.8f);
            crateAt = crate.transform.position;

            BeginClip("warspite_wave", Fixed(new Vector3(tableAt.x - 2.0f, 2.9f, -6.0f), new Vector3(tableAt.x - 0.2f, 0.6f, 0.8f), 40f));
            yield return BotClock.Wait(0.6f);
            stats.FillMk(PowerKind.Blast);
            powers.Select(PowerKind.Blast);
            LockOnTargetable target = far.GetComponentInChildren<LockOnTargetable>();
            lockOn.SetTarget(target);
            int before = Greeble.TotalDisturbed;
            yield return null;
            // The charge with the attack key, the release fires (the player's way); a direct fire if the press does not land.
            pad.SetHeld(InputManager.GameAction.Charge, true);
            float c0 = BotClock.Now;
            while (BotClock.Now - c0 < powers.Selected.fullChargeTime + 0.1f)
            {
                if (lockOn.CurrentTarget != target) lockOn.SetTarget(target); // the auto-lock never keeps a prop
                yield return null;
            }
            pad.SetHeld(InputManager.GameAction.Charge, false);
            yield return BotClock.Wait(0.3f);
            bool pressed = Greeble.TotalDisturbed > before || Vector3.Distance(crate.transform.position, crateAt) > 0.1f;
            if (!pressed) powers.FireAt(powers.Selected, 1f, target);
            yield return BotClock.Wait(3.2f);
            float moved = Vector3.Distance(crate.transform.position, crateAt);
            Record("wave", moved > 0.5f && Greeble.TotalDisturbed > before, $"the key fired {pressed}, the crate moved {moved:0.00} m, {Greeble.TotalDisturbed - before} of {things.Length} table things flew, pushed {powers.WavePushed}");
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            pad?.ReleaseAll();
            if (pad != null) GameInput.ClearBotSource(pad);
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
            Debug.Log($"[Devlog10Bot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("devlog10_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
