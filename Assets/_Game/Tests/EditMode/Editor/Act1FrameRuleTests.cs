using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Automation;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// The frame rule of Act1.unity (round 300, Bruno: "Yes, all rooms"), on the saved scene. An edit mode test since round 300, step 4:
    /// the sight proxies (CameraCoverage.MakeSightProxies) need the meshes of the scene file, and in play a static batch hides them.
    /// </summary>
    public class Act1FrameRuleTests
    {
        /// <summary>
        /// For every camera of every room on both floors, no near wall, wall top or thing fills a large part of the frame
        /// (CameraCoverage.FrameFill, with the room and the sight proxies): a thing nearer than 2 m that is not the room's floor, or in front of
        /// the near plane; a standing face nearer than 2.5 m; a standing face nearer than 4 m that the ray grazes (a side wall seen along its length); a standing face nearer
        /// than 5 m that stands free in the room (a column, a rack, a stall wall) or is a prop off the walls (a plastic sheet, a planter).
        /// Under DemoRoom.FrameRuleLimit, 15 % of the frame (PROPOSED; 20 % let a wall at 2 to 3 m through); a small room (DemoRoom.IsSmall) 35 %, a
        /// foreground shot (DemoRoom.ForegroundShots) 60 % (round 300, step 5, PROPOSED). Glass and the mirror's double do not count. The brain's eye turns (CANON) and is skipped.
        /// </summary>
        [Test]
        public void TheFrameRule_NoNearWallOrThingFillsAnyFrame()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            int solid = 1 << LayerMask.NameToLayer("Default");
            var failures = new List<string>();
            int n = 0;
            float worst = 0f;
            int proxies = CameraCoverage.MakeSightProxies();
            try
            {
                foreach (FixedCamera cam in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(c => c.name))
                {
                    Room own = cam.GetComponentInParent<Room>(true);
                    if (own == null || cam.followPlayerYaw) continue;
                    n++;
                    float floorY = own.id == "S1" ? float.NaN : own.BaseY; // the stair: its ramp and landing are floor at any height
                    Transform t = cam.transform;
                    float fill = CameraCoverage.FrameFill(t.position, t.rotation, cam.fieldOfView, solid, CameraCoverage.WallNear, floorY, own);
                    worst = Mathf.Max(worst, fill);
                    float limit = GlorifiedBody.Editor.Demo.DemoRoom.LimitOf(own, cam.name);
                    if (limit > GlorifiedBody.Editor.Demo.DemoRoom.FrameRuleLimit) Debug.Log($"[Act1FrameRuleTests] {cam.name} ({own.id}): fill {fill:P0}, the limit of {(limit == GlorifiedBody.Editor.Demo.DemoRoom.SmallRoomLimit ? "a small room" : "a foreground shot")} {limit:P0}");
                    if (fill >= limit) failures.Add($"{cam.name} ({own.id}): a near wall or thing fills {fill:P0} of the frame (limit {limit:P0})");
                }
            }
            finally { CameraCoverage.DropSightProxies(); }
            Debug.Log($"[Act1FrameRuleTests] the frame rule: {proxies} sight proxies, {n} cameras, the worst fill {worst:P0}, {failures.Count} fail");
            Assert.Greater(proxies, 1000, "the sight proxies of the scene's meshes");
            Assert.Greater(n, 200, "the cameras of the whole level");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }
    }
}
