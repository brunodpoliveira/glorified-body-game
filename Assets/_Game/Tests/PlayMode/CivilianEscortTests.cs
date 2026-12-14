#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The escort (round 160, DEMO_PLAN §3.3 item 8): a soldier in a fight takes a living civilian near her out of danger,
    /// walking backward between her and the civilian, his free hand on its shoulder. In the KIT TEST room. Batch:
    /// tools/unity.sh test playmode CivilianEscortTests.
    /// </summary>
    public class CivilianEscortTests
    {
        private const string Room = "KitTest";
        private GameObject lucy;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_escort_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel(Room);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == Room && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            Bark.ResetVoices();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator ASoldier_LeadsACivilianAwayFromHer_FacingHer_HisFreeHandOnIt()
        {
            Assert.IsNull(GameObject.Find("Guard_K3").GetComponent<CivilianEscort>(), "only the soldiers escort");
            GameObject lab = GameObject.Find("Lab_K4");
            GameObject soldier = GameObject.Find("Soldier_K1");
            CivilianEscort escort = soldier.GetComponent<CivilianEscort>();
            Assert.IsNotNull(escort, "a soldier can escort");
            lucy.GetComponent<TankController>().Teleport(lab.transform.position + new Vector3(0f, 0f, -5f), 0f);
            Assert.IsTrue(NavMesh.SamplePosition(lab.transform.position + new Vector3(3f, 0f, 0f), out NavMeshHit near, 1.5f, NavMesh.AllAreas));
            soldier.GetComponent<NavMeshAgent>().Warp(near.position); // within his reach of the civilian
            yield return null;
            // Round 736: the escort's own events (escort_*: the choice, the lead, the stop and its reason), for the log of a failure.
            var events = new List<string>();
            float tEvents = Time.time;
            Action<string, string> note = (evName, evDetail) => { if (evName.StartsWith("escort") || evName == "civilian_care") events.Add($"{Time.time - tEvents:0.0}s {evName} {evDetail}"); };
            GlorifiedBody.DebugTools.RunTelemetry.OnEvent += note;
            foreach (SoldierBrain b in UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None)) b.Alert("test", false);
            float startGap = Flat(lab.transform.position, lucy.transform.position);
            yield return WaitUntil(() => escort.Escorts > 0 && escort.Civilian != null && escort.Civilian.gameObject == lab, 10f);
            Assert.AreEqual(lab, escort.Civilian != null ? escort.Civilian.gameObject : null, "he takes the lab worker near her");
            Assert.AreEqual(CivilianBrain.Phase.Care, lab.GetComponent<CivilianBrain>().Current, "the civilian goes with him");
            yield return WaitUntil(() => escort.Current == CivilianEscort.Step.Lead, 6f);
            Assert.AreEqual(CivilianEscort.Step.Lead, escort.Current, "he reaches it and leads it");
            yield return new WaitForSeconds(1.2f);
            if (escort.Current == CivilianEscort.Step.Lead)
            {
                EnemyGun gun = soldier.GetComponent<EnemyGun>();
                Animator a = soldier.GetComponent<Animator>();
                Vector3 hand = a.GetBoneTransform(HumanBodyBones.LeftHand).position;
                Assert.IsTrue(gun.FreeHandTo.HasValue, "his free hand goes to the civilian");
                float reach = Vector3.Distance(hand, gun.FreeHandTo.Value);
                Transform up = a.GetBoneTransform(HumanBodyBones.LeftUpperArm), low = a.GetBoneTransform(HumanBodyBones.LeftLowerArm), lh = a.GetBoneTransform(HumanBodyBones.LeftHand);
                float arm = Vector3.Distance(up.position, low.position) + Vector3.Distance(low.position, lh.position);
                Debug.Log($"[CivilianEscortTests] the arm: {arm:0.00} m long, the target {Vector3.Distance(up.position, gun.FreeHandTo.Value):0.00} m from the shoulder, the hand {Vector3.Distance(up.position, hand):0.00} m from it");
                float facing = Vector3.Angle(Vector3.ProjectOnPlane(soldier.transform.forward, Vector3.up), Vector3.ProjectOnPlane(lucy.transform.position - soldier.transform.position, Vector3.up));
                float between = Flat(soldier.transform.position, lucy.transform.position) - Flat(lab.transform.position, lucy.transform.position);
                Debug.Log($"[CivilianEscortTests] the lead: hand {reach:0.00} m from the shoulder, facing her within {facing:0} degrees, he is {-between:0.00} m nearer to her than the civilian, gun on his back {soldier.GetComponent<EnemyGun>().Model.parent != a.GetBoneTransform(HumanBodyBones.RightHand)}");
                Assert.Less(reach, 0.35f, "the hand on the shoulder");
                Assert.Less(facing, 60f, "he faces her");
                Assert.Less(between, 0.3f, "he stays between her and the civilian");
            }
            float tLead = Time.time, nextNote = 0f;
            while (escort.Active && Time.time - tLead < CivilianEscort.LeadSeconds + 4f) // the game's own time for the lead, and a margin
            {
                if (Time.time >= nextNote)
                {
                    nextNote = Time.time + 1f;
                    events.Add($"{Time.time - tEvents:0.0}s the civilian {Flat(lab.transform.position, lucy.transform.position):0.0} m from her, {Flat(lab.transform.position, soldier.transform.position):0.00} m from him, {lab.GetComponent<NavMeshAgent>().velocity.magnitude:0.0} m/s");
                }
                yield return null;
            }
            GlorifiedBody.DebugTools.RunTelemetry.OnEvent -= note;
            float endGap = Flat(lab.transform.position, lucy.transform.position);
            string told = string.Join("; ", events);
            Debug.Log($"[CivilianEscortTests] the escort: delivered {escort.Delivered}, the civilian from {startGap:0.0} m to {endGap:0.0} m from her, his lines {Bark.CountOf(soldier)}; the events: {told}");
            Assert.IsFalse(escort.Active, "it ends");
            Assert.AreEqual(1, escort.Delivered, "the civilian is safe; the events: " + told);
            Assert.Greater(endGap, startGap + 2.5f, "further from her");
            Assert.AreNotEqual(CivilianBrain.Phase.Care, lab.GetComponent<CivilianBrain>().Current, "the civilian is free again");
            Assert.AreNotEqual(SoldierBrain.Phase.Care, soldier.GetComponent<SoldierBrain>().Current, "he goes back to the fight");
        }

        [UnityTest]
        public IEnumerator AHurt_EndsTheEscort()
        {
            GameObject lab = GameObject.Find("Lab_K4");
            GameObject soldier = GameObject.Find("Soldier_K1");
            CivilianEscort escort = soldier.GetComponent<CivilianEscort>();
            lucy.GetComponent<TankController>().Teleport(lab.transform.position + new Vector3(0f, 0f, -5f), 0f);
            Assert.IsTrue(NavMesh.SamplePosition(lab.transform.position + new Vector3(3f, 0f, 0f), out NavMeshHit near, 1.5f, NavMesh.AllAreas));
            soldier.GetComponent<NavMeshAgent>().Warp(near.position);
            yield return null;
            foreach (SoldierBrain b in UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None)) b.Alert("test", false);
            yield return WaitUntil(() => escort.Active, 10f);
            Assert.IsTrue(escort.Active);
            soldier.GetComponent<Health>().TakeDamage(5f);
            yield return null;
            Assert.IsFalse(escort.Active, "a hurt ends it");
            Assert.AreNotEqual(CivilianBrain.Phase.Care, lab.GetComponent<CivilianBrain>().Current, "the civilian is free again");
        }

        // ── The free arm's pose audit (Bruno, 2026-12-13: "some animations of the soldier covering the civilian away have it
        // twisted the extended arm in unnatural ways") ──────────────────────────────────────────────────────────────

        /// <summary>The escorts of the audit: the two soldiers of the room (the rifle, the pistol) and a spawned shotgun.</summary>
        public static readonly string[] Escorters = { "Soldier_K1", "Soldier_K2", "soldier_shotgun" };

        /// <summary>
        /// Every frame of the lead, his free arm (HumanArm.Measure) stays inside the human limits: the elbow bends one way and on
        /// its hinge, the forearm rolls under about 90 degrees, the upper arm neither flips about its line nor goes past 60 degrees
        /// behind the chest or across the back, the wrist bends under 75 degrees. She moves round the pair through the lead, so
        /// he walks backward, sideways and stands. GB_ESCORT_STILLS=1 writes stills (GB_ESCORT_TAG: before, after) of the worst
        /// frames and of fixed times to ~/MEGA/glorified/renders/game/escort_arm_2026-12-13/.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator TheFreeArm_StaysInsideHumanLimits([ValueSource(nameof(Escorters))] string who)
        {
            GameObject lab = GameObject.Find("Lab_K4");
            GameObject soldier = GameObject.Find(who);
            if (soldier == null)
            {
                var marker = new GameObject("Escort_" + who);
                marker.SetActive(false);
                marker.transform.position = lab.transform.position + new Vector3(3f, 0f, 0f);
                EnemySpawn es = marker.AddComponent<EnemySpawn>();
                es.kind = who;
                marker.SetActive(true);
                yield return null;
                soldier = GameObject.Find("Escort_" + who);
            }
            Assert.IsNotNull(soldier, $"no figure {who}");
            CivilianEscort escort = soldier.GetComponent<CivilianEscort>();
            Assert.IsNotNull(escort, $"{who} can escort");
            // Only this one escorts: the others cover him.
            foreach (CivilianEscort other in UnityEngine.Object.FindObjectsByType<CivilianEscort>(FindObjectsSortMode.None))
                if (other != escort) other.enabled = false;
            Vector3 herStart = lab.transform.position + new Vector3(0f, 0f, -5f);
            lucy.GetComponent<TankController>().Teleport(herStart, 0f);
            Assert.IsTrue(NavMesh.SamplePosition(lab.transform.position + new Vector3(3f, 0f, 0f), out NavMeshHit near, 1.5f, NavMesh.AllAreas));
            soldier.GetComponent<NavMeshAgent>().Warp(near.position);
            yield return null;
            foreach (SoldierBrain b in UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None)) b.Alert("test", false);
            yield return WaitUntil(() => escort.Current == CivilianEscort.Step.Lead, 12f);
            Assert.AreEqual(CivilianEscort.Step.Lead, escort.Current, $"{who} reaches the civilian and leads it");

            Animator anim = soldier.GetComponent<Animator>();
            HumanArm arm = HumanArm.Of(anim, true);
            Debug.Log($"[CivilianEscortTests] {who}: {HumanArm.Why}");
            Assert.IsNotNull(arm, "the left arm's T-pose frames: " + HumanArm.Why);
            EnemyGun gun = soldier.GetComponent<EnemyGun>();
            var stills = new EscortStills(who);
            var csv = new StringBuilder("t,bend,offHinge,forearmRoll,handRoll,shoulderTwist,back,acrossBack,wristBend,excess,handGap,civRight,civBack\n");
            HumanArm.Pose worst = default;
            float worstExcess = 0f, worstAt = -1f, gapSum = 0f;
            int frames = 0, faultFrames = 0, onFrames = 0;
            string firstFault = "";
            float t0 = Time.time, nextMove = 1.6f, lastStill = -9f;
            int move = 0;
            float[] around = { 55f, -55f, 90f, -90f, 25f, -25f };
            Vector3 fromLab = herStart - lab.transform.position;
            float[] fixedAt = { 0.4f, 1.2f, 2.5f, 4f, 6f };
            int nextFixed = 0;
            while (escort.Current == CivilianEscort.Step.Lead && Time.time - t0 < 12f)
            {
                yield return null;
                if (escort.Current != CivilianEscort.Step.Lead) break;
                float t = Time.time - t0;
                // She moves round the pair: he turns to her, so his walk changes (back, sideways, standing).
                if (t > nextMove && move < around.Length && escort.Civilian != null)
                {
                    Vector3 at = escort.Civilian.transform.position + Quaternion.Euler(0f, around[move], 0f) * fromLab.normalized * 5.5f;
                    if (NavMesh.SamplePosition(at, out NavMeshHit spot, 1.5f, NavMesh.AllAreas)) lucy.GetComponent<TankController>().Teleport(spot.position, 0f);
                    move++;
                    nextMove = t + 1.6f;
                }
                HumanArm.Pose p = arm.Measure();
                float excess = p.Excess;
                frames++;
                Vector3 hand = anim.GetBoneTransform(HumanBodyBones.LeftHand).position;
                float gap = gun.FreeHandTo.HasValue ? Vector3.Distance(hand, gun.FreeHandTo.Value) : -1f;
                if (gap >= 0f) { gapSum += gap; if (gap < 0.2f) onFrames++; }
                arm.Torso(out Vector3 right, out _, out Vector3 forward);
                Vector3 toCiv = escort.Civilian != null ? escort.Civilian.transform.position - soldier.transform.position : Vector3.zero;
                csv.AppendLine(string.Join(",", new[] { t, p.bend, p.offHinge, p.forearmRoll, p.handRoll, p.shoulderTwist, p.back, p.acrossBack, p.wristBend, excess, gap,
                    Vector3.Dot(toCiv, right), -Vector3.Dot(toCiv, forward) }.Select(v => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))));
                if (excess > 0f)
                {
                    faultFrames++;
                    if (firstFault == "") firstFault = $"t {t:0.00} s: {p.Faults()}";
                }
                bool newWorst = excess > worstExcess + 5f;
                if (excess > worstExcess) { worstExcess = excess; worst = p; worstAt = t; }
                if (newWorst && t - lastStill > 0.4f && stills.Count < 6) { stills.Take(soldier, $"worst_t{t:0.00}", p); lastStill = t; }
                if (nextFixed < fixedAt.Length && t >= fixedAt[nextFixed]) { stills.Take(soldier, $"t{fixedAt[nextFixed]:0.0}", p); nextFixed++; }
            }
            stills.Csv(csv.ToString());
            Debug.Log($"[CivilianEscortTests] {who} free arm: {frames} lead frames, {faultFrames} outside the human limits, worst {worstExcess:0} deg over at t {worstAt:0.00} s ({worst}: {worst.Faults()}), first fault {firstFault}; the hand within 0.2 m of its point in {onFrames} frames, mean gap {(frames > 0 ? gapSum / frames : 0f):0.00} m");
            Assert.Greater(frames, 30, "the lead lasts");
            Assert.AreEqual(0, faultFrames, $"{who}: the free arm leaves the human limits in {faultFrames} of {frames} frames; worst at t {worstAt:0.00} s: {worst.Faults()}");
        }

        /// <summary>
        /// The reach itself, all round (both arms of Soldier_K1, the animator off): HumanArm.Limit then HumanArm.Reach to points
        /// at 12 bearings, 4 heights and 3 distances stay inside the human limits. The old reach (EnemyGun.Reach with the old
        /// hint, to the raw point) is measured too, for the record.
        /// </summary>
        [UnityTest]
        public IEnumerator TheReach_AllRound_StaysInsideHumanLimits()
        {
            GameObject soldier = GameObject.Find("Soldier_K1");
            Animator anim = soldier.GetComponent<Animator>();
            yield return null;
            foreach (Behaviour b in soldier.GetComponents<Behaviour>()) if (!(b is Animator)) b.enabled = false;
            anim.enabled = false;
            int faults = 0, oldFaults = 0, tries = 0;
            var kinds = new Dictionary<string, int>();
            string first = "", oldFirst = "";
            foreach (bool left in new[] { true, false })
            {
                HumanArm arm = HumanArm.Of(anim, left);
                Debug.Log($"[CivilianEscortTests] the sweep, {(left ? "left" : "right")}: {HumanArm.Why}");
                Assert.IsNotNull(arm, "the arm's T-pose frames: " + HumanArm.Why);
                Quaternion u0 = arm.upper.localRotation, l0 = arm.lower.localRotation, h0 = arm.hand.localRotation;
                float length = arm.Length;
                for (int bearing = 0; bearing < 360; bearing += 30)
                    foreach (float rise in new[] { -60f, -30f, 0f, 30f })
                        foreach (float share in new[] { 0.5f, 0.8f, 1.1f })
                        {
                            arm.Torso(out Vector3 right, out Vector3 up, out Vector3 forward);
                            Vector3 dir = Quaternion.AngleAxis(bearing, up) * Quaternion.AngleAxis(-rise, right) * forward;
                            Vector3 target = arm.upper.position + dir * length * share;
                            arm.upper.localRotation = u0; arm.lower.localRotation = l0; arm.hand.localRotation = h0;
                            EnemyGun.Reach(arm.upper, arm.lower, arm.hand, null, target, -up - (left ? 1f : -1f) * right * 0.5f, Vector3.zero);
                            HumanArm.Pose old = arm.Measure();
                            if (old.Excess > 0f) { oldFaults++; if (oldFirst == "") oldFirst = $"{(left ? "left" : "right")} bearing {bearing} rise {rise}: {old.Faults()}"; }
                            arm.upper.localRotation = u0; arm.lower.localRotation = l0; arm.hand.localRotation = h0;
                            Vector3 wrist = arm.Limit(target);
                            arm.Reach(wrist, target + dir * 0.3f - arm.hand.position);
                            HumanArm.Pose p = arm.Measure();
                            tries++;
                            if (p.Excess > 0f)
                            {
                                faults++;
                                if (first == "") first = $"{(left ? "left" : "right")} bearing {bearing} rise {rise} share {share}: {p} ({p.Faults()})";
                                if (faults <= 12) Debug.Log($"[CivilianEscortTests] sweep fault {(left ? "left" : "right")} bearing {bearing} rise {rise} share {share}: target {arm.upper.InverseTransformPoint(target)}, wrist at {Vector3.Distance(arm.upper.position, wrist):0.000} m (arm {length:0.000}), hand at {Vector3.Distance(arm.upper.position, arm.hand.position):0.000}, elbow at {Vector3.Distance(arm.upper.position, arm.lower.position):0.000}/{Vector3.Distance(arm.lower.position, arm.hand.position):0.000}: {p}");
                                foreach (string f in p.Faults().Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries))
                                {
                                    string kind = new string(f.TakeWhile(ch => !char.IsDigit(ch) && ch != '-').ToArray()).Trim();
                                    kinds[kind] = kinds.TryGetValue(kind, out int n) ? n + 1 : 1;
                                }
                            }
                        }
                arm.upper.localRotation = u0; arm.lower.localRotation = l0; arm.hand.localRotation = h0;
            }
            Debug.Log($"[CivilianEscortTests] the reach all round: {tries} points, {faults} outside the human limits ({string.Join(", ", kinds.Select(k => k.Key + " " + k.Value))}; first: {first}); the old reach: {oldFaults} (first: {oldFirst})");
            Assert.AreEqual(0, faults, $"the reach leaves the human limits at {faults} of {tries} points; first {first}");
        }

        /// <summary>The stills of the arm audit: a side view and a view from behind, close on his left arm, 640 x 720 each.</summary>
        private sealed class EscortStills
        {
            public static bool On => Environment.GetEnvironmentVariable("GB_ESCORT_STILLS") == "1";
            private static string Tag => Environment.GetEnvironmentVariable("GB_ESCORT_TAG") ?? "run";
            public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/escort_arm_2026-12-13", Tag);
            private readonly string who;
            public int Count { get; private set; }
            private readonly StringBuilder notes = new StringBuilder();

            public EscortStills(string who) { this.who = who; }

            public void Take(GameObject soldier, string label, HumanArm.Pose p)
            {
                if (!On) return;
                Count++;
                Transform s = soldier.transform;
                Vector3 chest = s.position + Vector3.up * 1.25f, look = chest - s.right * 0.25f;
                string name = $"{who}_{label}";
                // The other armed figures out of the frame while it renders (they stood in front of the arm).
                var hidden = new List<Renderer>();
                foreach (SoldierBrain b in UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None))
                    if (b.gameObject != soldier)
                        foreach (Renderer r in b.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
                Write(Clear(look, -s.right * 2.4f + s.forward * 0.7f + Vector3.up * 0.25f), look, name + "_side");
                Write(Clear(look, -s.forward * 1.8f - s.right * 1.0f + Vector3.up * 1.5f), look, name + "_back");
                foreach (Renderer r in hidden) r.enabled = true;
                notes.AppendLine($"{name}\t{p.Excess:0}\t{p}\t{p.Faults()}");
            }

            public void Csv(string text)
            {
                if (!On) return;
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, who + "_frames.csv"), text);
                File.WriteAllText(Path.Combine(Folder, who + "_stills.tsv"), notes.ToString());
            }

            /// <summary>The camera at look + offset, pulled in before a wall or a prop (not before a figure), at least 0.9 m out.</summary>
            private static Vector3 Clear(Vector3 look, Vector3 offset)
            {
                float most = offset.magnitude;
                foreach (RaycastHit hit in Physics.RaycastAll(look, offset.normalized, most, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.collider.GetComponentInParent<Animator>() == null) most = Mathf.Min(most, hit.distance - 0.15f);
                return look + offset.normalized * Mathf.Max(most, 0.9f);
            }

            private static void Write(Vector3 at, Vector3 look, string name)
            {
                const int w = 640, h = 720;
                var obj = new GameObject("[EscortStill]");
                Camera cam = obj.AddComponent<Camera>();
                if (Camera.main != null) cam.CopyFrom(Camera.main);
                cam.enabled = false;
                cam.fieldOfView = 60f;
                cam.nearClipPlane = 0.05f;
                obj.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at));
                var rt = new RenderTexture(w, h, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                cam.targetTexture = null;
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
                rt.Release();
                UnityEngine.Object.Destroy(obj);
            }
        }

        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
