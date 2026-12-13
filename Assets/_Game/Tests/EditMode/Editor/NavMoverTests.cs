using System.Linq;
using GlorifiedBody.Editor;
using GlorifiedBody.Editor.Act1;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// The things that move and the NavMesh (Bruno, 2026-12-12: the movable chairs of H7 cut holes in the NavMesh; "ensure it won't happen
    /// again"; his pick: "Small ones steer"). On the saved Act1 scene, the ward slice and their baked NavMeshes: no mover is in the bake, a small mover (a chair,
    /// a crate) steers and makes no hole, a big mover (a table, a planter) carves, and no mover stands on an old hole of the bake.
    /// </summary>
    public class NavMoverTests
    {
        [TestCase(Act1World.ScenePath, Act1World.NavPath, 50)]
        [TestCase(Act1World.WardScenePath, Act1World.WardNavPath, 5)]
        public void EveryMover_FollowsTheRule_AndTheBakeHasNoHoleUnderIt(string scenePath, string navPath, int least)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            GameObject navRoot = Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single().gameObject;
            var movers = NavMovers.Movers(navRoot);
            Assert.Greater(movers.Count, least, "the chairs, tables and crates of the level are movers");
            Assert.Greater(movers.Count(NavMovers.Small), movers.Count / 2, "most movers are small (chairs, crates)");
            foreach (Transform group in navRoot.GetComponentsInChildren<Transform>(true).Where(t => t.name == Act1ControlRoomDressing.GroupName))
                Assert.IsFalse(group.Cast<Transform>().Any(t => t.name.StartsWith("Solid_Office_Chair_") || t.name.StartsWith("Look_Office_Chair_")), "the office chairs of H7 are movers (ChairsMove)");
            var faults = NavMovers.Faults(navRoot);
            Assert.IsEmpty(faults, "run tools/unity.sh exec GlorifiedBody.Editor.NavMovers.FixAndRebake:\n" + string.Join("\n", faults));
            var holes = NavMovers.BakeHoles(navRoot, navPath);
            Assert.IsEmpty(holes, "bake the NavMesh again (NavMovers.FixAndRebake):\n" + string.Join("\n", holes));
        }

        [Test]
        public void Fix_TakesAMoverOutOfTheBake_ASmallOneSteers_ABigOneCarves()
        {
            var root = new GameObject("NavMoverTestRoot");
            try
            {
                GameObject chair = Body(root, "Chair", new Vector3(0.5f, 0.9f, 0.5f));
                GameObject table = Body(root, "Table", new Vector3(1.2f, 0.75f, 1.2f));
                int mask = LayerMask.GetMask("Default");
                Assert.IsTrue(NavMovers.Moves(chair) && NavMovers.Small(chair) && !NavMovers.Small(table));
                Assert.IsNotEmpty(NavMovers.FaultsOf(chair, mask), "a new body is in the bake");
                Assert.AreEqual(2, NavMovers.Fix(root));
                Assert.IsEmpty(NavMovers.FaultsOf(chair, mask));
                Assert.IsEmpty(NavMovers.FaultsOf(table, mask));
                Assert.IsTrue(chair.GetComponent<NavMeshModifier>().ignoreFromBuild && table.GetComponent<NavMeshModifier>().ignoreFromBuild, "out of the bake");
                Assert.IsFalse(chair.GetComponent<NavMeshObstacle>().carving, "the chair steers");
                Assert.IsTrue(table.GetComponent<NavMeshObstacle>().carving, "the table carves");
                Assert.That(table.GetComponent<NavMeshObstacle>().size.x, Is.EqualTo(1f).Within(0.01f), "the obstacle is the size of the box (local)");
                Assert.AreEqual(0, NavMovers.Fix(root), "a second pass changes nothing");
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static GameObject Body(GameObject root, string name, Vector3 size)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(root.transform, false);
            g.transform.localScale = size;
            g.AddComponent<Rigidbody>();
            return g;
        }
    }
}
