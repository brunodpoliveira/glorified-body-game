using System.Linq;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// Round 593 on the saved Act1 scene (Act1Round593): the W4 curtain hangs on the W3 rail, the G5 sheeted door has the plastic sheeting,
    /// the G10 radio is the broadcast radio model at its true size on the counter.
    /// </summary>
    public class Round593SceneTests
    {
        private static Room Get(string id) => Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == id);

        [Test]
        public void TheW3Curtain_TheG5Sheeting_AndTheG10Radio_AreInTheLevel()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Transform props = Get("W3").transform.Find("[Props]");
            Transform curtain = props.Find(Act1Finish.W3CurtainName), rail = props.Find("Curtain_Rail");
            Assert.IsNotNull(curtain, "the curtain of W3");
            Assert.IsNotNull(rail, "its rail");
            Bounds cloth = Bounds(curtain.gameObject), bar = Bounds(rail.gameObject);
            Assert.Less(Mathf.Abs(cloth.max.y - bar.min.y), 0.2f, $"the cloth hangs from the rail (top {cloth.max.y:0.00}, rail {bar.min.y:0.00})");
            Assert.Greater(cloth.size.y, 1.2f, "a hanging cloth, not a box");

            Transform story = Get("G5").transform.Find("[Story]");
            Renderer[] sheet = Act1Lower.G5Sheeting(story != null ? story.gameObject : null).ToArray();
            Assert.Greater(sheet.Length, 0, "the sheeting of the G5 door");
            Assert.IsTrue(sheet.All(r => r.sharedMaterial != null && r.sharedMaterial.name.Contains("plastic_sheeting")), "the plastic sheeting texture: " + string.Join(", ", sheet.Select(r => r.sharedMaterial?.name)));

            Transform g10 = Get("G10").transform.Find("[Props]");
            Transform radio = g10.Find(Act1Round593.RadioModel), box = g10.Find("Radio");
            Assert.IsNotNull(radio, "the radio model");
            Assert.IsNotNull(box, "the radio's box keeps the news (Broadcast)");
            GameObject source = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(radio.gameObject);
            Assert.AreEqual("PF_Shared_broadcast_radio", source != null ? source.name : "none", "the made broadcast radio (round 593)");
            Bounds rb = Bounds(radio.gameObject);
            Assert.Less(Mathf.Abs(rb.center.x - box.position.x) + Mathf.Abs(rb.center.z - box.position.z), 0.6f, "on the place of the old radio");
            Debug.Log($"[Round593] curtain {cloth.size:F2} under the rail at {bar.min.y:0.00}; sheeting on {sheet.Length}; radio {rb.size:F2} at {rb.center:F2}");
        }

        private static Bounds Bounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
