using System.Linq;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// Chéri's Employee of the Month plaques (Bruno, 2026-12-07) on the saved Act1 scene: one in G10 and one in G11, on a wall at eye
    /// height, its face into the room with its texture, the wall behind it, no other prop through it, and read in place like the warning signs
    /// (ReadableSign: not examined, not taken). The W2 letter's copy of its words is the Winwood Reade quote of T77 (round 609).
    /// </summary>
    public class CheriPlaqueSceneTests
    {
        private static Room Get(string id) => Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == id);

        [Test]
        public void ThePlaquesOfCheri_HangInG10AndG11()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            foreach (string id in Act1CheriPlaques.Rooms)
            {
                Room room = Get(id);
                Transform props = room.transform.Find("[Props]");
                Transform[] found = props.Cast<Transform>().Where(t => t.name == Act1CheriPlaques.Name).ToArray();
                Assert.AreEqual(1, found.Length, $"one plaque in {id} (the patch is safe to run again)");
                Transform plaque = found[0];
                Transform face = plaque.Find("Face");
                Assert.IsNotNull(face, "the face");
                Renderer fr = face.GetComponent<Renderer>();
                Texture tex = fr.sharedMaterial.GetTexture("_BaseMap");
                Assert.IsNotNull(tex, "the plaque's picture");
                StringAssert.Contains("cheri_plaque", tex.name);

                Vector3 normal = -plaque.forward;
                Vector3 toMiddle = room.Centre - plaque.position;
                toMiddle.y = 0f;
                Assert.Greater(Vector3.Dot(normal, toMiddle.normalized), 0.5f, $"{id}: the face looks into the room");
                float height = plaque.position.y - room.transform.position.y;
                Assert.That(height, Is.InRange(1.2f, 2.0f), $"{id}: at eye height");
                Assert.IsTrue(room.Contains(plaque.position + normal * 0.5f), $"{id}: in the room");
                Assert.IsTrue(Physics.Raycast(plaque.position + normal * 0.1f, -normal, out RaycastHit hit, 0.25f, ~0, QueryTriggerInteraction.Ignore), $"{id}: a wall behind it");

                Bounds pb = fr.bounds;
                foreach (Renderer r in plaque.GetComponentsInChildren<Renderer>()) pb.Encapsulate(r.bounds);
                pb.Expand(-0.004f);
                // Nothing stands in front of it: the plaque's face, pushed 40 cm into the room.
                pb.Encapsulate(new Bounds(pb.center + normal * 0.4f, pb.size));
                Renderer through = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .Where(r => r.enabled && !r.transform.IsChildOf(plaque) && Act1CheriPlaques.Small(r))
                    .FirstOrDefault(r => r.bounds.Intersects(pb));
                Assert.IsNull(through, $"{id}: no prop or door frame through or in front of the plaque: {(through != null ? through.name : "")}");

                Assert.IsNull(plaque.GetComponentInChildren<ItemPickup>(true), "not taken");
                Assert.IsNull(plaque.GetComponentInChildren<Examinable>(true), "no comment of hers");
                ReadableSign read = plaque.GetComponent<ReadableSign>();
                Assert.IsNotNull(read, "read in place like the warning signs (Bruno, 2026-12-07)");
                Assert.IsTrue(read.ReadOnly && read.Gives == null, "never collected");
                StringAssert.Contains("EMPLOYEE OF THE MONTH", read.words);
                StringAssert.Contains("CHÉRI", read.words);
                Assert.AreEqual(face, read.Page, "the closeup frames the face");
                Assert.IsNotNull(read.point, "the read point");
                Assert.Greater(Vector3.Dot(read.point.position - plaque.position, normal), 0.03f, "the read point is in front of the face");
                Debug.Log($"[CheriPlaque] {id} at {plaque.position:F2}, {height:0.00} m over the floor, facing {normal:F1}");
            }

            // The W2 letter: the reader and the copy of the words follow the new picture (round 609).
            SignWords[] pain = Object.FindObjectsByType<SignWords>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(s => s.name == "Sign_Pain").ToArray();
            Assert.IsNotEmpty(pain, "the W2 letter");
            foreach (SignWords s in pain)
            {
                StringAssert.Contains("immortality will be invented", s.words, "the Winwood Reade quote");
                StringAssert.DoesNotContain("healing hurts", s.words, "the words of round 138 are gone");
                if (s.TryGetComponent(out ReadableSign read)) Assert.AreEqual(s.words, read.words, "the reader shows the same words");
            }
        }
    }
}
