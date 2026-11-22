using System.IO;
using System.Linq;
using NUnit.Framework;
using GlorifiedBody.Editor;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>The player build (2026-10-31, rank 16): a release has the menu, the tutorial and act 1 (START, 2026-11-21), no test room, no training room (2026-11-02) and no Demo scene (retired 2026-11-21).</summary>
    public class PlayerBuildTests
    {
        [Test]
        public void TheRelease_StartsAtTheMenu_AndHasNoTestOrLookRoom()
        {
            var scenes = PlayerBuild.ReleaseScenes().Select(Path.GetFileNameWithoutExtension).ToList();
            Assert.AreEqual("Main_Menu", scenes[0], "the menu loads first");
            CollectionAssert.Contains(scenes, "Act1", "START: the act 1 level (Bruno, 2026-11-21)");
            CollectionAssert.Contains(scenes, "Act1_Ward", "the ward slice of act 1");
            CollectionAssert.DoesNotContain(scenes, "Demo", "the Demo scene is retired (Bruno, 2026-11-21)");
            CollectionAssert.Contains(scenes, "Tutorial", "the tutorial mode");
            CollectionAssert.DoesNotContain(scenes, "TrainingRoom", "the training room is dev only (Bruno, 2026-11-02)");
            Assert.IsFalse(scenes.Any(s => s.EndsWith("Test") || s.StartsWith("LookTest") || s.StartsWith("TravelTest")), "no test or look room: " + string.Join(", ", scenes));
            Assert.AreEqual(new[] { "Main_Menu", "Tutorial", "Act1", "Act1_Ward" }, scenes.ToArray(), "the menu, the tutorial, act 1 and its ward slice: no room scenes");
        }

        [Test]
        public void TheDevBuild_HasEveryRoom()
        {
            var scenes = PlayerBuild.DevScenes().Select(Path.GetFileNameWithoutExtension).ToList();
            Assert.AreEqual("Main_Menu", scenes[0]);
            CollectionAssert.Contains(scenes, "KitTest");
            CollectionAssert.Contains(scenes, "ScreenTest");
            CollectionAssert.Contains(scenes, "TrainingRoom");
            CollectionAssert.Contains(scenes, "Act1");
            CollectionAssert.DoesNotContain(scenes, "Demo", "the Demo scene is retired (Bruno, 2026-11-21)");
            Assert.Greater(scenes.Count, PlayerBuild.ReleaseScenes().Count);
        }
    }
}
