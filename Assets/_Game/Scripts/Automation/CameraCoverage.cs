using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rendering;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The camera coverage of a room (Bruno, 2026-10-22: "needs a new camera angle to cover this section"):
    /// for every floor point on a 0.5 m grid of every RoomFace floor, the camera its zone picks must frame the
    /// head and the hip with no occluder on the line of sight. A point under NearCamera metres of its camera is
    /// skipped: she fills the frame there, cut at the waist as in 1999. A point inside a planter, a column or a
    /// bed is skipped too. The tests of every room with fixed cameras call it.
    /// </summary>
    public static class CameraCoverage
    {
        public const float NearCamera = 3f;      // the look rooms (reference sets)
        public const float GameRoomNear = 1.2f;  // a game room: the player is never beside the lens
        public const float PlayerRadius = 0.3f;  // her CharacterController (MenuLoopSetup.EnsureLucy)
        public const float Aspect = 16f / 9f;

        public sealed class Report
        {
            public int Total;
            public readonly List<string> Uncovered = new List<string>();
            public float Share => Total > 0 ? (float)Uncovered.Count / Total : 0f;

            public override string ToString()
            {
                var sb = new StringBuilder();
                sb.Append($"{Uncovered.Count} of {Total} floor points out of their camera's frame:");
                foreach (string line in Uncovered.Take(25)) sb.Append("\n  ").Append(line);
                return sb.ToString();
            }
        }

        public static Report Check(FixedCameraDirector director) => Check(director, NearCamera, false);

        /// <summary>The check with the room's own near distance: a game room uses 1.2 m (Lucy beside the lens is out of frame).</summary>
        /// <param name="targetsOcclude">A game room: the enemies and the targets on the Enemy layer hide her too.</param>
        public static Report Check(FixedCameraDirector director, float nearCamera, bool targetsOcclude)
        {
            var report = new Report();
            int roomLayers = 1 << LayerMask.NameToLayer("Default");
            CameraZone[] zones = Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None);
            // The floors: the RoomFace floors of the look rooms; a room of the kit (boxes, 2026-10-26) has none, so its
            // box colliders named "...Floor" stand in. Each floor is a centre and a size on the ground.
            // A box floor carries its collider: a point stands on its top (the floors of the world scene lie at two
            // heights, the stair's ramp slopes, 2026-11-02).
            var floors = new List<(Vector3 centre, float width, float depth, BoxCollider box)>();
            foreach (RoomFace face in Object.FindObjectsByType<RoomFace>(FindObjectsSortMode.None).Where(f => f.name.EndsWith("Floor")))
                floors.Add((face.transform.position, face.width, face.height, null)); // a floor face: local x along world x, local y along world z
            // Both kinds: the greybox tutorial has box floors and the plain closet of the old builder (2026-11-06).
                foreach (BoxCollider box in Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(b => b.name.EndsWith("Floor") && !b.isTrigger))
                    floors.Add((new Vector3(box.bounds.center.x, box.bounds.max.y, box.bounds.center.z), box.bounds.size.x, box.bounds.size.z, box));
            foreach ((Vector3 c, float width, float depth, BoxCollider floorBox) in floors)
            {
                for (float dx = -width * 0.5f + 0.45f; dx <= width * 0.5f - 0.45f; dx += 0.5f)
                {
                    for (float dz = -depth * 0.5f + 0.45f; dz <= depth * 0.5f - 0.45f; dz += 0.5f)
                    {
                        // A face floor stands at its own height (round 295: the real level has floor faces on two floors; it was 0).
                        Vector3 p = new Vector3(c.x + dx, floorBox != null ? c.y : c.y - 0.002f, c.z + dz);
                        if (floorBox != null)
                        {
                            if (!floorBox.Raycast(new Ray(p + Vector3.up * 0.5f, Vector3.down), out RaycastHit top, 20f)) continue;
                            p.y = top.point.y;
                        }
                        // The camera zones are trigger boxes on the same layer: both queries ignore triggers.
                        int solid = targetsOcclude ? roomLayers | LayerMask.GetMask("Enemy") : roomLayers;
                        // A point she can stand on: her controller is 0.3 m wide each side (2026-11-16: a point 0.2 m from a G18
                        // column was in the check, and no camera of that aisle sees past the column; she cannot stand there).
                        // The room builders keep 0.2 m: their cameras frame a little more than this check asks.
                        if (Physics.CheckBox(p + Vector3.up * 0.9f, new Vector3(PlayerRadius, 0.8f, PlayerRadius), Quaternion.identity, solid, QueryTriggerInteraction.Ignore)) continue;
                        report.Total++;
                        FixedCamera cam = CameraFor(p, zones, director);
                        if (cam == null) { report.Uncovered.Add($"{p.x:0.0},{p.z:0.0} no camera"); continue; }
                        Vector3 camPos = cam.transform.position;
                        if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(camPos.x, camPos.z)) < nearCamera) continue;
                        Vector3 head = p + Vector3.up * 1.6f, hip = p + Vector3.up * 0.9f;
                        // A camera that turns to her (the brain's eye) turns to the point, inside its limit.
                        Quaternion look = cam.followPlayerYaw ? TurnedTo(cam, p) : cam.transform.rotation;
                        bool inFrame = InFrame(camPos, look, cam.fieldOfView, head, 0.05f) && InFrame(camPos, look, cam.fieldOfView, hip, 0f);
                        bool hidden = Physics.Linecast(camPos, head, solid, QueryTriggerInteraction.Ignore);
                        if (!inFrame || hidden) report.Uncovered.Add($"{p.x:0.0},{p.z:0.0} {cam.cameraName} {(inFrame ? "hidden" : "out of frame")}");
                    }
                }
            }
            return report;
        }

        /// <summary>A camera that follows her, turned toward her feet at a point as FixedCameraDirector turns it: the look at
        /// her, at most followMaxYaw degrees from the camera's own rotation.</summary>
        public static Quaternion TurnedTo(FixedCamera cam, Vector3 feet)
        {
            Vector3 to = feet - cam.transform.position;
            if (to.sqrMagnitude < 1e-4f) return cam.transform.rotation;
            return Quaternion.RotateTowards(cam.transform.rotation, Quaternion.LookRotation(to.normalized, Vector3.up), cam.followMaxYaw);
        }

        private static FixedCamera CameraFor(Vector3 p, CameraZone[] zones, FixedCameraDirector director)
        {
            CameraZone best = null;
            foreach (CameraZone zone in zones)
            {
                if (zone.fixedCamera == null || !zone.Contains(p + Vector3.up)) continue;
                if (best == null || zone.priority >= best.priority) best = zone;
            }
            return best != null ? best.fixedCamera : director != null ? director.DefaultCamera : null;
        }

        /// <summary>
        /// One floor point from one camera pose, the rule of Check: under the near distance it passes; else the head and
        /// the hip are in frame and nothing solid lies on the line to the head. A room builder scores its camera poses with it.
        /// </summary>
        public static bool Sees(Vector3 camPos, Quaternion rotation, float fieldOfView, Vector3 p, float nearCamera, int solid)
        {
            if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(camPos.x, camPos.z)) < nearCamera) return true;
            Vector3 head = p + Vector3.up * 1.6f, hip = p + Vector3.up * 0.9f;
            return InFrame(camPos, rotation, fieldOfView, head, 0.05f) && InFrame(camPos, rotation, fieldOfView, hip, 0f)
                && !Physics.Linecast(camPos, head, solid, QueryTriggerInteraction.Ignore);
        }

        private const float ExitWidthOnScreen = 0.06f; // of the frame's -1..1: a doorway seen edge on is no doorway
        private const float ExitStandOff = 0.7f;       // m in from the doorway: where she stands as she goes to it

        /// <summary>
        /// The exit rule (Bruno, 2026-11-05: "although i get good visuals on the room i also need to see the exits; in some
        /// rooms the doors/exits are in a blind spot"). From this pose the doorway is in frame from foot to head height and
        /// edge to edge, it does not show edge on, and nothing solid hides it. The camera stands on the room's side of it.
        /// </summary>
        public static bool SeesExit(Vector3 camPos, Quaternion rotation, float fieldOfView, Vector3 mouth, Vector3 outward, float width, int solid)
        {
            if (Vector3.Dot(camPos - mouth, outward) >= 0f) return false;
            Vector3 middle = mouth + Vector3.up * 1.2f;
            Vector3 side = new Vector3(outward.z, 0f, -outward.x) * (width * 0.5f - 0.1f);
            foreach (Vector3 p in new[] { middle + side, middle - side, mouth + Vector3.up * 0.3f, mouth + Vector3.up * 1.8f })
                if (!InFrame(camPos, rotation, fieldOfView, p, 0f)) return false;
            if (Mathf.Abs(ScreenX(camPos, rotation, fieldOfView, middle + side) - ScreenX(camPos, rotation, fieldOfView, middle - side)) < ExitWidthOnScreen) return false;
            return !Physics.Linecast(camPos, middle - outward * 0.3f, solid, QueryTriggerInteraction.Ignore); // short of the leaf of a shut door
        }

        /// <summary>Every exit of every room whose camera, the one for the floor in front of it, does not show it. Empty: the rule holds.</summary>
        public static List<string> ExitsOutOfView(FixedCameraDirector director)
        {
            var missing = new List<string>();
            int solid = 1 << LayerMask.NameToLayer("Default");
            CameraZone[] zones = Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None);
            foreach (GlorifiedBody.Rooms.Room room in GlorifiedBody.Rooms.Room.All)
                foreach (GlorifiedBody.Rooms.Room.Exit exit in room.exits)
                {
                    if (exit.noShot) continue;
                    Vector3 mouth = room.transform.position + exit.mouth;
                    FixedCamera cam = CameraFor(mouth - exit.outward * ExitStandOff, zones, director);
                    if (cam == null) { missing.Add($"{room.id} to {exit.to}: no camera"); continue; }
                    if (!SeesExit(cam.transform.position, cam.transform.rotation, cam.fieldOfView, mouth, exit.outward, exit.width, solid))
                        missing.Add($"{room.id} to {exit.to}: {cam.cameraName}");
                }
            return missing;
        }

        private static float ScreenX(Vector3 camPos, Quaternion rotation, float fieldOfView, Vector3 point)
        {
            Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(camPos, rotation, Vector3.one).inverse;
            Vector4 clip = Matrix4x4.Perspective(fieldOfView, Aspect, 0.1f, 100f) * view * new Vector4(point.x, point.y, point.z, 1f);
            return clip.w > 0.01f ? clip.x / clip.w : 0f;
        }

        /// <summary>A wall in front of the lens takes this much of the frame or more: the frame fails (sweep 2026-11-20, U1_11 and U1_12).</summary>
        public const float WallFillLimit = 0.3f;
        /// <summary>How near a wall face counts as filling the frame (the floor under a lens under the ceiling is 2.5 m to 3.5 m away).</summary>
        public const float WallNear = 2f;

        /// <summary>
        /// The share of the frame that a near wall fills (the camera rule "no prop or wall that fills a frame"): a grid of 12 x 7 rays over
        /// the frame; a ray counts when the first solid it hits is a standing face (a wall, the side of a tall thing) nearer than near.
        /// </summary>
        public static float WallFill(Vector3 camPos, Quaternion rotation, float fieldOfView, int solid, float near = WallNear, float grazing = 1f)
        {
            float tanV = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * Aspect;
            int hits = 0, total = 0;
            for (int i = 0; i < 12; i++)
                for (int j = 0; j < 7; j++)
                {
                    float u = (i + 0.5f) / 12f * 2f - 1f, v = (j + 0.5f) / 7f * 2f - 1f;
                    Vector3 dir = rotation * new Vector3(u * tanH, v * tanV, 1f).normalized;
                    total++;
                    if (Physics.Raycast(camPos, dir, out RaycastHit hit, near, solid, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.35f && Mathf.Abs(Vector3.Dot(dir, hit.normal)) < grazing) hits++;
                }
            return (float)hits / total;
        }

        /// <summary>
        /// The frame rule's measure (sweep 2026-11-20): the share of a grid of 12 x 7 rays whose first solid is near the lens (nearer
        /// than near) and is not a floor: a wall face, the top of a wall, the side of a tall thing. A solid in front of the near
        /// plane (RoomSight.NearClip) counts too, at any face: the camera cuts it away and shows what is behind it.
        /// </summary>
        public static float FrameFill(Vector3 camPos, Quaternion rotation, float fieldOfView, int solid, float near = WallNear, float floorY = float.NaN)
        {
            float tanV = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * Aspect;
            Vector3 forward = rotation * Vector3.forward;
            int hits = 0, total = 0;
            for (int i = 0; i < 12; i++)
                for (int j = 0; j < 7; j++)
                {
                    float u = (i + 0.5f) / 12f * 2f - 1f, v = (j + 0.5f) / 7f * 2f - 1f;
                    Vector3 dir = rotation * new Vector3(u * tanH, v * tanV, 1f).normalized;
                    total++;
                    if (!Physics.Raycast(camPos, dir, out RaycastHit hit, near, solid, QueryTriggerInteraction.Ignore)) continue;
                    float clipped = GlorifiedBody.Rooms.RoomSight.NearClip / Mathf.Max(0.05f, Vector3.Dot(dir, forward));
                    bool floor = hit.normal.y > 0.7f && (float.IsNaN(floorY) || Mathf.Abs(hit.point.y - floorY) < 0.3f);
                    if (hit.distance < clipped || !floor) hits++;
                }
            return (float)hits / total;
        }

        /// <summary>
        /// How near a solid may stand to a lens at least (round 300, step 1). A wall in front of the near clip plane of the game camera
        /// (RoomSight.NearClip, 0.1 m since round 302, 0.3 m before) is cut away and the room behind it shows (U1_11 and U1_12 stood 0.2 m
        /// from a wall). Both rules hold (round 302): the near plane and this clearance.
        /// </summary>
        public const float LensClearance = 0.35f;

        /// <summary>A ray of the near check must reach this far past the near plane before it hits a solid.</summary>
        public const float NearMargin = 0.05f;

        /// <summary>
        /// The rays of a 17 x 17 grid over the frame, its edges and corners too, that hit a solid in front of the near plane (plus
        /// NearMargin). A wide lens reaches past a sphere round the lens: at 84 degrees the corner of the near plane is about 2.1 near planes from it.
        /// Each such hit goes to hits, when it is given. Skip: a collider the caller does not count (a door leaf in its pocket).
        /// </summary>
        public static int NearCut(Vector3 camPos, Quaternion rotation, float fieldOfView, int solid, List<RaycastHit> hits = null, System.Func<Collider, bool> skip = null)
        {
            float tanV = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * Aspect;
            Vector3 forward = rotation * Vector3.forward;
            int cut = 0;
            for (int i = 0; i <= 16; i++)
                for (int j = 0; j <= 16; j++)
                {
                    Vector3 dir = rotation * new Vector3((i / 8f - 1f) * tanH, (j / 8f - 1f) * tanV, 1f).normalized;
                    float need = GlorifiedBody.Rooms.RoomSight.NearClip / Mathf.Max(0.05f, Vector3.Dot(dir, forward)) + NearMargin;
                    int n = Physics.RaycastNonAlloc(camPos, dir, nearHits, need, solid, QueryTriggerInteraction.Ignore);
                    bool any = false;
                    for (int k = 0; k < n; k++)
                    {
                        if (skip != null && skip(nearHits[k].collider)) continue;
                        if (!any) cut++;
                        any = true;
                        hits?.Add(nearHits[k]);
                    }
                }
            return cut;
        }

        private static readonly RaycastHit[] nearHits = new RaycastHit[16];

        /// <summary>The lens is clear (round 300, step 1): no solid within LensClearance of it, and no solid in front of its near plane.</summary>
        public static bool LensClear(Vector3 camPos, Quaternion rotation, float fieldOfView, int solid, System.Func<Collider, bool> skip = null)
        {
            foreach (Collider c in Physics.OverlapSphere(camPos, LensClearance, solid, QueryTriggerInteraction.Ignore))
                if (skip == null || !skip(c)) return false;
            return NearCut(camPos, rotation, fieldOfView, solid, null, skip) == 0;
        }

        public static bool InFrame(FixedCamera cam, Vector3 point, float margin) =>
            InFrame(cam.transform.position, cam.transform.rotation, cam.fieldOfView, point, margin);

        public static bool InFrame(Vector3 camPos, Quaternion rotation, float fieldOfView, Vector3 point, float margin)
        {
            Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(camPos, rotation, Vector3.one).inverse;
            Matrix4x4 projection = Matrix4x4.Perspective(fieldOfView, Aspect, 0.1f, 100f);
            Vector4 clip = projection * view * new Vector4(point.x, point.y, point.z, 1f);
            if (clip.w <= 0.01f) return false;
            float x = clip.x / clip.w, y = clip.y / clip.w;
            return Mathf.Abs(x) <= 1f - margin && Mathf.Abs(y) <= 1f - margin;
        }
    }
}
