using System.Collections;
using System.IO;
using System.Linq;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// Round 732 (the enemy ladder of act 1) in the level Act1: each story trigger spawns its enemies, and each weapon is the right class.
    /// The ward: the PA call 1B (beat 14) after Marta; then two guards (pistol and baton) hold the W2 lift landing and do not hunt; the
    /// living W5 guard goes to the post W13 (the dead one stays); the guards are lethal (their death screen is not "back to bed"); with the
    /// key in W11 four rifles wait on the W12 landing, and when she leaves W11 they come up into W9 for her. The public floor: Soldier_B of
    /// G5 carries the shotgun, and one man of the G2 reinforcement fireteam carries the grenade launcher.
    /// Round 733: the W2 guards say their own rows (W2 post: ...), the W5 guard keeps the plain rows, the lethal death screen is the writer's
    /// row guard_lethal, and the W9 CONTROL line is the W9 row of T5_pa.md.
    /// Prints "[Round732]". With GB_R732_STILLS=&lt;folder&gt; it writes a still of each fight there (1280 x 720, the game camera).
    /// Batch: tools/unity.sh test playmode GlorifiedBody.Tests.PlayMode.Round732Tests
    /// </summary>
    public class Round732Tests
    {
        // The flags of Act1Round732 (editor code: the test assembly does not see it).
        private const string Call1B = ResponseTeam.Call1BFlag, TeamFlag = "w9_fireteam", TeamGoFlag = "w9_fireteam_go", Marta = "demo_w9_marta", Lab = "demo_w11_lab";
        private const string Reinforced = "demo_g5_reinforced"; // DemoPublic.Reinforced
        private const string SectorReleased = "sector_c_released"; // DemoPublic.Released (round 785: the new men of the sector C door)
        private static readonly string[] Flags = { Call1B, TeamFlag, TeamGoFlag, Marta, Lab, Reinforced, SectorReleased, "act1_g5_grenadier", "act1_g5_spot_0_new_g", "act1_g5_spot_1_new", "act1_g5_spot_2_new", "act1_g5_spot_3_new", "marta_killed", "marta_spared", "marta_scanned", "ward_posts_released" };

        private static string StillsFolder => System.Environment.GetEnvironmentVariable("GB_R732_STILLS");

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            foreach (string f in Flags) StoryFlags.Drop(f);
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_round732_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return HoldSoftlockTests.WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return HoldSoftlockTests.WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            foreach (string f in Flags) StoryFlags.Drop(f);
            SaveSystem.Folder = null;
        }

        private static void Put(Room room, Vector3 offset, float yaw)
        {
            GameObject her = HoldSoftlockTests.Her();
            TankController tank = her.GetComponent<TankController>() ?? her.GetComponentInChildren<TankController>();
            Vector3 at = room.transform.position + offset;
            if (NavMesh.SamplePosition(at, out NavMeshHit hit, 2f, NavMesh.AllAreas)) at = hit.position;
            tank.Teleport(at, yaw);
        }

        /// <summary>A point of the plan (metres, the frame of the room's [Props]) as an offset from the room's root.</summary>
        private static Vector3 Plan(Room room, Vector3 plan)
        {
            Transform props = room.transform.Find("[Props]");
            Vector3 world = props != null ? props.TransformPoint(plan) : plan;
            return world - room.transform.position;
        }

        private static SoldierBrain[] Brains(Room room, string group)
        {
            Transform g = room.transform.Find("[Figures]/" + group);
            Assert.IsNotNull(g, $"{room.id} has the group {group}");
            return g.GetComponentsInChildren<SoldierBrain>();
        }

        private static DummyShooter Gun(SoldierBrain b) => b.GetComponentInChildren<DummyShooter>();

        private static void Still(string name)
        {
            string dir = StillsFolder;
            if (string.IsNullOrEmpty(dir) || Camera.main == null) return;
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, name + ".png");
            bool ok = GlorifiedBody.Automation.ShotRenderer.Render(Camera.main, path, 1280, 720, useTargetTexture: true);
            Debug.Log($"[Round732] still {name}: {(ok ? path : "failed")} (camera {Camera.main.name})");
        }

        /// <summary>
        /// A still of a fight that the game camera does not frame (the W9 team comes from behind her, the W2 post stands behind the
        /// lens): name_game_camera.png from the game camera, and name.png from a still camera 2.2 m behind her and 2.1 m up that looks
        /// past her to the living foes. Only for the stills: no test reads them.
        /// </summary>
        private static void FightStill(string name, System.Collections.Generic.IEnumerable<SoldierBrain> foes)
        {
            string dir = StillsFolder;
            if (string.IsNullOrEmpty(dir)) return;
            Directory.CreateDirectory(dir);
            if (Camera.main != null) GlorifiedBody.Automation.ShotRenderer.Render(Camera.main, Path.Combine(dir, name + "_game_camera.png"), 1280, 720, useTargetTexture: true);
            Transform her = HoldSoftlockTests.Her().transform;
            Vector3[] at = foes.Where(f => f != null && f.Current != SoldierBrain.Phase.Dead).Select(f => f.transform.position).ToArray();
            if (at.Length == 0) { Debug.Log($"[Round732] still {name}: no living foe"); return; }
            Vector3 centre = at.Aggregate(Vector3.zero, (a, p) => a + p) / at.Length;
            Vector3 flat = centre - her.position;
            flat.y = 0f;
            Vector3 d = flat.sqrMagnitude > 0.01f ? flat.normalized : her.forward;
            Vector3 eye = her.position + Vector3.up * 1.6f;
            Vector3 pos = her.position - d * 2.2f + Vector3.up * 2.1f;
            // A wall behind her: the lens comes nearer, inside the room.
            if (Physics.Raycast(eye, (pos - eye).normalized, out RaycastHit wall, Vector3.Distance(eye, pos), ~0, QueryTriggerInteraction.Ignore))
                pos = eye + (pos - eye).normalized * Mathf.Max(0.3f, wall.distance - 0.3f);
            var go = new GameObject("R732_StillCamera");
            try
            {
                Camera cam = go.AddComponent<Camera>();
                cam.fieldOfView = 60f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 80f;
                go.transform.position = pos;
                go.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(her.position, centre, 0.6f) + Vector3.up * 1.0f - pos);
                string path = Path.Combine(dir, name + ".png");
                bool ok = GlorifiedBody.Automation.ShotRenderer.Render(cam, path, 1280, 720, useTargetTexture: true);
                Debug.Log($"[Round732] still {name}: {(ok ? path : "failed")} (a still camera at {pos:F1}, {at.Length} foes about {centre:F1}, she is {Vector3.Distance(her.position, centre):0.0} m from them)");
            }
            finally { Object.Destroy(go); }
        }

        [UnityTest]
        public IEnumerator TheWard_TheCall1B_TheLiftPost_TheW13Post_Lethal_AndTheW9Fireteam()
        {
            yield return HoldSoftlockTests.LoadWorld();
            yield return HoldSoftlockTests.PastTheWake();
            Room w2 = Room.Of("W2"), w5 = Room.Of("W5"), w9 = Room.Of("W9"), w11 = Room.Of("W11"), w12 = Room.Of("W12"), w13 = Room.Of("W13");
            Assert.IsNotNull(w2); Assert.IsNotNull(w9); Assert.IsNotNull(w13);
            var content = Resources.Load<DeathScreenContent>(DeathMenuUI.ContentResourceName);
            Assert.IsNotNull(content, "the death screen content");

            // Before beat 14: nobody on the posts, no fireteam, and a guard's death screen is "back to bed".
            Assert.IsFalse(StoryFlags.Has(Call1B));
            Assert.AreEqual(0, Brains(w2, "W2_Post_Guards").Length, "no guards on the lift landing before the call");
            Assert.AreEqual(0, Brains(w12, "W9_Fireteam").Length, "no fireteam before the call");
            Assert.AreEqual("guard_pistol", ResponseTeam.KillerId("guard_pistol"));
            StringAssert.Contains("back to bed", content.Find("guard_pistol").voiceText, "before beat 14 the guard means to take her back to bed");

            // The W5 guards: one dies before the call, one lives.
            Transform w5Figures = w5.transform.Find("[Figures]");
            yield return HoldSoftlockTests.WaitUntil(() => w5Figures.Find("Guard_A")?.GetComponent<SoldierBrain>() != null && w5Figures.Find("Guard_B")?.GetComponent<SoldierBrain>() != null, 5f);
            SoldierBrain guardA = w5Figures.Find("Guard_A").GetComponent<SoldierBrain>();
            SoldierBrain guardB = w5Figures.Find("Guard_B").GetComponent<SoldierBrain>();
            guardB.GetComponent<Health>().Kill();
            Vector3 deadAt = guardB.transform.position;

            // Beat 14: in W9 after Marta's beat, the PA call 1B.
            Put(w9, Plan(w9, new Vector3(14f, 0f, -4.5f)), 180f);
            yield return new WaitForSeconds(1f);
            StoryFlags.Raise(Marta); // her talk is done (cutscene 05 is not this test)
            float t0 = Time.time;
            yield return HoldSoftlockTests.WaitUntil(() => StoryFlags.Has(Call1B), 60f);
            Assert.IsTrue(StoryFlags.Has(Call1B), "the call 1B plays in W9 after Marta");
            float callSeconds = Time.time - t0;

            // W2: two guards hold the lift landing.
            yield return HoldSoftlockTests.WaitUntil(() => Brains(w2, "W2_Post_Guards").Length == 2, 10f);
            SoldierBrain[] post = Brains(w2, "W2_Post_Guards");
            Assert.AreEqual(2, post.Length, "two guards on the W2 lift landing after the call");
            foreach (SoldierBrain g in post)
            {
                Assert.AreEqual("guard_pistol", Gun(g).EnemyId, g.name + " is a guard with a pistol");
                Assert.IsTrue(g.AlwaysBaton, g.name + " carries a baton");
                Assert.IsTrue(g.Leashed && g.LeashRoom == w2, g.name + " holds the W2 post");
                Assert.IsTrue(w2.Contains(g.transform.position, 0.3f), g.name + " stands in W2");
                Assert.AreEqual(BarkSituation.W2PostPrefix, BarkVoice.Of(g.gameObject).SituationPrefix, g.name + " says the W2 post rows (round 733)");
                Assert.IsNotNull(g.GetComponent<PostBarks>(), g.name + " has the talk of the post");
            }

            // W13: the living W5 guard goes to the post, where she cannot see it. From W11 (the lab beat done) neither room is in view.
            StoryFlags.Raise(Lab);
            Put(w11, Plan(w11, new Vector3(5f, 0f, -13.5f)), 90f);
            PostReturn back = Object.FindObjectsByType<PostReturn>(FindObjectsSortMode.None).Single();
            yield return HoldSoftlockTests.WaitUntil(() => back.Done, 10f);
            Assert.IsTrue(back.Done, "the post return is done");
            Assert.AreEqual(1, back.Moved, "the living guard moved");
            Assert.AreEqual(1, back.FoundDead, "the dead guard stays dead");
            Assert.IsTrue(w13.Contains(guardA.transform.position, 0.3f), "Guard_A waits in W13: " + guardA.transform.position.ToString("F1"));
            Assert.IsTrue(guardA.Leashed && guardA.LeashRoom == w13, "Guard_A holds the post W13");
            Assert.AreEqual("", BarkVoice.Of(guardA.gameObject).SituationPrefix, "a W5 guard keeps the plain guard rows");
            Assert.IsNull(guardA.GetComponent<PostBarks>(), "and has no post talk");
            if (guardB != null) Assert.IsFalse(w13.Contains(guardB.transform.position, 0.5f), "the dead Guard_B stays out of the post: " + guardB.transform.position.ToString("F1") + ", he died at " + deadAt.ToString("F1"));

            // After beat 14 the guards shoot to kill.
            Assert.AreEqual("guard_lethal_pistol", ResponseTeam.KillerId("guard_pistol"));
            Assert.AreEqual("guard_lethal_baton", ResponseTeam.KillerId("guard_baton"));
            Assert.AreEqual("soldier_rifle", ResponseTeam.KillerId("soldier_rifle"), "a soldier's id does not change");
            DeathMenuUI.SetKiller("guard_pistol", post[0].gameObject);
            Assert.AreEqual("guard_lethal_pistol", DeathMenuUI.LastKillerId);
            DeathScreenContent.Entry lethal = content.Find(DeathMenuUI.LastKillerId);
            Assert.AreEqual(ResponseTeam.LethalGuardId, lethal.killerId, "the lethal guard's row");
            StringAssert.Contains("you were supposed to go the other way", lethal.voiceText, "the writer's row (round 733)");
            StringAssert.DoesNotContain("back to bed", lethal.voiceText, "after beat 14 the death screen is not back to bed");
            DeathMenuUI.LastKillerId = "";

            // W9: the key in W11 arms the fireteam on the W12 landing, out of her sight.
            Assert.AreEqual(0, Brains(w12, "W9_Fireteam").Length, "no fireteam before the key");
            ItemPickup keyPickup = Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(p => p.name == "Office_Key" && w11.Contains(p.transform.position, 1f));
            ItemInventory items = HoldSoftlockTests.Her().GetComponentInChildren<ItemInventory>();
            Assert.IsTrue(items.TryAdd(keyPickup.item), "she takes the security post key");
            yield return HoldSoftlockTests.WaitUntil(() => StoryFlags.Has(TeamFlag) && Brains(w12, "W9_Fireteam").Length == 4, 10f);
            SoldierBrain[] team = Brains(w12, "W9_Fireteam");
            Assert.AreEqual(4, team.Length, "four soldiers on the W12 landing");
            Assert.IsFalse(StoryFlags.Has(TeamGoFlag), "they wait until she leaves W11");
            foreach (SoldierBrain s in team)
            {
                Assert.AreEqual("soldier_rifle", Gun(s).EnemyId, s.name + " has a rifle");
                Assert.AreEqual(DummyShooter.Weapon.Rifle, Gun(s).WeaponKind, s.name + " has a rifle");
                Assert.IsTrue(w12.Contains(s.transform.position, 0.3f), s.name + " is in the stairwell W12: " + s.transform.position.ToString("F1"));
                Assert.IsTrue(s.GetComponent<NavMeshAgent>().isOnNavMesh, s.name + " is on the NavMesh");
            }

            // She leaves W11 with the key: they come up into W9.
            TriggerSpawn go = Object.FindObjectsByType<TriggerSpawn>(FindObjectsSortMode.None).Single(t => t.flag == TeamGoFlag);
            Put(w9, Plan(w9, new Vector3(9f, 0f, -8.5f)), 90f);
            float t1 = Time.time;
            yield return HoldSoftlockTests.WaitUntil(() => go.Told == 4, 5f);
            Assert.IsTrue(StoryFlags.Has(TeamGoFlag), "her move out of W11 sends them");
            Assert.AreEqual(4, go.Told, "each one is told where she is");
            Assert.IsTrue(go.Radioed, "the CONTROL line plays");
            StringAssert.Contains("Ward team, hold your floor", go.radioLine, "the W9 row of T5_pa.md (round 733)");
            // The FireTeam AI holds cover at the stair door and fires through it first: the first one came into W9 at 29.8 and 30.3 s in
            // two runs, so the wait is 45 s, with a trail of the four every 5 s.
            var trail = new System.Collections.Generic.List<string>();
            float nextNote = 0f;
            // In W9 as the room tracker reads it (Room.At), not only inside the W9 rect: the rect reaches the W12 landing at the door.
            bool InW9(SoldierBrain s) => Room.At(s.transform.position + Vector3.up * 0.1f) == w9;
            yield return HoldSoftlockTests.WaitUntil(() =>
            {
                if (Time.time >= nextNote)
                {
                    nextNote = Time.time + 5f;
                    trail.Add($"{Time.time - t1:0}s: " + string.Join(", ", team.Where(s => s != null).Select(s => $"{s.name} {s.Current} {(Room.At(s.transform.position + Vector3.up * 0.1f)?.id ?? "?")} {Gun(s).ShotsFired} shots")));
                }
                return team.Count(s => s != null && InW9(s)) >= 1;
            }, 45f);
            int inW9 = team.Count(s => s != null && InW9(s));
            float reach = Time.time - t1;
            Debug.Log($"[Round732] the W9 fireteam after she left W11: {inW9} in W9 at {reach:0.0} s; " + string.Join(" | ", trail));
            Assert.GreaterOrEqual(inW9, 1, "they come into W9");
            yield return new WaitForSeconds(1.5f);
            FightStill("w9_fireteam", team);
            int fired = team.Count(s => s != null && s.Alerted);

            // W2: the guards do not hunt. She is next door in W3, out of their sight: they stay on the landing and talk low (round 733).
            // Then she walks into W2 and they fight there.
            Room w3 = Room.Of("W3");
            Put(w3, w3.Centre - w3.transform.position, 0f);
            PostBarks[] talk = post.Select(g => g.GetComponent<PostBarks>()).ToArray();
            yield return HoldSoftlockTests.WaitUntil(() => talk.Any(t => t != null && t.IdleSaid > 0), 15f);
            int idle = talk.Sum(t => t != null ? t.IdleSaid : 0), holds = talk.Sum(t => t != null ? t.HoldsSaid : 0);
            string idleLine = talk.Select(t => t != null ? t.LastIdle : "").FirstOrDefault(l => l.Length > 0) ?? "";
            Assert.Greater(idle, 0, "the two of the post talk low (W2 post: idle) while she is next door");
            Assert.IsTrue(post.All(g => g != null && w2.Contains(g.transform.position, 0.3f)), "the W2 guards stay on their post");
            // 7 m west of the post, in their line of sight (at 14 m, x 3, they did not see her in 3 s).
            Put(w2, Plan(w2, new Vector3(10f, 0f, 12.5f)), 90f);
            yield return HoldSoftlockTests.WaitUntil(() => post.Any(g => g != null && g.Alerted), 10f);
            bool engaged = post.Any(g => g != null && g.Alerted);
            Assert.IsTrue(engaged, "the W2 post fights her when she comes 7 m from it");
            yield return new WaitForSeconds(1.5f);
            FightStill("w2_guards", post);
            Assert.IsTrue(post.All(g => g != null && w2.Contains(g.transform.position, 0.3f)), "the W2 guards fight inside W2");
            Debug.Log($"[Round732] ward: call 1B {callSeconds:0.0} s after Marta; W2 guards {post.Length} (guard_pistol, baton, post W2), engaged in W2 {engaged}, idle talks {idle} ('{idleLine}'), holds said {holds}; W13 post: moved {back.Moved}, dead {back.FoundDead}; lethal id {ResponseTeam.KillerId("guard_pistol")} > row {lethal.killerId}; W9 fireteam 4 x soldier_rifle, told {go.Told}, {inW9} in W9 {reach:0.0} s after she left W11, {fired} alerted");
        }

        [UnityTest]
        public IEnumerator ThePublicFloor_TheG5Shotgun_AndTheG2Grenadier()
        {
            yield return HoldSoftlockTests.LoadWorld();
            yield return HoldSoftlockTests.PastTheWake();
            Room g2 = Room.Of("G2"), g5 = Room.Of("G5");
            Assert.IsNotNull(g2); Assert.IsNotNull(g5);
            yield return HoldSoftlockTests.WaitUntil(() => g5.GetComponentsInChildren<SoldierBrain>().Any(b => b.name == "Soldier_B"), 5f);
            SoldierBrain shotgun = g5.GetComponentsInChildren<SoldierBrain>().Single(b => b.name == "Soldier_B");
            Assert.AreEqual("soldier_shotgun", Gun(shotgun).EnemyId, "G5 Soldier_B carries the shotgun");
            Assert.AreEqual(DummyShooter.Weapon.Shotgun, Gun(shotgun).WeaponKind);
            Assert.IsFalse(g5.GetComponentsInChildren<SoldierBrain>().Any(b => Gun(b) != null && Gun(b).EnemyId == "soldier_pistol"), "no soldier pistol in G5");

            // Round 785 (Bruno: "yes, always four at the door"): the reinforcement fireteam of G2 (round 35) and its hunt are gone. The
            // grenade launcher comes with the new men at the sector C door: the first team is dead, the release, four new men in the foyer.
            Assert.IsNull(g2.transform.Find("[Figures]/Group_Reinforcements"), "no reinforcement group in G2 (round 785)");
            Assert.AreEqual(0, Brains(g5, "G5_Door_Men").Length, "no new man at the door before the release");
            // Round 735 (Bruno: "the G2 repeat plays when the reinforcements enter G2"): the CONTROL repeat, once. Since round 785 the
            // reinforcements are the new men of the door, so it plays when they stand in the foyer.
            TriggerSpawn radio = g2.transform.Find("[Story]/G2_Reinforcements_Radio").GetComponent<TriggerSpawn>();
            Assert.IsFalse(radio.Fired, "no repeat before the new men");
            Assert.AreEqual(0, radio.RadioCount);
            string[] firstTeam = { "Soldier_Pair1_A", "Soldier_Pair1_B", "Soldier_Pair2_A", "Soldier_Pair2_B" };
            yield return HoldSoftlockTests.WaitUntil(() => firstTeam.All(n => g2.transform.Find("[Figures]/" + n) != null && g2.transform.Find("[Figures]/" + n).GetComponent<Health>() != null), 10f);
            foreach (string n in firstTeam) g2.transform.Find("[Figures]/" + n).GetComponent<Health>().Kill();
            StoryFlags.Raise(SectorReleased);
            float appeared = -1f;
            for (float until = Time.time + 15f; Time.time < until && Brains(g5, "G5_Door_Men").Length < 4; )
            {
                if (Brains(g5, "G5_Door_Men").Length == 0) Assert.AreEqual(0, radio.RadioCount, "no repeat while no new man stands at the door");
                yield return null;
            }
            appeared = Time.time;
            SoldierBrain[] four = Brains(g5, "G5_Door_Men");
            Assert.AreEqual(4, four.Length, "four new men at the sector C door");
            string[] ids = four.Select(b => Gun(b).EnemyId).ToArray();
            Assert.AreEqual(1, ids.Count(i => i == "soldier_grenades"), "one grenadier: " + string.Join(", ", ids));
            SoldierBrain grenadier = four.Single(b => Gun(b).EnemyId == "soldier_grenades");
            Assert.AreEqual("G5_Door_Grenadier_0", grenadier.name, "the first new man carries the grenade launcher");
            Assert.AreEqual(DummyShooter.Weapon.GrenadeLauncher, Gun(grenadier).WeaponKind);
            yield return HoldSoftlockTests.WaitUntil(() => radio.RadioCount > 0, 2f);
            Assert.AreEqual(1, radio.RadioCount, "the repeat plays when they stand at the door");
            Assert.LessOrEqual(radio.FiredAt - appeared, 1f, "at once");
            Assert.AreEqual("Control. All teams, containment has failed. Lethal force is recommended.", radio.radioLine, "the repeat row of T5_pa.md (round 733)");
            Assert.AreEqual("r735_control_g2", radio.radioId);
            Assert.IsTrue(StoryFlags.Has("g2_reinforcements_radio"), "its flag keeps it to one time");
            float firedAt = radio.FiredAt;

            // The stills: she walks into each fight.
            Put(g5, shotgun.transform.position - g5.transform.position + new Vector3(0f, 0f, 5f), 180f);
            yield return new WaitForSeconds(3f);
            Still("g5_shotgunner");
            Put(g5, grenadier.transform.position - g5.transform.position + new Vector3(0f, 0f, 5f), 180f);
            yield return new WaitForSeconds(3f);
            Still("g5_door_grenadier");
            Assert.AreEqual(1, radio.RadioCount, "the repeat plays once, also when she comes to the door");
            Debug.Log($"[Round732] public floor: G5 Soldier_B {Gun(shotgun).EnemyId} ({Gun(shotgun).WeaponKind}); the new men of the door {string.Join(", ", four.Select(b => b.name + "=" + Gun(b).EnemyId))}; G2 repeat {radio.RadioCount} time(s), {firedAt - appeared:0.00} s after all four stood in G2 ('{radio.radioLine}')");
        }
    }
}
