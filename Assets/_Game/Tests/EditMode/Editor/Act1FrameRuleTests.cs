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
        /// The cameras Bruno kept as they are, by name, with the fill he accepted. Round 736: Cam_W3_00 "keep it": the W3 door face,
        /// Curtain_W3 and the drug cabinet fill 17 % of its frame (limit 15 %), and a turn made the frame worse (T84). Its own limit is
        /// 18 %, so a frame that gets worse than the accepted one still fails. No other camera is in this list.
        /// </summary>
        private static readonly Dictionary<string, float> Accepted = new Dictionary<string, float> { ["Cam_W3_00"] = 0.18f };

        /// <summary>
        /// For every camera of every room on both floors, no near wall, wall top or thing fills a large part of the frame
        /// (CameraCoverage.FrameFill, with the room and the sight proxies): a thing nearer than 2 m that is not the room's floor, or in front of
        /// the near plane; a standing face nearer than 2.5 m; a standing face nearer than 4 m that the ray grazes (a side wall seen along its length); a standing face nearer
        /// than 5 m that stands free in the room (a column, a rack, a stall wall) or is a prop off the walls (a plastic sheet, a planter).
        /// Under DemoRoom.FrameRuleLimit, 15 % of the frame (PROPOSED; 20 % let a wall at 2 to 3 m through); a small room (DemoRoom.IsSmall) 35 %, a
        /// foreground shot (DemoRoom.ForegroundShots) 60 % (round 300, step 5, PROPOSED). Glass and the mirror's double do not count. The brain's eye turns (CANON):
        /// each frame it turns to (to her feet at each floor point of its zones, FollowFrames) is under its own limit, 35 % (DemoRoom.EyeLimit, round 321, PROPOSED).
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
                    if (own == null) continue;
                    n++;
                    float floorY = own.id == "S1" ? float.NaN : own.BaseY; // the stair: its ramp and landing are floor at any height
                    Transform t = cam.transform;
                    float limit = GlorifiedBody.Editor.Demo.DemoRoom.LimitOf(own, cam.name);
                    if (Accepted.TryGetValue(cam.name, out float kept) && kept > limit)
                    {
                        Debug.Log($"[Act1FrameRuleTests] {cam.name} ({own.id}): kept by Bruno (round 736), the limit {kept:P0} in place of {limit:P0}");
                        limit = kept;
                    }
                    if (cam.followPlayerYaw)
                    {
                        // The brain's eye: every frame it turns to, the worst of them.
                        List<Quaternion> turns = FollowFrames(cam, own, solid);
                        float eyeWorst = 0f;
                        Quaternion at = t.rotation;
                        foreach (Quaternion q in turns)
                        {
                            float f = CameraCoverage.FrameFill(t.position, q, cam.fieldOfView, solid, CameraCoverage.WallNear, floorY, own);
                            if (f > eyeWorst) { eyeWorst = f; at = q; }
                        }
                        worst = Mathf.Max(worst, eyeWorst);
                        float turned = Quaternion.Angle(t.rotation, at);
                        Debug.Log($"[Act1FrameRuleTests] {cam.name} ({own.id}): it turns up to {cam.followMaxYaw:0} degrees, {turns.Count} frames, the worst fill {eyeWorst:P0} at {turned:0} degrees from its rest, the limit of the eye {limit:P0}");
                        if (eyeWorst >= limit) failures.Add($"{cam.name} ({own.id}): turned {turned:0} degrees, a near wall or thing fills {eyeWorst:P0} of the frame (limit {limit:P0})");
                        continue;
                    }
                    float fill = CameraCoverage.FrameFill(t.position, t.rotation, cam.fieldOfView, solid, CameraCoverage.WallNear, floorY, own);
                    worst = Mathf.Max(worst, fill);
                    if (limit > GlorifiedBody.Editor.Demo.DemoRoom.FrameRuleLimit) Debug.Log($"[Act1FrameRuleTests] {cam.name} ({own.id}): fill {fill:P0}, the limit of {(Accepted.ContainsKey(cam.name) ? "a camera kept by Bruno" : limit == GlorifiedBody.Editor.Demo.DemoRoom.SmallRoomLimit ? "a small room" : "a foreground shot")} {limit:P0}");
                    if (fill >= limit) failures.Add($"{cam.name} ({own.id}): a near wall or thing fills {fill:P0} of the frame (limit {limit:P0})");
                }
            }
            finally { CameraCoverage.DropSightProxies(); }
            Debug.Log($"[Act1FrameRuleTests] the frame rule: {proxies} sight proxies, {n} cameras, the worst fill {worst:P0}, {failures.Count} fail");
            Assert.Greater(proxies, 1000, "the sight proxies of the scene's meshes");
            Assert.Greater(n, 200, "the cameras of the whole level");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        /// <summary>
        /// The frames of a camera that turns to her (FixedCameraDirector: toward her feet, at most followMaxYaw degrees from its rest): its
        /// rest, and its turn to each floor point of its room (0.5 m grid, on a raised floor where there is one) whose zone gives it the shot.
        /// </summary>
        private static List<Quaternion> FollowFrames(FixedCamera cam, Room own, int solid)
        {
            var turns = new List<Quaternion> { cam.transform.rotation };
            CameraZone[] zones = Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None);
            Vector3 o = own.transform.position;
            for (float x = own.rect.x + 0.45f; x <= own.rect.z - 0.45f; x += 0.5f)
                for (float z = own.rect.y + 0.45f; z <= own.rect.w - 0.45f; z += 0.5f)
                {
                    Vector3 p = RaisedFloor.Lift(new Vector3(o.x + x, o.y, o.z + z), solid);
                    if (Physics.CheckBox(p + Vector3.up * 0.9f, new Vector3(CameraCoverage.PlayerRadius, 0.8f, CameraCoverage.PlayerRadius), Quaternion.identity, solid, QueryTriggerInteraction.Ignore)) continue;
                    CameraZone best = null;
                    foreach (CameraZone zone in zones)
                    {
                        if (zone.fixedCamera == null || !zone.Contains(p + Vector3.up)) continue;
                        if (best == null || zone.priority >= best.priority) best = zone;
                    }
                    if (best != null && best.fixedCamera == cam) turns.Add(CameraCoverage.TurnedTo(cam, p));
                }
            return turns;
        }
    }
}
