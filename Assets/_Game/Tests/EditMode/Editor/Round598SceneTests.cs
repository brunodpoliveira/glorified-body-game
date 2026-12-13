using System.Linq;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// Rounds 598 to 602 on the saved Act1 scene: the G8 squad behind its flag and its watcher, L13 on the launcher case behind the firemen's
    /// flag, the hand truck in U0 in front of the steel door (not in its doorway, not in U1), the five W14 drawings (examined, not taken; drawing 2 left in round 728).
    /// </summary>
    public class Round598SceneTests
    {
        private static Room Get(string id) => Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == id);

        [Test]
        public void TheG8Squad_L13_TheTruckInU0_AndTheW14Drawings_AreInTheLevel()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room g8 = Get("G8"), g11 = Get("G11");
            Transform squad = g8.transform.Find("[Figures]/" + Act1Round598.SquadGroup);
            Assert.IsNotNull(squad, "the G8 squad");
            FlagGate gate = squad.GetComponent<FlagGate>();
            Assert.AreEqual(Act1Round598.SquadFlag, gate.flag);
            Assert.IsTrue(gate.showWhenRaised && gate.waitUnseen, "shown by the flag, where she cannot see them");
            EnemySpawn[] four = squad.GetComponentsInChildren<EnemySpawn>(true);
            Assert.AreEqual(4, four.Length, "four soldiers (round 598)");
            Assert.IsTrue(four.All(s => s.kind.StartsWith("soldier")), "soldiers");
            Assert.IsTrue(four.All(s => g11.Contains(s.transform.position)), "they wait in the break room G11: " + string.Join(", ", four.Select(s => s.transform.position.ToString("F1"))));
            VisitSquad watch = g8.GetComponentsInChildren<VisitSquad>(true).Single();
            Assert.AreEqual(g8, watch.room);
            Assert.AreEqual(squad, watch.group);
            Assert.IsTrue(watch.gameObject.activeSelf, "the watcher is not under the hidden group");

            Transform caseGroup = g8.transform.Find("[Props]/" + Act1Round598.CaseGroup);
            Assert.IsNotNull(caseGroup, "the launcher case group");
            Assert.AreEqual(FiremanDirector.CamePrefix + "G8", caseGroup.GetComponent<FlagGate>().flag, "it comes with the firemen");
            ItemPickup l13 = caseGroup.GetComponentsInChildren<ItemPickup>(true).Single();
            Assert.AreEqual("l13_standing_order", l13.item.itemId);
            StringAssert.Contains("STANDING ORDER 41", l13.item.logText);
            Assert.IsNotNull(l13.transform.Find("Look"), "the laminated card look (Act1Logs)");
            Assert.IsTrue(g8.Contains(l13.transform.position), "in G8");

            Room u0 = Get("U0"), u1 = Get("U1");
            Assert.IsNull(u1.transform.Find("[Props]/" + Act1Finish.TruckName), "no hand truck in U1");
            Transform truck = u0.transform.Find("[Props]/" + Act1Finish.TruckName);
            Assert.IsNotNull(truck, "the hand truck in U0");
            Assert.IsNotNull(truck.GetComponent<HandTruck>());
            Room.Exit door = u0.exits.First(e => e.to == "U1");
            Vector3 mouth = u0.transform.TransformPoint(door.mouth);
            Vector3 off = truck.position - mouth;
            float back = -Vector3.Dot(off, u0.transform.TransformDirection(door.outward).normalized);
            float side = Mathf.Abs(Vector3.Dot(off, Vector3.Cross(Vector3.up, u0.transform.TransformDirection(door.outward).normalized)));
            Assert.IsTrue(u0.Contains(truck.position), "inside U0");
            Assert.That(back, Is.InRange(1.0f, 3.0f), "in front of the steel door");
            Assert.IsTrue(side > door.width * 0.5f + 0.2f || back > 1.4f, $"not in the doorway (back {back:0.00} m, side {side:0.00} m)");

            Transform w14 = Get("W14").transform.Find("[Props]");
            foreach (string old in Act1W14Drawings.Old) Assert.IsNull(w14.Find(old), "the greybox box goes: " + old);
            // Round 728: drawing 2 (the door with the red dot and the code) left; drawings 1, 3, 4, 5 and 6 keep their numbers.
            Assert.IsFalse(w14.Cast<Transform>().Any(t => t.name.StartsWith($"{Act1W14Drawings.Prefix}{Act1W14Drawings.Removed}_")), "no drawing 2 (round 728)");
            CollectionAssert.AreEquivalent(new[] { 1, 3, 4, 5, 6 }, Act1W14Drawings.Drawings.Select(d => d.n).ToArray(), "the five drawings");
            foreach (int n in Act1W14Drawings.Drawings.Select(d => d.n))
            {
                Transform d = w14.Find($"{Act1W14Drawings.Prefix}{n}_{Act1W14Drawings.Name(n)}");
                Assert.IsNotNull(d, "drawing " + n);
                Examinable look = d.GetComponent<Examinable>();
                Assert.IsNotNull(look, "examined (round 601)");
                Assert.AreEqual(Act1W14Drawings.Comment(n, Act1W14Drawings.Name(n)), look.comment, "Lucy's comment of round 605");
                StringAssert.DoesNotContain("PLACEHOLDER", look.comment, "the CANON words (game/lines/W14_drawings.md)");
                Assert.IsNull(d.GetComponentInChildren<ItemPickup>(true), "not taken (round 601)");
                Renderer r = d.GetComponent<Renderer>();
                Assert.IsNotNull(r.sharedMaterial.GetTexture("_BaseMap"), "the drawing's picture");
                Assert.Greater(r.bounds.min.y - Get("W14").transform.position.y, 0.9f, "over the foam pads");
            }
            Debug.Log($"[Round598] squad at {string.Join(", ", four.Select(s => s.transform.position.ToString("F1")))}; L13 at {l13.transform.position:F2}; truck {back:0.00} m back, {side:0.00} m aside");
        }
    }
}
