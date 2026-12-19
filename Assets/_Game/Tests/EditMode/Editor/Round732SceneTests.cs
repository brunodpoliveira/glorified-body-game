using System.Linq;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Enemy;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// Round 732 on the saved scenes (Act1 and the ward slice Act1_Ward): the call 1B in W9 and its triggers, the W9 fireteam of four
    /// rifles on the W12 landing behind its gate and its two triggers in W11, the two guards of the W2 lift landing behind the call (a pistol
    /// and a baton, a post), the W5 guards' return to W13, and on floor 1 (Act1 only) the shotgun of G5 Soldier_B and the one grenadier of
    /// the G2 reinforcements.
    /// </summary>
    public class Round732SceneTests
    {
        private static Room Get(string id) => Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == id);

        [Test]
        public void TheWholeLevel_HasEveryPartOfRound732() => Check(Act1World.ScenePath, floor1: true);

        [Test]
        public void TheWardSlice_HasTheWardPartsOfRound732() => Check(Act1World.WardScenePath, floor1: false);

        private static void Check(string path, bool floor1)
        {
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Room w2 = Get("W2"), w5 = Get("W5"), w9 = Get("W9"), w11 = Get("W11"), w12 = Get("W12"), w13 = Get("W13");

            // The call 1B (beat 14).
            ScriptedSequence call = w9.transform.Find("[Story]/" + Act1Round732.CallName).GetComponent<ScriptedSequence>();
            Assert.AreEqual(ResponseTeam.Call1BFlag, call.doneFlag);
            Assert.IsTrue(call.steps.Count(s => s.kind == StepKind.PA) >= 2, "the two lines of call 1B");
            StringAssert.Contains("assigned posts", string.Join(" ", call.steps.Select(s => s.text)));
            TriggerSpawn t9 = w9.transform.Find("[Story]/" + Act1Round732.CallTriggerW9).GetComponent<TriggerSpawn>();
            Assert.AreEqual(w9, t9.inRoom);
            Assert.AreEqual(call, t9.sequence);
            CollectionAssert.Contains(t9.anyFlags, Act1Round732.MartaBeatFlag, "after Marta's beat");
            Assert.AreEqual(call, w11.transform.Find("[Story]/" + Act1Round732.CallTriggerW11).GetComponent<TriggerSpawn>().sequence, "or in W11");

            // The W9 fireteam.
            Transform team = w12.transform.Find("[Figures]/" + Act1Round732.TeamGroup);
            Assert.IsNotNull(team, "the W9 fireteam");
            FlagGate gate = team.GetComponent<FlagGate>();
            Assert.AreEqual(Act1Round732.TeamFlag, gate.flag);
            Assert.IsTrue(gate.showWhenRaised && gate.waitUnseen, "shown by its flag, where she cannot see them");
            EnemySpawn[] four = team.GetComponentsInChildren<EnemySpawn>(true);
            Assert.AreEqual(4, four.Length, "a fireteam of four (round 732)");
            Assert.IsTrue(four.All(s => s.kind == "soldier_rifle"), "rifles only: " + string.Join(", ", four.Select(s => s.kind)));
            Assert.IsTrue(four.All(s => w12.Contains(s.transform.position)), "on the landing of W12: " + string.Join(", ", four.Select(s => s.transform.position.ToString("F1"))));
            TriggerSpawn arm = w11.transform.Find("[Story]/" + Act1Round732.TeamArm).GetComponent<TriggerSpawn>();
            TriggerSpawn go = w11.transform.Find("[Story]/" + Act1Round732.TeamGo).GetComponent<TriggerSpawn>();
            Assert.AreEqual(Act1Round732.TeamFlag, arm.flag);
            Assert.AreEqual(w11, arm.inRoom);
            Assert.AreEqual("office_key", arm.needItem);
            CollectionAssert.Contains(arm.needFlags, ResponseTeam.Call1BFlag, "no soldier before beat 14");
            Assert.AreEqual(Act1Round732.TeamGoFlag, go.flag);
            Assert.AreEqual(w11, go.leftRoom, "she leaves W11");
            Assert.AreEqual("office_key", go.needItem, "with the key");
            Assert.AreEqual(TriggerSpawn.Then.Hunt, go.then);
            Assert.AreEqual(team, go.group);
            Assert.AreEqual(Act1Round732.ControlLine(), go.radioLine, "the W9 row of T5_pa.md (round 733)");

            // The W2 lift landing.
            Transform post = w2.transform.Find("[Figures]/" + Act1Round732.PostGroup);
            Assert.IsNotNull(post, "the W2 post");
            Assert.AreEqual(ResponseTeam.Call1BFlag, post.GetComponent<FlagGate>().flag, "after the call 1B");
            EnemySpawn[] two = post.GetComponentsInChildren<EnemySpawn>(true);
            Assert.AreEqual(2, two.Length, "two guards");
            Assert.IsTrue(two.All(s => s.kind == "guard_pistol" && s.baton), "a pistol and a baton each");
            Assert.IsTrue(two.All(s => s.leashUntilFlag == Act1Round732.PostsReleased), "a post");
            Assert.IsTrue(two.All(s => w2.Contains(s.transform.position)), "in W2");
            Assert.IsTrue(two.All(s => s.barkPrefix == BarkSituation.W2PostPrefix), "their own barks (round 733)");
            Assert.IsTrue(post.parent.name == "[Figures]", "the post guards are under [Figures], never [Props] (the dressing pass of W2)");

            // The W5 guards to W13.
            PostReturn back = w13.transform.Find("[Story]/" + Act1Round732.PostReturnName).GetComponent<PostReturn>();
            Assert.AreEqual(ResponseTeam.Call1BFlag, back.flag);
            Assert.AreEqual(w13, back.post);
            Assert.AreEqual(w5.transform.Find("[Figures]"), back.figures);
            CollectionAssert.AreEqual(Act1Round732.W5Guards, back.names);
            Assert.IsTrue(back.names.All(n => back.figures.Find(n) != null), "the W5 guards are in the scene");
            Assert.IsTrue(back.spots.All(p => w13.Contains(p)), "the spots are in W13");

            if (!floor1) return;
            Room g5 = Get("G5"), g2 = Get("G2");
            EnemySpawn shotgun = g5.GetComponentsInChildren<EnemySpawn>(true).Single(s => s.name == "Soldier_B");
            Assert.AreEqual("soldier_shotgun", shotgun.kind, "G5 Soldier_B carries the shotgun");
            // Round 785 (Bruno: "yes, always four at the door"): the reinforcement group of G2 is gone. The new men of the sector C door
            // stand in the foyer: for each of the four spots a plain man and a man with the grenade launcher, each under his own gate.
            Assert.IsNull(g2.transform.Find("[Figures]/Group_Reinforcements"), "no reinforcement group in G2");
            Assert.IsNull(g2.transform.Find("[Story]/Team_Reinforcement"), "no TeamReinforcement in G2");
            Transform men = g5.transform.Find("[Figures]/G5_Door_Men");
            Assert.IsNotNull(men, "the new men of the sector C door");
            EnemySpawn[] reinforcements = men.GetComponentsInChildren<EnemySpawn>(true);
            Assert.AreEqual(8, reinforcements.Length, "two markers for each of the four spots");
            Assert.AreEqual(4, reinforcements.Count(s => s.kind == "soldier_grenades"), "a man with the grenade launcher for each spot (the first new man is he)");
            Assert.AreEqual(4, men.GetComponentsInChildren<FlagGate>(true).Count(g => g.flag.EndsWith("_new_g")), "his gate");
            // Round 735: the CONTROL repeat. Since round 785 it plays when a new man stands at the door.
            TriggerSpawn radio = g2.transform.Find("[Story]/" + Act1Round732.G2RadioName).GetComponent<TriggerSpawn>();
            Assert.AreEqual(Act1Round732.G2RadioFlag, radio.flag, "once (its flag)");
            CollectionAssert.Contains(radio.needFlags, GlorifiedBody.Editor.Demo.DemoPublic.Released, "after the release of sector C");
            Assert.AreEqual(men, radio.group);
            Assert.AreEqual(g5, radio.groupIn, "when they stand in the foyer");
            Assert.AreEqual(TriggerSpawn.Then.Radio, radio.then);
            Assert.AreEqual("CONTROL", radio.radioSpeaker);
            Assert.AreEqual(Act1Round732.G2RepeatId, radio.radioId);
            Assert.AreEqual(Act1Round732.G2RepeatLine(), radio.radioLine, "the repeat row of T5_pa.md, by its words");
            Assert.AreEqual(Act1Round732.G2RepeatFallback, radio.radioLine, "the words of the repeat (round 733)");
        }
    }
}
