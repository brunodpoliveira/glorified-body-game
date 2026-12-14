using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The choke bot (Bruno, 2026-11-18: the lifted enemy "set upright and holding their throat like in ref pics", with kicks and
    /// arms that fight the grip, a random animation each time). In AI TEST she lifts the soldier and the guard four times, each
    /// time with another variant (Bicycle/Clutcher, Flutter/Fighter, Thrash/Reacher, Dangle/Clutcher), holds each lift 5 s, then
    /// drops it, and at the end throws one (it flies limp). Each lift: a close clip, three stills, and the numbers (upright, the
    /// hand at the throat, the kick of the feet). Active only when BotArgs.Bot == "choke":
    /// tools/unity.sh play AiTest Main_Menu choke 300 (stills), tools/unity.sh record AiTest Main_Menu choke 300 (clips).
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class ChokePlaythrough : MonoBehaviour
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

        public static bool IsRequested => string.Equals(BotArgs.Bot, "choke", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested) return;
            if (FindFirstObjectByType<ChokePlaythrough>() != null) return;
            var go = new GameObject("[ChokePlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<ChokePlaythrough>();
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
            string line = $"[ChokeBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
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
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            TankController tank = lucy.GetComponent<TankController>();
            stats.RegenPaused = true;

            EnemyRagdoll soldier = GameObject.Find("Soldier_A")?.GetComponent<EnemyRagdoll>();
            EnemyRagdoll guard = GameObject.Find("Guard_B")?.GetComponent<EnemyRagdoll>();
            if (soldier == null || guard == null) { Record("figures_in_room", false, "no Soldier_A or Guard_B (AiTestSetup.BuildAiTest)"); Finish(); yield break; }
            foreach (string other in new[] { "Armour_C", "Gasser_D" }) GameObject.Find(other)?.SetActive(false);
            // No shots: a hit on the floater (or on her) ends the hold.
            foreach (DummyShooter gun in FindObjectsByType<DummyShooter>(FindObjectsSortMode.None)) gun.enabled = false;

            int[] variants = { 0, 5, 10, 3 }; // legs = v % 4, temperament = v / 4
            for (int i = 0; i < variants.Length; i++)
            {
                EnemyRagdoll body = i % 2 == 0 ? soldier : guard;
                yield return StandBefore(tank, body.transform, 3.2f);
                stats.DebugSet(PsychicStats.MaxNalcon, 0f);
                ChokeHold.ForcedVariant = variants[i];
                if (!standing.ContainsKey(body.name))
                {
                    FootShot(body, $"{body.name}_feet_standing", lucy.transform);
                    standingAnkle[body.name] = Ankle(body);
                    Record($"{body.name}_feet_standing", true, FootReport(body, true));
                }
                powers.Select(PowerKind.Telekinesis);
                powers.FireAt(powers.Selected, 1f, body.GetComponent<LockOnTargetable>(), 1f);
                yield return Hold(body, lucy.transform, $"choke_{i + 1}", 5f);
                TelekinesisLift lift = body.GetComponent<TelekinesisLift>();
                if (lift != null) lift.Release(null);
                t0 = BotClock.Now;
                while (body.Current != EnemyRagdoll.State.Animated && BotClock.Now - t0 < 9f) yield return null;
                yield return BotClock.Wait(0.8f);
            }

            // The throw: the choke lets go and the body flies limp.
            yield return StandBefore(tank, soldier.transform, 3.2f);
            stats.DebugSet(PsychicStats.MaxNalcon, 0f);
            powers.FireAt(powers.Selected, 1f, soldier.GetComponent<LockOnTargetable>(), 1f);
            DevlogClip.Close("choke_throw", soldier.Hips, t => Side(lucy.transform, t), 3.6f, 0.2f);
            yield return BotClock.Wait(2f);
            TelekinesisLift thrown = soldier.GetComponent<TelekinesisLift>();
            bool launched = thrown != null && thrown.Launch(soldier.transform.position + lucy.transform.right * 5f, null);
            yield return null;
            yield return null;
            bool limp = !soldier.Choking && soldier.Parts.Skip(1).All(p => !p.isKinematic);
            Record("the_throw_flies_limp", launched && limp, $"launched={launched} choking={soldier.Choking} state={soldier.Current}");
            yield return DevlogClip.End(1.5f);
            Finish();
        }

        /// <summary>She stands the distance in front of the figure, facing it.</summary>
        private static IEnumerator StandBefore(TankController tank, Transform figure, float distance)
        {
            Vector3 front = figure.forward;
            front.y = 0f;
            front = front.sqrMagnitude > 0.01f ? front.normalized : Vector3.forward;
            Vector3 at = figure.position + front * distance;
            tank.Teleport(at, Quaternion.LookRotation(-front).eulerAngles.y);
            yield return BotClock.Wait(0.4f);
        }

        /// <summary>The camera's side: between her and the figure, turned 50 degrees (she does not block it).</summary>
        private static Vector3 Side(Transform her, Transform target)
        {
            Vector3 toHer = her.position - target.position;
            toHer.y = 0f;
            return Quaternion.Euler(0f, 50f, 0f) * (toHer.sqrMagnitude > 0.01f ? toHer.normalized : Vector3.back);
        }

        // ---- The feet (Bruno, 2026-11-21: "the chars have clown shoes when they are lifted"): the ankle and the toe joint, standing vs lifted.
        private readonly Dictionary<string, (Quaternion foot, Quaternion toes)> standing = new Dictionary<string, (Quaternion, Quaternion)>();

        private readonly Dictionary<string, float> standingAnkle = new Dictionary<string, float>();

        private static float Ankle(EnemyRagdoll body)
        {
            Animator a = body.GetComponent<Animator>();
            Transform knee = a.GetBoneTransform(HumanBodyBones.LeftLowerLeg), foot = a.GetBoneTransform(HumanBodyBones.LeftFoot), toes = a.GetBoneTransform(HumanBodyBones.LeftToes);
            return knee != null && foot != null && toes != null ? Vector3.Angle(foot.position - knee.position, toes.position - foot.position) : 0f;
        }

        private string FootReport(EnemyRagdoll body, bool keep)
        {
            Animator a = body.GetComponent<Animator>();
            Transform knee = a.GetBoneTransform(HumanBodyBones.LeftLowerLeg), foot = a.GetBoneTransform(HumanBodyBones.LeftFoot), toes = a.GetBoneTransform(HumanBodyBones.LeftToes);
            if (knee == null || foot == null || toes == null) return "no toes bone";
            float ankle = Vector3.Angle(foot.position - knee.position, toes.position - foot.position);
            if (keep) standing[body.name] = (foot.localRotation, toes.localRotation);
            string delta = "";
            if (standing.TryGetValue(body.name, out var st))
            {
                Quaternion turn = Quaternion.Inverse(st.foot) * foot.localRotation;
                Vector3 axis = (Quaternion.Inverse(foot.rotation) * (toes.position - foot.position)).normalized; // the foot line in the foot's space
                turn.ToAngleAxis(out float angle, out Vector3 turnAxis);
                float twist = Vector3.Dot(turnAxis.normalized, axis) * angle;
                delta = $" foot turned {Quaternion.Angle(st.foot, foot.localRotation):0} deg (twist about its line {twist:0}), toe joint {Quaternion.Angle(st.toes, toes.localRotation):0} deg";
            }
            return $"ankle {ankle:0} deg{delta}";
        }

        private void FootShot(EnemyRagdoll body, string moment, Transform her)
        {
            Transform foot = body.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.LeftFoot);
            Vector3 side = Quaternion.Euler(0f, 90f, 0f) * Side(her, body.transform);
            Shot(moment, foot.position + side * 1.1f + Vector3.up * 0.15f, foot.position);
        }

        private IEnumerator Hold(EnemyRagdoll body, Transform her, string name, float seconds)
        {
            Animator animator = body.GetComponent<Animator>();
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            float t0 = BotClock.Now;
            while (body.Current != EnemyRagdoll.State.Held && BotClock.Now - t0 < 2f) yield return null;
            ChokeHold choke = body.Choke;
            if (!body.Choking || choke == null)
            {
                Record(name, false, $"no choke: state={body.Current}");
                yield break;
            }
            DevlogClip.Close(name, body.Hips, t => Side(her, t), 4.0f, -0.1f); // the whole body: the kicks show
            float upright = 1f, nearHand = float.MaxValue, footLow = float.MaxValue, footHigh = float.MinValue;
            var actions = new HashSet<string>();
            float[] stills = { 1.0f, 2.5f, 4.2f };
            int next = 0;
            t0 = BotClock.Now;
            while (BotClock.Now - t0 < seconds && body.Choking)
            {
                yield return null;
                float t = BotClock.Now - t0;
                if (t < 0.6f) continue;
                upright = Mathf.Min(upright, Vector3.Dot((head.position - body.Hips.position).normalized, Vector3.up));
                bool leftAt = choke.LeftAction == ChokeHold.Arm.Clutch || choke.LeftAction == ChokeHold.Arm.Pry;
                bool rightAt = choke.RightAction == ChokeHold.Arm.Clutch || choke.RightAction == ChokeHold.Arm.Pry;
                if (leftAt) nearHand = Mathf.Min(nearHand, Vector3.Distance(leftHand.position, choke.Throat));
                if (rightAt) nearHand = Mathf.Min(nearHand, Vector3.Distance(rightHand.position, choke.Throat));
                float foot = leftFoot.position.y - body.Hips.position.y;
                footLow = Mathf.Min(footLow, foot);
                footHigh = Mathf.Max(footHigh, foot);
                actions.Add($"{choke.LeftAction}/{choke.RightAction}");
                if (next < stills.Length && t >= stills[next])
                {
                    Vector3 point = body.Hips.position - Vector3.up * 0.05f;
                    Vector3 side = Side(her, body.Hips);
                    Shot($"{name}_{stills[next]:0.0}s", point + side * 3.6f + Vector3.up * 0.2f, point);
                    if (next == 1)
                    {
                        FootShot(body, $"{name}_feet_lifted", her);
                        // The toes point down at most ChokeHold.MaxPoint from standing, plus a margin for the kick.
                        float bend = standingAnkle.TryGetValue(body.name, out float stand) ? stand - Ankle(body) : 0f;
                        Record($"{name}_feet_lifted", bend <= ChokeHold.MaxPoint + 8f, $"{choke.LegPattern}: bent {bend:0} deg from standing, " + FootReport(body, false));
                    }
                    next++;
                }
            }
            yield return DevlogClip.End();
            string detail = $"{body.name} {choke.LegPattern}/{choke.Temperament}: upright>={upright:0.00} hand to throat {nearHand:0.000} m, "
                            + $"foot kick {footHigh - footLow:0.00} m, arms {string.Join(" ", actions)}";
            bool handOk = nearHand < 0.22f || actions.All(a => !a.Contains("Clutch") && !a.Contains("Pry"));
            // The legs move: the foot kick is over 0.03 m, or over 0.01 m for the Dangle (its twitch is Perlin noise cubed on a seed
            // that is not fixed, so in some holds the hanging legs move only a little; the other patterns kick).
            float kickMin = choke.LegPattern == ChokeHold.Legs.Dangle ? 0.01f : 0.03f;
            Record(name, upright > 0.85f && handOk && footHigh - footLow > kickMin, detail + $" (kick limit {kickMin:0.00} m)");
        }

        private void Shot(string moment, Vector3 from, Vector3 at)
        {
            shotIndex++;
            Camera main = Camera.main;
            var obj = new GameObject("[ChokeShotCamera]");
            Camera cam = obj.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.05f;
            obj.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            cam.enabled = false;
            ShotRenderer.Render(cam, Path.Combine(BotArgs.RunDir, "shots", $"choke_{shotIndex:00}_{moment}.png"), useTargetTexture: true);
            Destroy(obj);
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            ChokeHold.ForcedVariant = -1;
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"choke\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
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
            Debug.Log($"[ChokeBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("choke_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
