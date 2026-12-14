using System.Linq;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// Round 591 on the saved Act1 scene (Act1Round591): the airlock sign, the booth button and its plate, the runner's lines from the bark
    /// book, L42 on a clerk's monitor in G8 and L43 in a binder in G9, each with its final look.
    /// </summary>
    public class Round591SceneTests
    {
        private static T Named<T>(string name) where T : Component =>
            Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.name == name);

        [Test]
        public void TheHoldSigns_TheBooth_TheRunner_AndTheOnsLogs_AreInTheLevel()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            SignWords card = Named<SignWords>("Sign_Card_Door");
            Assert.IsNotNull(card, "the airlock sign");
            Assert.AreEqual("AIRLOCK. CARD ACCESS ONLY.", card.words);
            StringAssert.Contains("AIRLOCK", card.transform.Find("Words")?.GetComponent<TextMeshPro>()?.text ?? "", "the words drawn on the plate");

            FlagSwitch sw = Named<FlagSwitch>("Theater_Release");
            Assert.AreEqual("Press the door release?", sw.question);
            SignWords plate = Named<SignWords>("Sign_Theater_Release");
            Assert.IsNotNull(plate, "the label plate of the button");
            Assert.AreEqual("THEATER DOOR RELEASE", plate.words);
            float apart = Vector3.Distance(plate.transform.position, sw.transform.position);
            Assert.Less(apart, 0.6f, $"the plate is by the button ({apart:0.00} m)");
            Assert.Greater(plate.transform.position.y, sw.transform.position.y, "over it");

            EnemySpawn runner = Object.FindObjectsByType<EnemySpawn>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s.kind == "labworker" && s.escapeLines != null && s.escapeLines.Length == 2);
            Assert.IsNotNull(runner, "the runner with his two escape lines");
            Assert.AreEqual("The subject is loose and he's down and he isn't moving!", runner.escapeLines[0]);
            Assert.AreEqual("I'm in the stores, I'm in the corner, is anybody watching the monitors?", runner.escapeLines[1]);
            // Round 633: the card moves to the nurse of the Theater booth, so the runner has no give line now (Act1Round633).
            Assert.IsEmpty(runner.giveLine ?? "", "round 633: the runner has no card, so no give line");
            // Round 638 CANON (take A2 and B1): the nurse's card lines.
            EnemySpawn nurse = Named<EnemySpawn>("Nurse_Booth");
            Assert.IsNotNull(nurse, "the nurse of the booth (round 633)");
            Assert.AreEqual("Take my card, it opens the glass door at the airlock, just go.", nurse.giveLine, "round 638: the nurse's give line");
            Assert.AreEqual("They don't give the nurses cards, okay, so I can't help you.", nurse.denyLine, "round 638: the nurse's deny line");

            foreach ((string name, string room, string id) in new[] { ("L42_Ons_Email", "G8", "l42_ons_invoice"), ("L43_Ons_Schedule", "G9", "l43_ons_schedule") })
            {
                ItemPickup log = Named<ItemPickup>(name);
                Assert.IsNotNull(log, name);
                Assert.AreEqual(room, log.GetComponentInParent<Room>(true)?.id, name + " room");
                Assert.AreEqual(id, log.item.itemId, name + " item");
                Assert.IsNotNull(log.transform.Find("Look"), name + " has its final look (Act1Logs)");
                Debug.Log($"[Round591] {name}: {log.transform.position:F2}, the look at {log.transform.Find("Look").position:F2}");
            }
            StringAssert.Contains("on-call death squad", Named<ItemPickup>("L42_Ons_Email").item.logText);
            StringAssert.Contains("SCHEDULE B", Named<ItemPickup>("L43_Ons_Schedule").item.logText);
        }
    }
}
