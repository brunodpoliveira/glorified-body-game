#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Destruction;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The window helper (rounds 487 to 492): every pane of glass is a GlassPane, Destructible or Invincible. A crack (the T73 A
    /// decal, round 490) shows only where a hit lands (round 489): a bullet, a blast aimed at it, a splash, a thrown thing. More
    /// hits add more cracks up to the cap. A destructible pane breaks when its health runs out (or at its blasts: the H4 booth
    /// door, the second blast); an invincible one never breaks, and her comment on it turns after the first crack. In the level:
    /// the W9 yard window, the H4 booth door, and no pane of glass without the helper. Each test prints its numbers.
    /// Batch: tools/unity.sh test playmode GlassPaneTests
    /// </summary>
    public class GlassPaneTests
    {
        private const string TestRoom = "CoverTest", World = "Act1";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        private static IEnumerator Load(string scene)
        {
            GameManager.Instance.LoadLevel(scene);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == scene && GameManager.Instance.IsPlaying, 30f);
            yield return null;
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
            Her().GetComponentInChildren<Health>().SetInvulnerable(true);
        }

        private static GameObject Her() => GameObject.FindGameObjectWithTag("Player");

        /// <summary>A pane 2 m wide, 1.5 m high, 8 cm thick, facing her (its normal along z), high over the test room's floor.</summary>
        private static GlassPane Pane(GlassPane.Kind kind, float health, int blasts, Vector3 centre)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Test_Pane_" + kind;
            go.transform.position = centre;
            go.transform.localScale = new Vector3(2f, 1.5f, 0.08f);
            GlassPane pane = go.AddComponent<GlassPane>();
            pane.Configure(kind, health, blasts, GlassPane.DefaultMaxCracks, GlassPane.DefaultCrackSize, null); // the material from Resources
            LockOnTargetable target = go.AddComponent<LockOnTargetable>();
            typeof(LockOnTargetable).GetField("fallbackHeight", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(target, 0f);
            typeof(LockOnTargetable).GetField("heavy", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(target, true);
            return pane;
        }

        private static float InPlane(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.y), new Vector2(b.x, b.y));

        [UnityTest]
        public IEnumerator AnInvinciblePane_CracksWhereABulletABlastASplashAndAThrownThingHit_UpToTheCap_NeverBreaks_ItsCommentTurns()
        {
            yield return Load(TestRoom);
            GameObject lucy = Her();
            Vector3 centre = lucy.transform.position + new Vector3(0f, 6f, 4f);
            GlassPane pane = Pane(GlassPane.Kind.Invincible, 60f, 0, centre);
            GlassPaneComment comment = pane.gameObject.AddComponent<GlassPaneComment>();
            comment.comment = "before";
            comment.crackedComment = "after";
            yield return null;
            Assert.AreEqual(0, pane.Cracks, "no hit, no crack (round 489)");
            Assert.AreEqual("before", comment.TextFor(null), "the comment before a crack (Outer_Window)");

            // A bullet (an enemy's shot, EnemyProjectile -> Breakables.HitCollider).
            var shooter = new GameObject("Test_Shooter");
            Vector3 aim = centre + new Vector3(-0.5f, 0.3f, 0f);
            EnemyProjectile.Launch(aim - Vector3.forward * 3f, Vector3.forward, 40f, 10f, shooter, "test");
            yield return WaitUntil(() => pane.Cracks >= 1, 2f);
            float bulletOff = InPlane(pane.LastHitPoint, aim);
            Assert.AreEqual(1, pane.Cracks, "the bullet cracks it");
            Assert.Less(bulletOff, 0.05f, "at the bullet's hit point");
            Assert.AreEqual(centre.z - 0.04f, pane.CrackDecals[0].position.z, 0.01f, "on the face the bullet came from");

            // Her blast, aimed at it (it is a lock target): the decal where her line meets the face.
            yield return new WaitForSeconds(0.2f);
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            lucy.GetComponent<PsychicStats>().FillMk(PowerKind.Blast);
            powers.Select(PowerKind.Blast);
            powers.FireAt(powers.Selected, 1f, pane.GetComponent<LockOnTargetable>());
            yield return null;
            int afterBlast = pane.Cracks;
            Assert.AreEqual(2, afterBlast, $"her blast cracks it once (its splash and its hit are one hit), result {powers.LastResult}");

            // A splash (an explosion near it) at its nearest point.
            yield return new WaitForSeconds(0.2f);
            Vector3 blastAt = centre + new Vector3(0.7f, -0.5f, -1f);
            Breakables.Splash(blastAt, 2f, 40f, DamageType.Explosion);
            yield return null;
            Assert.AreEqual(3, pane.Cracks, "a splash cracks it");
            Assert.Less(InPlane(pane.LastHitPoint, blastAt), 0.05f, "at its nearest point to the explosion");

            // A thrown thing (a body that is not kinematic).
            yield return new WaitForSeconds(0.2f);
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Test_Thrown";
            box.transform.localScale = Vector3.one * 0.3f;
            box.transform.position = centre + new Vector3(0.6f, 0.4f, -1.5f);
            Rigidbody body = box.AddComponent<Rigidbody>();
            body.mass = 8f;
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearVelocity = Vector3.forward * 9f;
            yield return WaitUntil(() => pane.Cracks >= 4, 2f);
            Assert.AreEqual(4, pane.Cracks, "a thrown thing cracks it");

            // More hits add more cracks, up to the cap.
            Collider glass = pane.GetComponent<Collider>();
            for (int i = 0; i < 30; i++)
            {
                yield return null;
                Vector3 p = centre + new Vector3(-0.9f + (i % 6) * 0.36f, -0.6f + (i / 6) * 0.3f, -0.04f);
                Breakables.HitCollider(glass, 10f, DamageType.EnemyProjectile, p, Vector3.forward);
            }
            Assert.AreEqual(pane.MaxCracks, pane.Cracks, "the cap");

            // It never breaks.
            yield return null;
            pane.Hit(centre, Vector3.forward, 100000f, DamageType.Explosion, direct: true);
            yield return null;
            Debug.Log($"[GlassPaneTests] invincible: bullet off its point {bulletOff:0.000} m, cracks after bullet/blast/splash/throw 1/{afterBlast}/3/4, cap {pane.Cracks}/{pane.MaxCracks}, hits {pane.Hits}, crack sounds {pane.CrackSounds}, broken {pane.IsBroken}, comment \"{comment.TextFor(null)}\"");
            Assert.IsFalse(pane.IsBroken, "an invincible pane never breaks");
            Assert.IsTrue(glass.enabled && pane.GetComponent<Renderer>().enabled, "the glass and its collider stay");
            Assert.GreaterOrEqual(pane.CrackSounds, 4, "glass_crack plays on the four hits apart in time (the cap loop's hits come a frame apart, inside SoundGap)");
            Assert.AreEqual("after", comment.TextFor(null), "the comment after a crack (Outer_Window_Cracked)");
            UnityEngine.Object.Destroy(shooter);
        }

        [UnityTest]
        public IEnumerator ADestructiblePane_CracksAtEachHit_AndBreaksWithTheGlassBreak_WhenItsHealthRunsOut_OrAtItsBlasts()
        {
            yield return Load(TestRoom);
            GameObject lucy = Her();
            Vector3 centre = lucy.transform.position + new Vector3(0f, 6f, 4f);
            GlassPane pane = Pane(GlassPane.Kind.Destructible, 60f, 0, centre);
            int broke = 0;
            pane.Broken += _ => broke++;
            int bursts = DestructionFx.Bursts;
            var shooter = new GameObject("Test_Shooter");
            for (int i = 0; i < 2; i++)
            {
                EnemyProjectile.Launch(centre + new Vector3(-0.6f + i * 0.8f, 0f, -3f), Vector3.forward, 40f, 25f, shooter, "test");
                yield return new WaitForSeconds(0.25f);
            }
            int cracks = pane.Cracks;
            float health = pane.Health;
            Assert.AreEqual(2, cracks, "two bullets, two cracks");
            Assert.IsFalse(pane.IsBroken, "50 of 60: it holds");
            EnemyProjectile.Launch(centre + new Vector3(0.6f, 0.4f, -3f), Vector3.forward, 40f, 25f, shooter, "test");
            yield return WaitUntil(() => pane.IsBroken, 2f);
            Debug.Log($"[GlassPaneTests] destructible: cracks {cracks}, health {health:0}/{pane.MaxHealth:0} after two shots, broken {pane.IsBroken} after the third, break events {broke}, glass bursts {DestructionFx.Bursts - bursts}");
            Assert.IsTrue(pane.IsBroken, "the third bullet (75 of 60) breaks it");
            Assert.AreEqual(1, broke);
            Assert.IsFalse(pane.GetComponent<Renderer>().enabled || pane.GetComponent<Collider>().enabled, "no glass, no collider");
            Assert.Greater(DestructionFx.Bursts, bursts, "the glass break (DestructionFx, Breakable.Kind.Glass)");
            Assert.IsFalse(pane.Hit(centre, Vector3.forward, 10f, DamageType.EnemyProjectile, false), "a broken pane takes no hit");

            // The booth door's rule on a pane: health 400, two blasts. The first cracks it, the second breaks it.
            GlassPane door = Pane(GlassPane.Kind.Destructible, 400f, 2, centre + Vector3.right * 4f);
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            lucy.GetComponent<PsychicStats>().FillMk(PowerKind.Blast);
            powers.Select(PowerKind.Blast);
            powers.FireAt(powers.Selected, 1f, door.GetComponent<LockOnTargetable>());
            yield return new WaitForSeconds(0.3f);
            int first = door.Cracks;
            bool brokenAfterFirst = door.IsBroken;
            powers.FireAt(powers.Selected, 1f, door.GetComponent<LockOnTargetable>());
            yield return null;
            Debug.Log($"[GlassPaneTests] two blasts: after the first {first} crack(s), broken {brokenAfterFirst}; after the second blasts {door.Blasts}, broken {door.IsBroken}, health {door.Health:0}");
            Assert.AreEqual(1, first, "the first blast cracks it");
            Assert.IsFalse(brokenAfterFirst, "and it holds");
            Assert.IsTrue(door.IsBroken, "the second blast breaks it");
            UnityEngine.Object.Destroy(shooter);
        }

        // ── the level ─────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator TheLevel_TheYardWindowCracksAndHolds_TheDiningHallWindowCracks_TheBoothDoorCracksAndHolds()
        {
            yield return Load(World);
            yield return WaitUntil(() => RoomTracker.Current != null, 5f);
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                return StoryFlags.Has("demo_h1_wake") && !CutscenePlayer.IsPlaying && Time.timeScale > 0f;
            }, 20f);

            // Every pane of glass in the level is on the helper: the EditMode test GlassPaneSceneTests, on the saved scenes.

            // The W9 yard window: invincible, a lock target, her comment from examine.csv.
            GlassPane yard = UnityEngine.Object.FindObjectsByType<GlassPane>(FindObjectsSortMode.None).FirstOrDefault(p => p.transform.parent != null && p.transform.parent.name == "Yard_Window");
            Assert.IsNotNull(yard, "the W9 yard window is a GlassPane");
            Assert.IsTrue(yard.IsInvincible, "an outer window: Invincible");
            GlassPaneComment words = yard.GetComponent<GlassPaneComment>();
            Assert.IsNotNull(words, "her comment");
            Dictionary<string, string> csv = ExamineCsv();
            Assert.AreEqual(csv["Outer_Window"], words.TextFor(null), "before a crack: the row Outer_Window");
            GameObject lucy = Her();
            Vector3 s = yard.transform.lossyScale;
            Vector3 normal = Mathf.Abs(s.x) < Mathf.Abs(s.z) ? yard.transform.right : yard.transform.forward; // the thin axis of the pane
            Transform ground = GameObject.Find("Yard_Ground") != null ? GameObject.Find("Yard_Ground").transform : null;
            Vector3 inward = ground != null && Vector3.Dot(ground.position - yard.transform.position, normal) > 0f ? -normal : normal; // into W9
            lucy.GetComponent<TankController>().Teleport(Floor(yard.transform.position + inward * 2.5f), Quaternion.LookRotation(-inward).eulerAngles.y);
            yield return new WaitForSeconds(0.3f);
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            lucy.GetComponent<PsychicStats>().FillMk(PowerKind.Blast);
            powers.Select(PowerKind.Blast);
            powers.FireAt(powers.Selected, 1f, yard.GetComponent<LockOnTargetable>());
            yield return null;
            int yardAfterBlast = yard.Cracks;
            var shooter = new GameObject("Test_Shooter");
            Vector3 aim = yard.transform.position + new Vector3(0f, 0.3f, 0.4f);
            EnemyProjectile.Launch(aim + inward * 2f, -inward, 40f, 10f, shooter, "test");
            yield return WaitUntil(() => yard.Cracks >= yardAfterBlast + 1, 2f);
            for (int i = 0; i < 10; i++) { yield return null; yard.Hit(yard.transform.position, -inward, 500f, DamageType.Explosion, direct: true); }
            Debug.Log($"[GlassPaneTests] W9 yard window: cracks after her blast {yardAfterBlast}, after a bullet {yard.Cracks}, broken {yard.IsBroken} after 10 explosions of 500, comment \"{words.TextFor(null)}\"");
            Assert.AreEqual(1, yardAfterBlast, "her blast cracks the outer ply (CANON round 484)");
            Assert.GreaterOrEqual(yard.Cracks, 2, "a bullet adds a crack");
            Assert.IsFalse(yard.IsBroken, "it never breaks");
            Assert.AreEqual(csv["Outer_Window_Cracked"], words.TextFor(null), "after a crack: the row Outer_Window_Cracked");

            // The Dining Hall window (G18, T72): invincible; a shot from the hall lands on the wall behind its face and cracks the glass.
            GlassPane dining = UnityEngine.Object.FindObjectsByType<GlassPane>(FindObjectsSortMode.None).FirstOrDefault(p => p.name == "R399_G18_honeycomb_glass_Model");
            if (dining == null) Debug.Log("[GlassPaneTests] G18: the Dining Hall window is not on the helper in this scene yet (run GlassPanes.PatchScenes or BuildAll)");
            else
            {
                Bounds w = dining.GetComponent<Renderer>().bounds;
                Vector3 shot = new Vector3(w.center.x + 1.1f, w.min.y + 1.4f, w.center.z);
                EnemyProjectile.Launch(shot + Vector3.forward * 3f, Vector3.back, 40f, 10f, shooter, "test");
                yield return WaitUntil(() => dining.Cracks >= 1, 2f);
                Debug.Log($"[GlassPaneTests] G18 Dining Hall window: {dining.Cracks} crack(s) after one shot from the hall, at {dining.LastHitPoint} (aim {shot}), kind {dining.PaneKind}, broken {dining.IsBroken}");
                Assert.IsTrue(dining.IsInvincible, "the Dining Hall window is an outer window: Invincible");
                Assert.AreEqual(1, dining.Cracks, "a shot from the hall cracks it");
            }

            // The H4 booth door: Invincible since 2026-12-05 (Bruno: "remove the glass break solution"), it cracks and holds.
            GlassDoor booth = UnityEngine.Object.FindFirstObjectByType<GlassDoor>();
            GlassPane door = booth.leaf.GetComponent<GlassPane>();
            Assert.IsNotNull(door, "the booth door is a GlassPane");
            Assert.AreEqual(GlassPane.Kind.Invincible, door.PaneKind);
            Assert.IsNull(GameObject.Find("Booth_Door_Crack"), "the placeholder bar is gone");
            Vector3 front = booth.leaf.position - booth.leaf.forward * 3f;
            lucy.GetComponent<TankController>().Teleport(Floor(front), Quaternion.LookRotation(booth.leaf.forward).eulerAngles.y);
            yield return new WaitForSeconds(0.3f);
            // The door is no lock target now: the blasts hit the glass as a blast hits a pane it meets (GlassPane.Hit, direct).
            Assert.IsTrue(booth.GetComponent<LockOnTargetable>() == null || !booth.GetComponent<LockOnTargetable>().enabled, "no lock on the booth door");
            door.Hit(booth.leaf.position, booth.leaf.forward, 500f, DamageType.PsychicBlast, true);
            yield return new WaitForSeconds(0.3f);
            int boothFirst = door.Cracks;
            bool boothBrokenFirst = booth.IsBroken;
            door.Hit(booth.leaf.position + Vector3.right * 0.3f, booth.leaf.forward, 500f, DamageType.PsychicBlast, true);
            yield return null;
            Debug.Log($"[GlassPaneTests] H4 booth door: after the first blast {boothFirst} crack(s), broken {boothBrokenFirst}; after the second: blasts {booth.Blasts}, broken {booth.IsBroken}, flag {StoryFlags.Has(booth.brokenFlag)}");
            Assert.AreEqual(1, boothFirst, "the first blast cracks it at the hit");
            Assert.IsFalse(boothBrokenFirst, "and it holds");
            Assert.IsFalse(booth.IsBroken || door.IsBroken, "the second blast does not break it");
            Assert.IsFalse(StoryFlags.Has(booth.brokenFlag), "no flag of a broken glass");
            UnityEngine.Object.Destroy(shooter);
        }

        /// <summary>The floor (the NavMesh) under a point.</summary>
        private static Vector3 Floor(Vector3 p)
        {
            return UnityEngine.AI.NavMesh.SamplePosition(new Vector3(p.x, p.y - 1f, p.z), out UnityEngine.AI.NavMeshHit hit, 3f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : p;
        }

        private static string Where(Renderer r)
        {
            Room room = r.GetComponentInParent<Room>(true);
            return (room != null ? room.id + "/" : "") + r.name;
        }

        /// <summary>The writer's game/examine.csv (type,line), read as the build reads it.</summary>
        private static Dictionary<string, string> ExamineCsv()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "../../glorified/game/examine.csv"));
            var rows = new Dictionary<string, string>();
            foreach (string line in File.ReadAllLines(path).Skip(1))
            {
                int comma = line.IndexOf("\",\"", StringComparison.Ordinal);
                if (!line.StartsWith("\"") || comma < 0) continue;
                rows[line.Substring(1, comma - 1)] = line.Substring(comma + 3).TrimEnd().TrimEnd('"').Replace("\"\"", "\"");
            }
            return rows;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
