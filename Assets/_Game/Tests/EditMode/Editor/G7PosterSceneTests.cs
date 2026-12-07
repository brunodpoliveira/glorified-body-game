using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// The motivational poster of G7 (round 615) on the saved Act1 scene: one framed print of Bruno's pick on a G7 wall at eye height, its
    /// face into the room, a wall behind it, nothing in front of it, a fixed camera of G7 that shows all of it, and a plain wall prop (no
    /// collider, no examine, no pickup).
    /// </summary>
    public class G7PosterSceneTests
    {
        [Test]
        public void ThePoster_HangsInG7_AndAG7CameraShowsAllOfIt()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            Room room = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == Act1G7Poster.RoomId);
            Transform props = room.transform.Find("[Props]");
            Transform[] found = props.Cast<Transform>().Where(t => t.name == Act1G7Poster.Name).ToArray();
            Assert.AreEqual(1, found.Length, "one poster in G7 (the patch is safe to run again)");
            Transform poster = found[0];
            Renderer print = poster.Find("Print").GetComponent<Renderer>();
            Texture tex = print.sharedMaterial.GetTexture("_BaseMap");
            Assert.IsNotNull(tex, "the print's picture");
            StringAssert.Contains("G7_poster_motorbike_fall", tex.name);
            Assert.AreEqual(0.60f, print.transform.lossyScale.x, 0.01f, "0.6 m wide");
            Assert.AreEqual(0.894f, print.transform.lossyScale.y, 0.01f, "about 0.9 m high (the picture's shape)");
            Assert.AreEqual(4, poster.Cast<Transform>().Count(t => t.name.StartsWith("Frame_")), "a frame of four bars");

            Vector3 normal = -poster.forward;
            Vector3 toMiddle = room.Centre - poster.position;
            toMiddle.y = 0f;
            Assert.Greater(Vector3.Dot(normal, toMiddle.normalized), 0.3f, "the face looks into the room");
            Assert.That(poster.position.y - room.transform.position.y, Is.InRange(1.3f, 1.8f), "at eye height");
            Assert.IsTrue(Physics.Raycast(poster.position + normal * 0.1f, -normal, 0.25f, ~0, QueryTriggerInteraction.Ignore), "a wall behind it");

            float best = room.GetComponentsInChildren<FixedCamera>(true)
                .Max(fc => Act1G7Poster.Seen(fc, poster.position + normal * Act1G7Poster.Depth, normal, poster.right));
            Assert.Greater(best, 80f, "a fixed camera of G7 shows all of it, large enough to read the one-liner");

            Assert.IsEmpty(poster.GetComponentsInChildren<Collider>(true), "a wall prop: no collider");
            Assert.IsNull(poster.GetComponentInChildren<Interactable>(true), "no examine, no pickup");
        }
    }
}
