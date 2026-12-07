using System.Linq;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// The two documents of the chapel G4 on the saved Act1 scene (round 616, Bruno, 2026-12-07: "form 1 and form 3"). L45, the book of
    /// intentions, lies open on the lectern beside the way in; L46, the chapel notice, hangs on the round wall at eye height on the other
    /// side. Both are pickups with their words from DEMO_PLAN §8, both show their look (Act1Logs), and nothing stands in them or before them.
    /// </summary>
    public class ChapelDocsSceneTests
    {
        [Test]
        public void TheBookAndTheNotice_AreInTheChapel()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            Room room = Act1ChapelDocs.Get();
            Assert.IsNotNull(room, "G4");
            Transform props = room.transform.Find("[Props]");
            Vector3 c = Act1ChapelDocs.Middle(room);

            foreach ((string name, string id, string words) in new[]
            {
                (Act1ChapelDocs.Book, "l45_book_of_intentions", "For whoever is in surgery tonight."),
                (Act1ChapelDocs.Notice, "l46_chapel_notice", "Week of Monday, December 28"),
            })
            {
                Transform[] found = props.Cast<Transform>().Where(t => t.name == name).ToArray();
                Assert.AreEqual(1, found.Length, $"one {name} (the patch is safe to run again)");
                ItemPickup p = found[0].GetComponent<ItemPickup>();
                Assert.IsNotNull(p, $"{name} is a pickup, like every log of act 1");
                Assert.AreEqual(id, p.item.itemId);
                StringAssert.Contains(words, p.item.logText, $"{name}: the words of DEMO_PLAN §8");
                Transform look = p.transform.Find("Look");
                Assert.IsNotNull(look, $"{name}: its look (Act1Logs)");
                Assert.IsTrue(look.GetComponentsInChildren<Renderer>().Any(r => r.enabled), $"{name}: the look shows");
                Assert.Greater(Act1ChapelDocs.FromWayIn(room, p.transform.position), Act1ChapelDocs.Gap + 2f, $"{name}: beside the way in, not in it");
                Assert.IsNull(Act1ChapelDocs.Doorway(room, c, Act1ChapelDocs.Level(p.transform.position - c), name == Act1ChapelDocs.Book ? 0.3f : 0.1f), $"{name}: no doorway blocked (the shortcut SC3 from G16)");
                Debug.Log($"[ChapelDocs] {name} at {p.transform.position:F2}, {Act1ChapelDocs.FromWayIn(room, p.transform.position):0}° from the way in");
            }

            // The book on the lectern.
            Transform lectern = props.Find(Act1ChapelDocs.Lectern);
            Assert.IsNotNull(lectern, "the lectern");
            Assert.IsTrue(lectern.GetComponentsInChildren<Collider>().Any(x => x.enabled && !x.isTrigger), "the lectern is solid");
            Bounds lb = Bounds(lectern.gameObject);
            Transform book = props.Find(Act1ChapelDocs.Book);
            Bounds bb = Bounds(book.Find("Look").gameObject);
            Assert.That(bb.center.y, Is.InRange(lb.max.y - 0.25f, lb.max.y + 0.1f), "the book lies on the lectern's top");
            Assert.IsTrue(lb.Contains(new Vector3(bb.center.x, lb.center.y, bb.center.z)), "the book is over the lectern");
            float back = lectern.GetComponentsInChildren<MeshFilter>().SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v)))
                .Max(v => new Vector2(v.x - c.x, v.z - c.z).magnitude);
            Assert.That(back, Is.InRange(Act1ChapelDocs.WallRadius - 0.45f, Act1ChapelDocs.WallRadius), "the lectern stands by the wall, not through it");
            Renderer through = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.enabled && Act1CheriPlaques.Small(r) && !r.transform.IsChildOf(lectern) && !r.transform.IsChildOf(book))
                .FirstOrDefault(r => Shrunk(lb).Intersects(r.bounds));
            Assert.IsNull(through, $"nothing through the lectern: {(through != null ? through.name : "")}");

            // The notice on the wall, at eye height, its face to the middle.
            Transform notice = props.Find(Act1ChapelDocs.Notice);
            Bounds nb = Bounds(notice.Find("Look").gameObject);
            float height = nb.center.y - room.BaseY;
            Assert.That(height, Is.InRange(1.2f, 1.8f), "the notice at eye height");
            float r0 = new Vector2(nb.center.x - c.x, nb.center.z - c.z).magnitude;
            Assert.That(r0, Is.InRange(Act1ChapelDocs.WallRadius - 0.08f, Act1ChapelDocs.WallRadius + 0.01f), "the notice on the round wall");
            Bounds front = nb;
            front.Encapsulate(nb.center + Act1ChapelDocs.Level(c - nb.center) * 0.4f);
            Renderer before = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.enabled && Act1CheriPlaques.Small(r) && !r.transform.IsChildOf(notice))
                .FirstOrDefault(r => Shrunk(front).Intersects(r.bounds));
            Assert.IsNull(before, $"nothing through or before the notice: {(before != null ? before.name : "")}");
        }

        /// <summary>
        /// The candle stand of the chapel is a floor candelabrum a little taller than a person, and it stands clear of every pew
        /// (Bruno, 2026-12-07: "the candles are too close to the chair", "candelabrum should be taller, slighlty taller than a person").
        /// </summary>
        [Test]
        public void TheCandleStand_StandsClearOfThePews()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            Room room = Act1ChapelDocs.Get();
            Assert.IsNotNull(room, "G4");
            Bounds stand = Act1ChapelCandles.Stand(room);
            Assert.AreNotEqual(Vector3.zero, stand.size, "the stock candle stand");
            Assert.IsNotEmpty(Act1ChapelCandles.Pews(room), "the pews");
            Assert.That(stand.max.y - room.BaseY, Is.InRange(1.8f, 2.1f), "a floor candelabrum, a little taller than a person (Bruno, 2026-12-07)");
            Assert.That(stand.min.y - room.BaseY, Is.InRange(-0.02f, 0.03f), "it stands on the floor");
            float gap = Act1ChapelCandles.PewGap(room, stand);
            Assert.GreaterOrEqual(gap, Act1ChapelCandles.Clearance - 0.01f, "the candles clear of every pew");
            Assert.IsNull(Act1ChapelCandles.Fault(room, stand), "the stand hides neither the book nor the notice from a G4 camera");
            Vector3 c = Act1ChapelDocs.Middle(room);
            Assert.IsNull(Act1ChapelDocs.Doorway(room, c, Act1ChapelDocs.Level(stand.center - c), 0.2f), "no doorway blocked");
            // The hidden boxes and the light go with the model.
            Transform foot = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Act1ChapelCandles.Name + "_Foot");
            if (foot != null) Assert.Less(new Vector2(foot.position.x - stand.center.x, foot.position.z - stand.center.z).magnitude, 0.3f, "the foot's collider under the stand");
            Transform light = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Act1ChapelCandles.Light);
            if (light != null) Assert.Less(new Vector2(light.position.x - stand.center.x, light.position.z - stand.center.z).magnitude, 0.3f, "the fill light over the stand");
            Debug.Log($"[ChapelDocs] the candle stand at {stand.center:F2}, {gap:0.00} m from the nearest pew");
        }

        /// <summary>The candelabrum of the Dining Hall G18 is the same tall floor stand, on the floor, with nothing in its way (Bruno, 2026-12-07: "Yes, G18 too").</summary>
        [Test]
        public void TheHallCandelabrum_IsTall()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            Room hall = Act1ChapelCandles.Get(Act1ChapelCandles.HallRoom);
            Assert.IsNotNull(hall, "G18");
            Transform model = hall.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Act1ChapelCandles.Hall + "_Model");
            Assert.IsNotNull(model, "the hall's candelabrum");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Mesh>(Act1ChapelCandles.TallMesh), model.GetComponent<MeshFilter>()?.sharedMesh, "the tall mesh");
            Bounds b = Act1ChapelCandles.Stand(hall, Act1ChapelCandles.Hall);
            Assert.That(b.size.y, Is.InRange(1.8f, 2.1f), "a little taller than a person");
            Assert.IsTrue(Physics.Raycast(b.center + Vector3.up * 0.2f - Vector3.up * (b.extents.y - 0.02f), Vector3.down, out RaycastHit floor, 0.3f, ~0, QueryTriggerInteraction.Ignore) && floor.distance < 0.25f, "it stands on a floor");
            Assert.IsNull(Act1ChapelCandles.InTheWay(hall, Act1ChapelCandles.Hall), "nothing in its way");
            Debug.Log($"[ChapelDocs] the hall candelabrum at {b.center:F2}, {b.size.y:0.00} m high");
        }

        private static Bounds Shrunk(Bounds b)
        {
            b.Expand(-0.02f);
            return b;
        }

        private static Bounds Bounds(GameObject g)
        {
            Renderer[] rs = g.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
