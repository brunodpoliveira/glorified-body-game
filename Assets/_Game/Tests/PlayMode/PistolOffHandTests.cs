#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The pistol in both hands (Bruno, 2026-12-13) must not break the holds where the left hand has another job ("ensure they don't
    /// break the shield hold animation"). Each test runs its hold two times in the KIT TEST room: first with the hold of before
    /// (EnemyGun.OneHandPistols, one hand on the pistol), then with the hold of now, and compares the left hand of the two.
    ///   1. The shield guard (Guard_K3, guard_shield): his left forearm carries the shield, so the left hand stays at the shield's
    ///      handle (EnemyShield.HandAt), never on the pistol.
    ///   2. The human shield (Soldier_K2, soldier_pistol): she lifts him and holds him low (HumanShield.Held), he chokes (ChokeHold),
    ///      his free left hand goes to his throat and the gun hand hangs, never the left hand on the pistol.
    /// The stills (the game camera, before and now) go to bot_run/pistol_off_hand. Batch:
    /// tools/unity.sh test playmode PistolOffHandTests.
    /// </summary>
    public class PistolOffHandTests
    {
        private const string Room = "KitTest";
        private const float OffGun = 0.12f;      // m: a left wrist this near the right wrist is on the pistol (GunHoldAuditTests.CupLimit)
        private const float ShieldGap = 0.05f;   // m: the left wrist at most this far from the shield's handle
        private const float SameHold = 0.01f;    // m: before and now, the left hand's mean place on the shield may differ by this much
        private const float SameArm = 0.03f;     // m: before and now, the left wrist's mean place in his frame may differ by this much
        private const float ThroatReach = 0.22f; // m: a hand at the throat (RagdollTests' choke test)
        private const int Width = 2560, Height = 1440;
        private static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        private static string OutDir => Path.Combine(Application.persistentDataPath, "bot_run", "pistol_off_hand");

        private GameObject lucy;
        private PsychicPowers powers;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Directory.CreateDirectory(OutDir);
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_pistol_off_hand");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            EnemyGun.OneHandPistols = false;
            ChokeHold.ForcedLead = ChokeHold.Arm.Hang;
            ChokeHold.ForcedVariant = -1;
            Time.timeScale = 1f;
            SaveSystem.Folder = null;
            yield return null;
        }

        /// <summary>Loads the room with the hold of before (oneHand) or of now, she invulnerable, only the named figure on.</summary>
        private IEnumerator Load(bool oneHand, string keep)
        {
            EnemyGun.OneHandPistols = oneHand; // read when a figure wakes: before the room loads
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel(Room);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == Room && GameManager.Instance.IsPlaying, 15f);
            yield return null;
            lucy = GameObject.FindGameObjectWithTag("Player");
            foreach (Health h in lucy.GetComponentsInChildren<Health>()) h.SetInvulnerable(true);
            powers = lucy.GetComponent<PsychicPowers>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            stats.RegenPaused = true;
            stats.DebugSet(45f, 0f);
            foreach (SoldierBrain b in UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None))
                if (b.name != keep) b.gameObject.SetActive(false);
            foreach (CivilianBrain b in UnityEngine.Object.FindObjectsByType<CivilianBrain>(FindObjectsSortMode.None)) b.gameObject.SetActive(false);
            yield return null;
        }

        /// <summary>
        /// Stages the fight in view of a game camera (the room's own cameras are far, the hands did not read): he stands 4 to 6 m in front of
        /// the first fixed camera with floor there and a clear line, and faces her; she stands 4.5 m from him, 50 degrees off the line to the
        /// camera, so the camera sees him three quarters from the front. His brain is off and his body held (HumanShieldTests does the
        /// same): only his gun runs, so he aims at her the same way in both runs.
        /// </summary>
        private IEnumerator Stage(GameObject him)
        {
            SoldierBrain brain = him.GetComponent<SoldierBrain>();
            brain.enabled = false;
            Vector3 spot = him.transform.position;
            bool found = false;
            foreach (GlorifiedBody.Cameras.FixedCamera fc in UnityEngine.Object.FindObjectsByType<GlorifiedBody.Cameras.FixedCamera>(FindObjectsSortMode.None).OrderBy(c => c.cameraName))
            {
                Vector3 ahead = Vector3.ProjectOnPlane(fc.transform.forward, Vector3.up).normalized;
                for (float d = 4f; d <= 6.01f && !found; d += 0.5f)
                {
                    Vector3 at = fc.transform.position + ahead * d;
                    at.y = him.transform.position.y; // on his floor
                    if (UnityEngine.AI.NavMesh.SamplePosition(at, out UnityEngine.AI.NavMeshHit hit, 0.6f, UnityEngine.AI.NavMesh.AllAreas)
                        && OpenLine(fc.transform.position, hit.position + Vector3.up * 1.2f, him.transform))
                    {
                        Vector3 back = Vector3.ProjectOnPlane(fc.transform.position - hit.position, Vector3.up).normalized;
                        Vector3 herAt = hit.position + Quaternion.Euler(0f, 50f, 0f) * back * 4.5f;
                        if (!UnityEngine.AI.NavMesh.SamplePosition(herAt, out UnityEngine.AI.NavMeshHit herHit, 0.5f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                        spot = hit.position;
                        found = true;
                        Debug.Log(string.Format(IC, "[PistolOffHand] staged {0} at {1} m in front of {2}", him.name, d, fc.cameraName));
                        lucy.GetComponent<TankController>().Teleport(herHit.position, Quaternion.LookRotation(spot - herHit.position).eulerAngles.y);
                    }
                }
                if (found) break;
            }
            Assert.IsTrue(found, "a place in front of a game camera");
            UnityEngine.AI.NavMeshAgent agent = him.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.enabled) agent.Warp(spot); else him.transform.position = spot;
            Vector3 toHer = Vector3.ProjectOnPlane(lucy.transform.position - spot, Vector3.up).normalized;
            him.transform.rotation = Quaternion.LookRotation(toHer, Vector3.up);
            brain.Body.Suspend(true);
            DummyShooter shooter = him.GetComponent<DummyShooter>();
            shooter.RequireLineOfSight = false;
            shooter.HoldFire = false;
            yield return null;
        }

        /// <summary>The aim with no flash in front of the hands (the telegraph or the aim, not the shot).</summary>
        private static bool Aiming(GameObject him)
        {
            DummyShooter.State st = him.GetComponent<DummyShooter>().Current;
            return st == DummyShooter.State.Aiming || st == DummyShooter.State.Telegraph;
        }

        // ── 1. The shield guard ──────────────────────────────────────────

        private struct ShieldRun
        {
            public int frames, onGun, gripped, twoHand;
            public float maxGap, meanGap, minWrists;
            public Vector3 meanLocal; // the left wrist from the handle, in the shield's frame
            public Vector3 meanBody;  // the left wrist from the left shoulder, in his root's frame (the IK target of the shield arm)
            public string still;
        }

        [UnityTest]
        public IEnumerator TheShieldGuard_KeepsHisLeftHandOnTheShield_BeforeAndNow()
        {
            var runs = new ShieldRun[2];
            for (int phase = 0; phase < 2; phase++)
            {
                bool before = phase == 0;
                yield return Load(before, "Guard_K3");
                GameObject guard = GameObject.Find("Guard_K3");
                Assert.IsNotNull(guard, "Guard_K3 in " + Room);
                EnemyShield shield = guard.GetComponent<EnemyShield>();
                EnemyGun gun = guard.GetComponent<EnemyGun>();
                Animator animator = guard.GetComponent<Animator>();
                Assert.IsNotNull(shield, "he has a shield");
                Assert.IsNotNull(gun, "he has a gun");
                Assert.AreEqual(DummyShooter.Weapon.Pistol, guard.GetComponent<DummyShooter>().WeaponKind, "his gun is a pistol");
                Transform lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand), rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                Transform lUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                yield return Stage(guard);
                yield return new WaitForSeconds(1.5f); // the turn and the aim
                var run = new ShieldRun { minWrists = float.MaxValue };
                Vector3 local = Vector3.zero, body = Vector3.zero;
                for (float t = 0f; t < 3f; t += Time.deltaTime)
                {
                    yield return null; // the bones keep the pose the last frame showed
                    if (!shield.IsUp || !gun.InHand) continue;
                    run.frames++;
                    if (gun.HasLeftGrip) run.gripped++;
                    if (gun.PistolBothHands) run.twoHand++;
                    if (gun.LeftOnGun > 0f) run.onGun++;
                    float gap = Vector3.Distance(lHand.position, shield.HandAt);
                    run.maxGap = Mathf.Max(run.maxGap, gap);
                    run.meanGap += gap;
                    local += Quaternion.Inverse(shield.Frame) * (lHand.position - shield.HandAt);
                    body += Quaternion.Inverse(guard.transform.rotation) * (lHand.position - lUpper.position);
                    run.minWrists = Mathf.Min(run.minWrists, Vector3.Distance(lHand.position, rHand.position));
                    if (run.still == null && t > 1.5f && Aiming(guard)) run.still = Still(guard, animator, gun, "shield_guard_" + (before ? "before" : "after"), shield.IsUp ? "the shield up, aiming" : "");
                }
                if (run.frames > 0) { run.meanGap /= run.frames; run.meanLocal = local / run.frames; run.meanBody = body / run.frames; }
                runs[phase] = run;
                Debug.Log(string.Format(IC, "[PistolOffHand] SHIELD {0}: {1} frames with the shield up; the left wrist to the handle mean {2:0.0} cm, max {3:0.0} cm, "
                    + "from the handle in the shield's frame ({4:0.0}, {5:0.0}, {6:0.0}) cm; left wrist to right wrist min {7:0.0} cm; frames with a fore grip {8}, "
                    + "two-hand {9}, the left hand on the gun {10}; the left wrist from the left shoulder in his frame ({12:0.0}, {13:0.0}, {14:0.0}) cm; still {11}",
                    before ? "BEFORE" : "AFTER", run.frames, run.meanGap * 100f, run.maxGap * 100f, run.meanLocal.x * 100f, run.meanLocal.y * 100f, run.meanLocal.z * 100f,
                    run.minWrists * 100f, run.gripped, run.twoHand, run.onGun, run.still ?? "none", run.meanBody.x * 100f, run.meanBody.y * 100f, run.meanBody.z * 100f));
            }
            for (int phase = 0; phase < 2; phase++)
            {
                string when = phase == 0 ? "before" : "now";
                ShieldRun r = runs[phase];
                Assert.Greater(r.frames, 30, $"{when}: he holds the shield up in the fight");
                Assert.AreEqual(0, r.gripped, $"{when}: the pistol has no fore grip for the left hand");
                Assert.AreEqual(0, r.twoHand, $"{when}: the pistol is in one hand");
                Assert.AreEqual(0, r.onGun, $"{when}: the left hand is never on the gun");
                Assert.Less(r.maxGap, ShieldGap, $"{when}: the left wrist stays at the shield's handle");
                Assert.Greater(r.minWrists, OffGun, $"{when}: the left wrist stays off the pistol");
                Assert.IsNotNull(r.still, $"{when}: a still from a game camera");
            }
            float moved = Vector3.Distance(runs[0].meanLocal, runs[1].meanLocal);
            Debug.Log(string.Format(IC, "[PistolOffHand] SHIELD: the left wrist's mean place on the shield moved {0:0.00} cm from before to now", moved * 100f));
            Assert.Less(moved, SameHold, "the left hand holds the shield as before");
            // The shield follows the hand (EnemyShield.HoldOn), so the gap above shows the shield on the hand; the arm itself is the
            // place of the wrist in his own frame, the IK target of SupportHandOff.
            float armMoved = Vector3.Distance(runs[0].meanBody, runs[1].meanBody);
            Debug.Log(string.Format(IC, "[PistolOffHand] SHIELD: the left wrist's mean place in his frame moved {0:0.00} cm from before to now", armMoved * 100f));
            Assert.Less(armMoved, SameArm, "the shield arm takes the same pose as before");
        }

        // ── 2. The human shield (she holds a pistol soldier low, he chokes) ──

        private struct ChokeRun
        {
            public int fightFrames, fightOnGun, frames, nearGun, clutchFrames;
            public float fightMeanWrists, nearestThroat, meanThroat, minWrists;
            public bool shieldHeld;
            public ChokeHold.Arm right;
            public string fightStill, still;
        }

        [UnityTest]
        public IEnumerator APistolSoldier_HeldLowAsAHumanShield_ChokesWithHisLeftHand_NotOnThePistol()
        {
            var runs = new ChokeRun[2];
            for (int phase = 0; phase < 2; phase++)
            {
                bool before = phase == 0;
                yield return Load(before, "Soldier_K2");
                GameObject soldier = GameObject.Find("Soldier_K2");
                Assert.IsNotNull(soldier, "Soldier_K2 in " + Room);
                EnemyGun gun = soldier.GetComponent<EnemyGun>();
                EnemyRagdoll ragdoll = soldier.GetComponent<EnemyRagdoll>();
                Animator animator = soldier.GetComponent<Animator>();
                Assert.AreEqual(DummyShooter.Weapon.Pistol, soldier.GetComponent<DummyShooter>().WeaponKind, "his gun is a pistol");
                Assert.IsNull(soldier.GetComponent<EnemyShield>(), "no shield");
                Assert.IsNotNull(ragdoll != null ? ragdoll.Choke : null, "he has the choke");
                Transform lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand), rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                var run = new ChokeRun { nearestThroat = float.MaxValue, minWrists = float.MaxValue };

                // The fight first: now both hands are on the pistol, before only one.
                yield return Stage(soldier);
                yield return new WaitForSeconds(1.5f);
                DummyShooter shooter = soldier.GetComponent<DummyShooter>();
                int shots = shooter.ShotsFired;
                float lastShot = Time.time;
                for (float t = 0f; t < 2.5f; t += Time.deltaTime)
                {
                    yield return null;
                    if (!gun.InHand || ragdoll.IsDown) continue;
                    run.fightFrames++;
                    run.fightMeanWrists += Vector3.Distance(lHand.position, rHand.position);
                    if (gun.LeftOnGun >= 1f) run.fightOnGun++;
                    if (shooter.ShotsFired != shots) { shots = shooter.ShotsFired; lastShot = Time.time; }
                    // No muzzle flash or smoke over the hands: 0.35 s after the last shot, or before the first.
                    if (run.fightStill == null && t > 0.7f && Time.time - lastShot > 0.35f) run.fightStill = Still(soldier, animator, gun, "human_shield_fight_" + (before ? "before" : "after"), "the fight");
                }
                if (run.fightFrames > 0) run.fightMeanWrists /= run.fightFrames;

                // She lifts him and holds him low: a human shield. He chokes; the free hand clutches the throat in every beat.
                ChokeHold.ForcedVariant = 0;
                ChokeHold.ForcedLead = ChokeHold.Arm.Clutch;
                powers.Select(PowerKind.Telekinesis);
                powers.FireAt(powers.Selected, 1f, soldier.GetComponent<LockOnTargetable>(), 1f);
                yield return new WaitForSeconds(1.0f);
                TelekinesisLift held = powers.HeldLift;
                Assert.IsNotNull(held, "she holds him");
                for (int i = 0; i < 30 && held.HeightOverFloor > 0.4f; i++) { held.SteerBy(Vector3.zero, -0.5f, 10f); yield return null; }
                yield return new WaitForSeconds(0.6f);
                run.shieldHeld = HumanShield.Held() == soldier;
                ChokeHold choke = ragdoll.Choke;
                float throatSum = 0f;
                for (float t = 0f; t < 2.5f; t += Time.deltaTime)
                {
                    if (held != null && held.HeightOverFloor > 0.45f) held.SteerBy(Vector3.zero, -0.5f, 10f);
                    yield return null;
                    if (!ragdoll.Choking) continue;
                    run.frames++;
                    float wrists = Vector3.Distance(lHand.position, rHand.position);
                    run.minWrists = Mathf.Min(run.minWrists, wrists);
                    if (wrists < OffGun) run.nearGun++;
                    if (choke.LeftAction == ChokeHold.Arm.Clutch || choke.LeftAction == ChokeHold.Arm.Pry)
                    {
                        float d = Vector3.Distance(lHand.position, choke.Throat);
                        run.nearestThroat = Mathf.Min(run.nearestThroat, d);
                        throatSum += d;
                        run.clutchFrames++;
                    }
                    if (run.still == null && t > 1.2f) run.still = Still(soldier, animator, gun, "human_shield_" + (before ? "before" : "after"), "held low, choking");
                }
                if (run.clutchFrames > 0) run.meanThroat = throatSum / run.clutchFrames;
                run.right = choke.RightAction;
                ChokeHold.ForcedLead = ChokeHold.Arm.Hang;
                runs[phase] = run;
                Debug.Log(string.Format(IC, "[PistolOffHand] HUMAN SHIELD {0}: the fight {1} frames, left wrist to right wrist mean {2:0.0} cm, the left hand on the gun {3} frames; "
                    + "held low {4} ({5:0.00} m over the floor), choking {6} frames: the left hand at the throat in {7} (nearest {8:0.0} cm, mean {9:0.0} cm), "
                    + "left wrist to right wrist min {10:0.0} cm, frames on the pistol {11}, the gun hand {12}; stills {13}, {14}",
                    before ? "BEFORE" : "AFTER", run.fightFrames, run.fightMeanWrists * 100f, run.fightOnGun, run.shieldHeld, held != null ? held.HeightOverFloor : -1f,
                    run.frames, run.clutchFrames, run.nearestThroat * 100f, run.meanThroat * 100f, run.minWrists * 100f, run.nearGun, run.right,
                    run.fightStill ?? "none", run.still ?? "none"));
                if (held != null) held.Release(null);
                yield return null;
            }
            // The fight: now the left hand is on the pistol (the change), before it was not.
            Assert.Greater(runs[1].fightFrames, 30, "now: he fights");
            Assert.Greater(runs[1].fightOnGun, runs[1].fightFrames * 0.9f, "now: both hands on the pistol in the fight");
            Assert.Less(runs[1].fightMeanWrists, OffGun, "now: the left wrist at the right wrist in the fight");
            Assert.AreEqual(0, runs[0].fightOnGun, "before: one hand on the pistol in the fight");
            for (int phase = 0; phase < 2; phase++)
            {
                string when = phase == 0 ? "before" : "now";
                ChokeRun r = runs[phase];
                Assert.IsTrue(r.shieldHeld, $"{when}: held low, he is a human shield");
                Assert.Greater(r.frames, 60, $"{when}: he chokes");
                Assert.Greater(r.clutchFrames, 30, $"{when}: the left hand goes to the throat");
                Assert.Less(r.nearestThroat, ThroatReach, $"{when}: the left hand is at the throat");
                Assert.AreEqual(0, r.nearGun, $"{when}: the left hand never goes to the pistol");
                Assert.AreEqual(ChokeHold.Arm.Hang, r.right, $"{when}: the gun hand hangs, off the throat");
                Assert.IsNotNull(r.still, $"{when}: a still from a game camera");
                Assert.IsNotNull(r.fightStill, $"{when}: a still of the fight from a game camera");
            }
            Assert.Less(Mathf.Abs(runs[0].meanThroat - runs[1].meanThroat), 0.05f, "the left hand clutches the throat as before (the choke's own variety aside)");
        }

        // ── The still: the game's fixed camera that shows him best ───────

        /// <summary>
        /// Renders him through the game's camera (its grade) from the fixed camera of the room that has his chest and both hands in view with a
        /// clear line, most from his front. Writes the PNG and a JSON line (his box on the frame) to OutDir. Returns the file name, or null.
        /// </summary>
        private string Still(GameObject him, Animator animator, EnemyGun gun, string name, string caption)
        {
            Camera main = Camera.main;
            if (main == null) return null;
            Transform chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
            Transform lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand), rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform lHip = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), rHip = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            float aspect = (float)Width / Height;
            GlorifiedBody.Cameras.FixedCamera best = null;
            float bestScore = 0f;
            foreach (GlorifiedBody.Cameras.FixedCamera fc in UnityEngine.Object.FindObjectsByType<GlorifiedBody.Cameras.FixedCamera>(FindObjectsSortMode.None))
            {
                Vector3 to = chest.position - fc.transform.position;
                float d = to.magnitude;
                if (d < 1.5f || d > 25f) continue;
                Vector3 local = Quaternion.Inverse(fc.transform.rotation) * to;
                if (local.z <= 0.1f) continue;
                float vHalf = fc.fieldOfView * 0.5f * Mathf.Deg2Rad, hHalf = Mathf.Atan(Mathf.Tan(vHalf) * aspect);
                if (Mathf.Abs(Mathf.Atan2(local.y, local.z)) > vHalf * 0.9f || Mathf.Abs(Mathf.Atan2(local.x, local.z)) > hHalf * 0.9f) continue;
                bool seen = true;
                foreach (Transform t in new[] { chest, lHand, rHand })
                    if (!OpenLine(fc.transform.position, t.position, him.transform)) seen = false;
                // His front from the hips (the choke turns the body to her, not the root).
                Vector3 bodyFront = Vector3.ProjectOnPlane(Vector3.Cross(rHip.position - lHip.position, Vector3.up), Vector3.up).normalized;
                float front = Vector3.Dot(Vector3.ProjectOnPlane(-to, Vector3.up).normalized, bodyFront);
                float score = (seen ? 1f : 0.3f) * (0.6f + 0.4f * front) / (d * Mathf.Tan(vHalf));
                if (score <= bestScore) continue;
                best = fc;
                bestScore = score;
            }
            Vector3 p0 = main.transform.position;
            Quaternion r0 = main.transform.rotation;
            float fov0 = main.fieldOfView;
            try
            {
                if (best != null)
                {
                    main.transform.SetPositionAndRotation(best.transform.position, best.transform.rotation);
                    main.fieldOfView = best.fieldOfView;
                }
                main.aspect = (float)Width / Height; // the still's aspect: the batch screen is 4:3, so the box missed the figure
                var bounds = new Bounds(chest.position, Vector3.zero);
                foreach (SkinnedMeshRenderer r in him.GetComponentsInChildren<SkinnedMeshRenderer>()) bounds.Encapsulate(r.bounds);
                if (gun != null && gun.Model != null) bounds.Encapsulate(gun.Model.position);
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 v = main.WorldToViewportPoint(corner);
                    x0 = Mathf.Min(x0, v.x * Width); x1 = Mathf.Max(x1, v.x * Width);
                    y0 = Mathf.Min(y0, (1f - v.y) * Height); y1 = Mathf.Max(y1, (1f - v.y) * Height);
                }
                string file = name + ".png";
                if (!ShotRenderer.Render(main, Path.Combine(OutDir, file), Width, Height, true)) return null;
                string json = string.Format(IC, "{{\"name\":\"{0}\",\"file\":\"{1}\",\"camera\":\"{2}\",\"caption\":\"{3}\",\"box\":[{4:0},{5:0},{6:0},{7:0}]}}",
                    name, file, best != null ? best.cameraName : "main", caption, x0, y0, x1, y1);
                File.AppendAllText(Path.Combine(OutDir, "stills.jsonl"), json + "\n");
                return file;
            }
            finally
            {
                main.transform.SetPositionAndRotation(p0, r0);
                main.fieldOfView = fov0;
                main.ResetAspect();
            }
        }

        /// <summary>No collider of any layer between the points (triggers aside), but his and hers.</summary>
        private bool OpenLine(Vector3 from, Vector3 to, Transform figure)
        {
            foreach (RaycastHit h in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to) - 0.05f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.transform.IsChildOf(figure) && !h.transform.IsChildOf(lucy.transform)) return false;
            return true;
        }

        private static IEnumerator WaitUntil(Func<bool> done, float seconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!done() && Time.realtimeSinceStartup - t0 < seconds) yield return null;
        }
    }
}
#endif
