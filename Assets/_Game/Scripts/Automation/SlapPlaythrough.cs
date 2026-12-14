using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Audio;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The slap bot (Bruno, 2026-11-21, round 310: "a powerful back-hand slap that ragdolls lucy"). In AI TEST, with only Armour_C
    /// awake, she stands in front of the armour; it draws its free arm back across the chest and slaps her; she flies, lies on the
    /// floor and gets up. Stills of each moment from a camera in front of the armour (her back to it) and one from the room's camera,
    /// and the numbers (the time from the aim to the hit, the damage, the throw, the time down). Then a second slap kills her at 1 HP.
    /// Active only when BotArgs.Bot == "slap": tools/unity.sh play AiTest Main_Menu slap 300 (stills),
    /// tools/unity.sh record AiTest Main_Menu slap 300 (clips).
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class SlapPlaythrough : MonoBehaviour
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
        private int shotIndex;
        private Transform focus;
        private Vector3 shotFrom, shotAt;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "slap", StringComparison.OrdinalIgnoreCase) || Guns;
        /// <summary>The bot "slap_guns" (Bruno, 2026-11-21: "Yes, test it"): the Dining Hall's armour (power_armour_guns, the pod gun in
        /// both hands) takes Armour_C's place.</summary>
        private static string Prefix => Guns ? "guns_" : "";
        public static bool Guns => string.Equals(BotArgs.Bot, "slap_guns", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested) return;
            if (FindFirstObjectByType<SlapPlaythrough>() != null) return;
            var go = new GameObject("[SlapPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<SlapPlaythrough>();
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
            string line = $"[SlapBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private IEnumerator Run()
        {
            yield return BotClock.Wait(1f);
            Directory.CreateDirectory(Path.Combine(BotArgs.RunDir, "shots"));
            GameManager gm = GameManager.Instance;
            gm.LoadLevel("AiTest");
            float t0 = BotClock.Now;
            while ((SceneManager.GetActiveScene().name != "AiTest" || !gm.IsPlaying) && BotClock.Now - t0 < 30f) yield return null;
            yield return BotClock.Wait(1f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Health health = lucy.GetComponentInChildren<Health>();
            TankController tank = lucy.GetComponent<TankController>();
            health.SetInvulnerable(true);
            SoldierBrain armour = GameObject.Find("Armour_C")?.GetComponent<SoldierBrain>();
            if (armour == null) { Record("armour_in_room", false, "no Armour_C (AiTestSetup.BuildAiTest)"); Finish(); yield break; }
            if (Guns)
            {
                // The hall's armour in Armour_C's place, spawned as a room spawns it (EnemySpawn: the prefab, the voice, the pod buzz).
                var marker = new GameObject("Armour_Guns");
                marker.SetActive(false);
                marker.transform.SetPositionAndRotation(armour.transform.position, armour.transform.rotation);
                marker.AddComponent<EnemySpawn>().kind = "power_armour_guns";
                armour.gameObject.SetActive(false);
                marker.SetActive(true);
                yield return null;
                armour = GameObject.Find("Armour_Guns")?.GetComponent<SoldierBrain>();
                if (armour == null) { Record("guns_armour_spawns", false, "no power_armour_guns prefab (InvectorEnemyFactory.BuildEnemyPrefabs)"); Finish(); yield break; }
                yield return BotClock.Wait(0.8f);
            }
            foreach (SoldierBrain b in FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None))
                if (b != armour) b.gameObject.SetActive(false);
            DummyShooter gun = armour.Gun;
            EnemyGun arm = armour.GetComponent<EnemyGun>();
            Vector3 post = armour.transform.position;
            Quaternion postTurn = armour.transform.rotation;
            Record("the_armour_slaps", gun.Slaps && gun.MeleeKillerId == DummyShooter.SlapKillerId,
                $"{gun.EnemyId}: damage {gun.MeleeDamage:0} range {gun.MeleeRange:0.0} reach {gun.MeleeReach:0.0} killer {gun.MeleeKillerId}");

            // 1. The slap she lives through.
            SlapProbe probe = armour.gameObject.AddComponent<SlapProbe>();
            probe.Begin();
            yield return StandInFront(armour, tank, lucy, 1.6f);
            if (!gun.HoldsSlot) { yield return Shot("0_rest_hands_on_the_gun"); yield return CloseShot("0_rest_hands_on_the_gun", armour.transform); }
            t0 = BotClock.Now;
            while (!(gun.HoldsSlot && gun.CurrentAttack == DummyShooter.Attack.Melee) && BotClock.Now - t0 < 12f) yield return null;
            if (!gun.HoldsSlot) { Record("the_wind_up", false, "no melee aim in 12 s"); Finish(); yield break; }
            float aimAt = Time.time;
            DevlogClip.Close(Prefix + "slap_lands", focus, t => shotFrom - t.position, Vector3.Distance(shotFrom, shotAt), 0f);
            health.SetInvulnerable(false);
            health.SetHealth(health.MaxHealth);
            float hp = health.CurrentHealth;
            int strikes = gun.MeleeStrikes;
            bool cockShot = false;
            float cocked = float.MinValue;
            while (gun.MeleeStrikes == strikes && Time.time - aimAt < 4f)
            {
                if (arm.SlapArmed) cocked = Mathf.Max(cocked, arm.SlapHandLocal.x);
                if (!cockShot && gun.Current == DummyShooter.State.Telegraph && gun.TelegraphProgress > 0.5f)
                {
                    cockShot = true;
                    yield return Shot("1_wind_up");
                    yield return CloseShot("1_wind_up", armour.transform);
                    yield return RoomShot("1_wind_up_room");
                }
                yield return null;
            }
            float timeToHit = Time.time - aimAt;
            Record("the_wind_up", cockShot && cocked > 0.1f, $"armed: the free hand {cocked:0.00} m right of the left shoulder (across the chest); {timeToHit:0.00} s from the aim to the hit, the contact {gun.LastSlapContactDelay:0.000} s after the strike started");
            PlayerKnockdown down = lucy.GetComponent<PlayerKnockdown>();
            float dealt = hp - health.CurrentHealth;
            yield return Shot("2_contact");
            yield return RoomShot("2_contact_room");
            Record("the_slap_lands", down != null && down.IsDown && dealt > 0f,
                $"damage {dealt:0.0} (slap {DummyShooter.SlapDamage:0} by the difficulty), push {gun.LastSlapPush.magnitude:0.0} m/s, line '{armour.GetComponent<Bark>()?.Shown}'");
            if (down == null) { Finish(); yield break; }
            float hitAt = Time.time;
            bool flight = false, floor = false, rising = false;
            while (down.IsDown && Time.time - hitAt < 5f)
            {
                float t = Time.time - hitAt;
                if (!flight && t > 0.2f) { flight = true; yield return Shot("3_follow_through"); yield return CloseShot("3_follow_through", armour.transform); yield return RoomShot("3_follow_through_room"); continue; }
                if (!probe.BackShot && probe.BackAt > 0f && Time.time - probe.BackAt > 0.05f)
                {
                    probe.BackShot = true;
                    probe.BackShotName = $"{Prefix}slap_{shotIndex + 1:00}_8_hand_back_on_grip.png";
                    yield return Shot("8_hand_back_on_grip");
                    yield return CloseShot("8_hand_back_on_grip", armour.transform);
                    continue;
                }
                if (!floor && t > 0.95f && down.Current == PlayerKnockdown.Phase.Down) { floor = true; yield return Shot("4_on_the_floor"); yield return RoomShot("4_on_the_floor_room"); continue; }
                if (!rising && down.Current == PlayerKnockdown.Phase.GettingUp && t > 0f)
                {
                    rising = true;
                    yield return BotClock.Wait(PlayerKnockdown.GetUpSeconds * 0.45f);
                    yield return Shot("5_getting_up");
                }
                yield return null;
            }
            yield return BotClock.Wait(0.2f);
            yield return Shot("6_standing");
            Record("she_gets_up", !down.IsDown && tank.enabled && !tank.MovementLocked,
                $"down {down.LastDownSeconds:0.00} s, the hips thrown {down.LastThrowDistance:0.00} m, controls {(tank.enabled && !tank.MovementLocked ? "back" : "off")}");
            yield return DevlogClip.End(0.8f);
            probe.End();
            Record("the_free_hand", probe.HandsOk(out string hands), hands);
            if (probe.BackShot) Debug.Log("[SlapBot] the still of the hand back on the grip: " + probe.BackShotName);
            health.SetInvulnerable(true);
            health.SetHealth(health.MaxHealth);
            if (Guns)
            {
                // After a slap the pod gun still sweeps and buzzes: she stands 7 m ahead.
                PodBuzz buzz = armour.GetComponent<PodBuzz>();
                yield return StandInFront(armour, tank, lucy, 7f);
                int rounds0 = gun.RoundsFired, bursts0 = buzz != null ? buzz.Bursts : 0;
                bool heard = false, sweep = false;
                DevlogClip.Close(Prefix + "sweep_after_slap", focus, t => shotFrom - t.position, Vector3.Distance(shotFrom, shotAt) + 2f, 0f);
                t0 = BotClock.Now;
                while (gun.RoundsFired - rounds0 < DummyShooter.SweepRounds && BotClock.Now - t0 < 20f)
                {
                    if (gun.CurrentAttack == DummyShooter.Attack.Sweep && gun.HoldsSlot) sweep = true;
                    if (buzz != null && buzz.Playing) heard = true;
                    yield return null;
                }
                sweep |= gun.CurrentAttack == DummyShooter.Attack.Sweep;
                yield return BotClock.Wait(0.5f);
                yield return DevlogClip.End();
                heard |= buzz != null && buzz.Bursts > bursts0;
                Record("the_sweep_and_buzz_after", sweep && heard && gun.RoundsFired - rounds0 >= DummyShooter.SweepRounds && buzz != null && buzz.Bursts > bursts0,
                    $"sweep aim {sweep}, rounds {gun.RoundsFired - rounds0}, buzz heard {heard}, bursts {(buzz != null ? buzz.Bursts - bursts0 : -1)}");
            }
            yield return BotClock.Wait(2.5f);

            // 2. The fatal slap: at 1 HP with no second wind. A killer id left from before does not count. She stands in front of him
            // and waits for his melee aim; when no aim comes, or the strike does not kill her, she stands in front again: 3 strikes at most.
            GlorifiedBody.UI.DeathMenuUI.LastKillerId = "";
            health.SetSecondWindEnabled(false);
            int fatalTries = 0, fatalAims = 0;
            var fatalLog = new List<string>();
            bool clipOpen = false;
            while (fatalTries < 3 && !health.IsDead)
            {
                fatalTries++;
                health.SetInvulnerable(true);
                health.SetHealth(health.MaxHealth);
                t0 = BotClock.Now;
                while (down.IsDown && BotClock.Now - t0 < 6f) yield return null; // up again after a strike that did not kill
                // He walks back after the first slap, at times with his back on Wall_North: the line from his muzzle to her chest then
                // goes through the wall and DummyShooter starts no aim (Sees). He goes back to his post in the open first.
                UnityEngine.AI.NavMeshAgent nav = armour.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (nav != null && nav.enabled && nav.isOnNavMesh) nav.Warp(post); else armour.transform.position = post;
                armour.transform.rotation = postTurn;
                yield return BotClock.Wait(0.3f);
                yield return StandInFront(armour, tank, lucy, 1.6f);
                t0 = BotClock.Now;
                int restands = 0, frames = 0, holdF = 0, sheathF = 0, downF = 0, blindF = 0, reachF = 0;
                float far = 0f;
                var phases = new HashSet<string>();
                string blocker = null;
                while (!(gun.HoldsSlot && gun.CurrentAttack == DummyShooter.Attack.Melee) && BotClock.Now - t0 < 12f)
                {
                    // The gates of DummyShooter's aim, counted by frame (the log of a try with no aim).
                    frames++;
                    if (gun.HoldFire) holdF++;
                    if (gun.Sheathed) sheathF++;
                    if (PlayerKnockdown.Down(lucy)) downF++;
                    Vector3 herChest = lucy.transform.position + Vector3.up * GlorifiedBody.Characters.Body.ChestHeight;
                    if (!gun.Sees(herChest))
                    {
                        blindF++;
                        if (blocker == null && Physics.Linecast(gun.FromCover ? armour.transform.position + Vector3.up * GlorifiedBody.Characters.Body.MuzzleHeight : gun.Muzzle, herChest, out RaycastHit bh, 1, QueryTriggerInteraction.Ignore))
                            blocker = $"{bh.collider.name} (layer {LayerMask.LayerToName(bh.collider.gameObject.layer)}, {bh.distance:0.00} m, cover {gun.FromCover}, muzzle override {(gun.MuzzleOverride != null ? gun.MuzzleOverride.name : "none")})";
                    }
                    if (gun.HerInReach) reachF++;
                    phases.Add(armour.Current.ToString());
                    // He walks back to his post after the first slap: she stands in front of him again when he is out of his reach.
                    float apart = Vector3.Distance(lucy.transform.position, armour.transform.position);
                    far = Mathf.Max(far, apart);
                    if (apart > gun.MeleeRange * 0.9f && !gun.HoldsSlot)
                    {
                        restands++;
                        yield return StandInFront(armour, tank, lucy, 1.6f);
                        continue;
                    }
                    yield return null;
                }
                if (!(gun.HoldsSlot && gun.CurrentAttack == DummyShooter.Attack.Melee))
                {
                    fatalLog.Add($"strike {fatalTries}: no melee aim in 12 s (attack {gun.CurrentAttack}, state {gun.Current}, {restands} stands again, at most {far:0.0} m apart; of {frames} frames: hold fire {holdF}, sheathed {sheathF}, she down {downF}, no sight {blindF}, in reach {reachF}; phases {string.Join("/", phases)}; the sight hits {blocker ?? "-"})");
                    continue;
                }
                fatalAims++;
                if (!clipOpen) { DevlogClip.Close(Prefix + "slap_kills", focus, t => shotFrom - t.position, Vector3.Distance(shotFrom, shotAt), 0f); clipOpen = true; }
                health.SetInvulnerable(false);
                health.SetHealth(1f);
                strikes = gun.MeleeStrikes;
                t0 = BotClock.Now;
                while (gun.MeleeStrikes == strikes && BotClock.Now - t0 < 4f) yield return null;
                yield return BotClock.Wait(0.5f);
                fatalLog.Add($"strike {fatalTries}: {(gun.MeleeStrikes != strikes ? "struck" : "no strike in 4 s")}, dead {health.IsDead}");
            }
            Record("the_fatal_wind_up", fatalAims > 0, $"{fatalAims} melee aims in {fatalTries} tries: {string.Join("; ", fatalLog)}");
            if (!clipOpen) DevlogClip.Close(Prefix + "slap_kills", focus, t => shotFrom - t.position, Vector3.Distance(shotFrom, shotAt), 0f);
            yield return Shot("7_fatal_fall");
            PlayerDeathFall fall = lucy.GetComponent<PlayerDeathFall>();
            Record("the_fatal_slap", health.IsDead && GlorifiedBody.UI.DeathMenuUI.LastKillerId == DummyShooter.SlapKillerId && fall != null && fall.Fallen,
                $"dead {health.IsDead}, killer '{GlorifiedBody.UI.DeathMenuUI.LastKillerId}', push {(fall != null ? fall.LastPush : 0f):0.0} m/s, line '{armour.GetComponent<Bark>()?.Shown}'");
            yield return DevlogClip.End(1.0f);
            Finish();
        }

        /// <summary>The armour alerted and standing; she stands the distance in front of him, facing him. The stills' camera stands in
        /// front of him past her, a little to his left, so the swing and the throw (to his left) both show.</summary>
        private IEnumerator StandInFront(SoldierBrain armour, TankController tank, GameObject lucy, float distance)
        {
            armour.Alert("sight", callOthers: false);
            float t0 = BotClock.Now;
            while (!(armour.Alerted && !armour.Gun.HoldsSlot) && BotClock.Now - t0 < 10f) yield return null;
            Vector3 f = armour.transform.forward;
            f.y = 0f;
            f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            Vector3 left = Vector3.Cross(f, Vector3.up);
            Vector3 at = armour.transform.position + f * distance;
            tank.Teleport(new Vector3(at.x, lucy.transform.position.y, at.z), Quaternion.LookRotation(-f).eulerAngles.y);
            Vector3 root = armour.transform.position;
            shotAt = root + f * 1.3f + left * 1.3f + Vector3.up * 1.2f;
            // The camera in front of him past her, a little to his left; a wall or a pillar in the line: another side.
            int mask = ~LayerMask.GetMask("Player", "Enemy", "BodyPart", "Debris", "Ignore Raycast");
            Vector3 chest = root + Vector3.up * 1.8f;
            shotFrom = root + f * 7.5f + left * 2.2f + Vector3.up * 1.9f;
            foreach (float yaw in new[] { 17f, -17f, 45f, -45f, 75f, -75f })
            {
                foreach (float far in new[] { 7.5f, 5.5f })
                {
                    Vector3 from = shotAt + Quaternion.AngleAxis(-yaw, Vector3.up) * f * far + Vector3.up * 0.7f;
                    if (Physics.Linecast(from, chest, mask, QueryTriggerInteraction.Ignore) || Physics.Linecast(from, shotAt, mask, QueryTriggerInteraction.Ignore)
                        || Physics.CheckSphere(from, 0.3f, mask, QueryTriggerInteraction.Ignore)) continue;
                    shotFrom = from;
                    goto Chosen;
                }
            }
            Chosen:
            if (focus == null) focus = new GameObject("[SlapFocus]").transform;
            focus.position = shotAt;
            yield return BotClock.Wait(0.3f);
        }

        /// <summary>After every LateUpdate of the frame (LateShots, order 10000): the poses of LateUpdate (the slap's arm, the get-up)
        /// are on the bones. The armour's animator updates with the physics, so a still taken in the coroutine showed the raw clip pose.
        /// (WaitForEndOfFrame does not come in the batch editor.)</summary>
        private IEnumerator Shot(string moment)
        {
            Vector3 from = shotFrom, at = shotAt;
            string path = Path.Combine(BotArgs.RunDir, "shots", $"{Prefix}slap_{++shotIndex:00}_{moment}.png");
            yield return LateShots.Take(() =>
            {
                Camera main = Camera.main;
                var obj = new GameObject("[SlapShotCamera]");
                Camera cam = obj.AddComponent<Camera>();
                if (main != null) cam.CopyFrom(main);
                cam.fieldOfView = 45f;
                cam.nearClipPlane = 0.05f;
                obj.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                cam.enabled = false;
                ShotRenderer.Render(cam, path, 1920, 1080, useTargetTexture: true);
                Destroy(obj);
            });
        }

        /// <summary>A close still of his upper body and the gun, from his front left (the free arm and the fore grip show).</summary>
        private IEnumerator CloseShot(string moment, Transform armour)
        {
            Vector3 f = armour.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            Vector3 left = Vector3.Cross(f, Vector3.up);
            Vector3 chest = armour.position + Vector3.up * 1.7f;
            Vector3 from = chest + (f * 0.8f + left * 0.6f).normalized * 4.2f + Vector3.up * 0.3f;
            string path = Path.Combine(BotArgs.RunDir, "shots", $"{Prefix}slap_{++shotIndex:00}_{moment}_close.png");
            yield return LateShots.Take(() =>
            {
                Camera main = Camera.main;
                var obj = new GameObject("[SlapCloseCamera]");
                Camera cam = obj.AddComponent<Camera>();
                if (main != null) cam.CopyFrom(main);
                cam.fieldOfView = 50f;
                cam.nearClipPlane = 0.05f;
                obj.transform.SetPositionAndRotation(from, Quaternion.LookRotation(chest - from));
                cam.enabled = false;
                ShotRenderer.Render(cam, path, 1920, 1080, useTargetTexture: true);
                Destroy(obj);
            });
        }

        /// <summary>The frame of the room's fixed camera (what the player sees).</summary>
        private IEnumerator RoomShot(string moment)
        {
            string path = Path.Combine(BotArgs.RunDir, "shots", $"{Prefix}slap_{++shotIndex:00}_{moment}.png");
            yield return LateShots.Take(() =>
            {
                Camera main = Camera.main;
                if (main != null) ShotRenderer.Render(main, path, 1920, 1080, useTargetTexture: true);
            });
        }

        /// <summary>Runs a still after every other LateUpdate of the frame.</summary>
        [DefaultExecutionOrder(10000)]
        private sealed class LateShots : MonoBehaviour
        {
            private static LateShots instance;
            private Action pending;

            public static IEnumerator Take(Action shot)
            {
                if (instance == null)
                {
                    var go = new GameObject("[SlapLateShots]");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<LateShots>();
                }
                instance.pending = shot;
                while (instance.pending != null) yield return null;
            }

            private void LateUpdate()
            {
                if (pending == null) return;
                Action shot = pending;
                pending = null;
                shot();
            }
        }

        /// <summary>
        /// The free hand and the gun through one slap, read after every LateUpdate (order 10000): the left hand's gap to the fore grip
        /// (EnemyGun.LeftGripGap) at rest, armed and after the recover, the hand's speed in the recover (a snap), the turn of the
        /// muzzle in his frame and how far ahead of the chest it stays (a gun that flips or a pod through the body), and the laser
        /// and the rounds while the slap runs.
        /// </summary>
        [DefaultExecutionOrder(10000)]
        private sealed class SlapProbe : MonoBehaviour
        {
            private DummyShooter shooter;
            private EnemyGun arm;
            private Transform leftHand, rightHand, chest;
            private Vector3 restRightLocal;
            private float rightDrift;
            private LineRenderer laser;
            private bool on;
            private Vector3 lastHand;
            private Vector3 restMuzzle;
            private readonly List<float> restGaps = new List<float>();
            private float armedGap = float.MaxValue, muzzleTurn, muzzleAheadMin = float.MaxValue, restAhead, recoverSpeed;
            private int laserFrames, rounds0, roundsInSlap = -1, aimFrames;
            private float swing0 = -1f;
            public float BackAt { get; private set; } = -1f;
            public bool BackShot;
            public string BackShotName = "";

            private void Awake()
            {
                shooter = GetComponent<DummyShooter>();
                arm = GetComponent<EnemyGun>();
                Animator animator = GetComponent<Animator>();
                leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                foreach (LineRenderer line in GetComponentsInChildren<LineRenderer>(true)) if (line.name == "Laser") laser = line;
            }

            public void Begin()
            {
                on = true;
                rounds0 = shooter.RoundsFired;
                lastHand = leftHand.position;
            }

            public void End() => on = false;

            private Vector3 Local(Vector3 v) => transform.InverseTransformDirection(v);

            private void LateUpdate()
            {
                if (!on || arm.Muzzle == null) return;
                float dt = Mathf.Max(1e-4f, Time.deltaTime);
                Vector3 muzzleDir = Local(arm.Muzzle.forward);
                float ahead = Vector3.Dot(arm.Muzzle.position - chest.position, transform.forward);
                bool slapping = shooter.HoldsSlot && shooter.CurrentAttack == DummyShooter.Attack.Melee;
                float since = Time.time - shooter.SlapSwingStart;
                bool afterStrike = swing0 > 0f && shooter.SlapSwingStart >= swing0;
                if (!shooter.HoldsSlot && swing0 < 0f)
                {
                    if (arm.LeftGripGap >= 0f) restGaps.Add(arm.LeftGripGap);
                    restMuzzle = muzzleDir;
                    restAhead = ahead;
                    if (arm.Model != null) restRightLocal = arm.RightHandOnGun;
                }
                if (slapping)
                {
                    aimFrames++;
                    if (swing0 < 0f && shooter.SlapSwinging) swing0 = shooter.SlapSwingStart;
                    if (arm.SlapArmed && arm.LeftGripGap >= 0f) armedGap = Mathf.Min(armedGap, arm.LeftGripGap);
                }
                bool inSlap = slapping || (afterStrike && since < DummyShooter.SlapStrikeSeconds + 0.6f + 0.2f);
                if (inSlap && restMuzzle != Vector3.zero)
                {
                    muzzleTurn = Mathf.Max(muzzleTurn, Vector3.Angle(restMuzzle, muzzleDir));
                    muzzleAheadMin = Mathf.Min(muzzleAheadMin, ahead);
                    if (arm.Model != null) rightDrift = Mathf.Max(rightDrift, Vector3.Distance(arm.Model.TransformPoint(restRightLocal), arm.Model.TransformPoint(arm.RightHandOnGun)));
                    if (laser != null && laser.enabled) laserFrames++;
                }
                if (afterStrike && roundsInSlap < 0 && since > DummyShooter.SlapStrikeSeconds + 0.6f) roundsInSlap = shooter.RoundsFired - rounds0;
                // The recover: from the end of the hold to the hand back on the grip.
                if (afterStrike && since > DummyShooter.SlapStrikeSeconds + 0.25f && since < DummyShooter.SlapStrikeSeconds + 0.25f + 0.5f)
                    recoverSpeed = Mathf.Max(recoverSpeed, (leftHand.position - lastHand).magnitude / dt);
                if (afterStrike && BackAt < 0f && since > DummyShooter.SlapStrikeSeconds && arm.LeftGripGap >= 0f && arm.LeftGripGap < RestGap() + 0.03f && arm.SlapWeight <= 0f)
                    BackAt = Time.time;
                lastHand = leftHand.position;
            }

            private float RestGap()
            {
                if (restGaps.Count == 0) return 0f;
                var sorted = restGaps.OrderBy(g => g).ToList();
                return sorted[sorted.Count / 2];
            }

            public bool HandsOk(out string detail)
            {
                bool twoHands = arm.ForeGrip != null;
                float back = BackAt > 0f && swing0 > 0f ? BackAt - swing0 : -1f;
                float due = DummyShooter.SlapStrikeSeconds + 0.25f + 0.35f; // the strike, the hold, the recover (EnemyGun)
                detail = $"{shooter.EnemyId}: fore grip {(twoHands ? "yes" : "no")}, the left wrist {RestGap():0.000} m from it at rest, "
                       + $"{(armedGap < float.MaxValue ? armedGap : -1f):0.00} m when armed, back on it {back:0.00} s after the strike (due {due:0.00}); "
                       + $"the hand's top speed in the recover {recoverSpeed:0.0} m/s; the muzzle turned {muzzleTurn:0} deg in his frame, "
                       + $"{muzzleAheadMin:0.00} m ahead of the chest at the least (rest {restAhead:0.00}), the right hand {rightDrift:0.000} m off its place on the gun at most; laser frames {laserFrames}, rounds {roundsInSlap}, aim frames {aimFrames}";
                if (!twoHands) return aimFrames > 0 && laserFrames == 0 && roundsInSlap == 0;
                return armedGap > 0.12f && back > 0f && back <= due + 0.15f && recoverSpeed < 12f && muzzleTurn < 60f
                       && muzzleAheadMin > 0.1f && rightDrift < 0.08f && laserFrames == 0 && roundsInSlap == 0;
            }
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"").Append(Guns ? "slap_guns" : "slap").Append("\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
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
            Debug.Log($"[SlapBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("slap_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
