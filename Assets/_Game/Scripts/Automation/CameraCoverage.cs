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
                        // A raised floor over the room's floor (round 303: the growth of B1): the point stands on top of it.
                        p = GlorifiedBody.Rooms.RaisedFloor.Lift(p, roomLayers);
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

        /// <summary>The far part of the frame rule (round 300, step 4): a standing face nearer than this counts when the ray grazes it.</summary>
        public static float FarNear = 4f;
        /// <summary>The far part: a ray grazes a standing face when |cos| of the angle between the ray and the face's normal is under this (60 degrees off the normal).</summary>
        public static float FarGrazing = 0.5f;
        /// <summary>The far part: a standing face that stands free in the room (a column, a rack, a stall wall, a sheet) counts at any angle nearer than this.</summary>
        public static float FreeNear = 5f;
        /// <summary>The far part: any standing face nearer than this counts, at any angle (a wall that fills the frame from 2 to 3 m).</summary>
        public static float StandNear = 2.5f;

        /// <summary>The layer of the sight proxies (MakeSightProxies): no other thing uses it.</summary>
        public const int ProxyLayer = 30;
        private static GameObject proxies;
        private static readonly List<Mesh> parts = new List<Mesh>();
        /// <summary>The drawn renderer of each sight proxy (for the audit: Act1Audit.FrameHits names what a ray hit).</summary>
        public static readonly Dictionary<Collider, Renderer> ProxySource = new Dictionary<Collider, Renderer>();

        /// <summary>
        /// The sight proxies (round 300, step 4): a mesh collider on ProxyLayer for each drawn mesh of a room, so the frame rule meets what
        /// the eye sees: the plastic sheets of U1 and G14 (no solid collider), the roof ribs of W14 and the other props with no collider,
        /// glass. They are never saved (HideFlags.DontSave); DropSightProxies removes them. A renderer of a static batch (play) gets its own
        /// part of the combined mesh, in world space. Returns the number of proxies.
        /// </summary>
        public static int MakeSightProxies()
        {
            DropSightProxies();
            proxies = new GameObject("[SightProxies]") { hideFlags = HideFlags.DontSave };
            var combined = new Dictionary<Mesh, Vector3[]>();
            int n = 0;
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy || r.GetComponentInParent<GlorifiedBody.Rooms.Room>() == null) continue;
                // Round 300, step 5: the eye sees through glass (the H4 booth, the hold's glass box), and the mirror's double shows only
                // while she stands in its room (MirrorDouble: from W3 its copy of W4 stood in front of the lens and filled 77 % of Cam_W3_00).
                if (SeeThrough(r) || r.GetComponentInParent<GlorifiedBody.Rendering.MirrorDouble>(true) != null) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                Mesh mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) continue;
                var go = new GameObject(InProps(r.transform) ? PropProxy : "Proxy") { layer = ProxyLayer, hideFlags = HideFlags.DontSave };
                go.transform.SetParent(proxies.transform, false);
                if (r.isPartOfStaticBatch)
                {
                    // In play a static batch draws the renderer from a combined mesh in world space: its own submeshes of it.
                    if (!combined.TryGetValue(mesh, out Vector3[] verts)) combined[mesh] = verts = mesh.isReadable ? mesh.vertices : null;
                    mesh = verts != null ? Part(mesh, verts, r.subMeshStartIndex, r.sharedMaterials.Length) : null;
                    if (mesh == null) { Object.Destroy(go); continue; } // only in play: a static batch
                }
                else
                {
                    go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                    go.transform.localScale = r.transform.lossyScale;
                }
                MeshCollider mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                ProxySource[mc] = r;
                n++;
            }
            Physics.SyncTransforms();
            return n;
        }

        /// <summary>The submeshes first .. first + count - 1 of a combined mesh, as a mesh of their own (the same world-space vertices).</summary>
        private static Mesh Part(Mesh all, Vector3[] verts, int first, int count)
        {
            var map = new Dictionary<int, int>();
            var v = new List<Vector3>();
            var tris = new List<int>();
            for (int k = first; k < first + count && k < all.subMeshCount; k++)
                foreach (int i in all.GetTriangles(k))
                {
                    if (!map.TryGetValue(i, out int j)) { map[i] = j = v.Count; v.Add(verts[i]); }
                    tris.Add(j);
                }
            if (tris.Count == 0) return null;
            var m = new Mesh { name = "SightPart", hideFlags = HideFlags.DontSave, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(v);
            m.SetTriangles(tris, 0);
            parts.Add(m);
            return m;
        }

        public static void DropSightProxies()
        {
            foreach (Mesh m in parts) if (m != null) Object.Destroy(m);
            parts.Clear();
            ProxySource.Clear();
            seeThrough.Clear();
            if (proxies == null) return;
            if (Application.isPlaying) Object.Destroy(proxies); else Object.DestroyImmediate(proxies);
            proxies = null;
        }

        /// <summary>
        /// The frame rule's measure (sweep 2026-11-20; round 300, step 4): the share of a grid of 12 x 7 rays over the frame that a near
        /// thing fills. With the sight proxies (MakeSightProxies) the rays meet the drawn meshes too, from both sides. A ray counts when its first thing:
        /// - is nearer than near (2 m) and is not a floor (a wall face, the top of a wall, the side of a tall thing), or stands in
        ///   front of the near plane (RoomSight.NearClip);
        /// - or is a standing face nearer than StandNear (2.5 m), at any angle;
        /// - or is a standing face nearer than FarNear (4 m) that the ray grazes (FarGrazing: a side wall seen along its length);
        /// - or is a standing face nearer than FreeNear (5 m) that stands free in the room (room given: the room's floor goes on behind
        ///   it: a column, a rack, a stall wall), or that is a prop off the room's walls (a sheet, a planter).
        /// stopAt: the count stops when the share reaches it (a search that needs only "under the limit").
        /// </summary>
        public static float FrameFill(Vector3 camPos, Quaternion rotation, float fieldOfView, int solid, float near = WallNear, float floorY = float.NaN, GlorifiedBody.Rooms.Room room = null, float stopAt = 2f)
        {
            float tanV = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * Aspect;
            Vector3 forward = rotation * Vector3.forward;
            int mask = proxies != null ? solid | 1 << ProxyLayer : solid;
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = proxies != null;
            int hits = 0, total = 0;
            float reach = Mathf.Max(near, FarNear, room != null ? FreeNear : 0f);
            try
            {
                for (int i = 0; i < 12; i++)
                    for (int j = 0; j < 7; j++)
                    {
                        float u = (i + 0.5f) / 12f * 2f - 1f, v = (j + 0.5f) / 7f * 2f - 1f;
                        Vector3 dir = rotation * new Vector3(u * tanH, v * tanV, 1f).normalized;
                        total++;
                        if (!FirstSeen(camPos, dir, reach, mask, out RaycastHit hit)) continue;
                        bool count = false;
                        if (hit.distance < near)
                        {
                            float clipped = GlorifiedBody.Rooms.RoomSight.NearClip / Mathf.Max(0.05f, Vector3.Dot(dir, forward));
                            bool floor = hit.normal.y > 0.7f && (float.IsNaN(floorY) || Mathf.Abs(hit.point.y - floorY) < 0.3f);
                            count = hit.distance < clipped || !floor;
                        }
                        if (!count && Mathf.Abs(hit.normal.y) < 0.35f)
                            count = hit.distance < StandNear || (hit.distance < FarNear && Mathf.Abs(Vector3.Dot(dir, hit.normal)) < FarGrazing)
                                || (room != null && hit.distance < FreeNear && (FreeStanding(room, hit.point, dir) || (IsProp(hit.collider) && Inside(room, hit.point, 0.2f))));
                        if (count && ++hits >= stopAt * 84f) return (float)hits / 84f; // the caller needs no more
                    }
            }
            finally { Physics.queriesHitBackfaces = backfaces; }
            return (float)hits / total;
        }

        private const string PropProxy = "PropProxy";

        /// <summary>A see-through renderer (round 300, step 5): every material of it draws in the transparent queue (glass).</summary>
        public static bool SeeThrough(Renderer r)
        {
            if (r == null) return false;
            Material[] mats = r.sharedMaterials;
            if (mats.Length == 0) return false;
            foreach (Material m in mats) if (m == null || m.renderQueue <= 2500) return false;
            return true;
        }

        /// <summary>A collider the eye sees through: its own renderer, or its proxy's, is glass.</summary>
        private static bool SeeThrough(Collider c)
        {
            int id = c.GetInstanceID();
            if (!seeThrough.TryGetValue(id, out bool glass))
                seeThrough[id] = glass = ProxySource.TryGetValue(c, out Renderer src) ? SeeThrough(src) : SeeThrough(c.GetComponent<Renderer>());
            return glass;
        }

        private static readonly Dictionary<int, bool> seeThrough = new Dictionary<int, bool>();

        /// <summary>The first thing a ray meets that the eye does not see through (a glass pane lets the ray on).</summary>
        private static bool FirstSeen(Vector3 from, Vector3 dir, float reach, int mask, out RaycastHit hit)
        {
            float gone = 0f;
            for (int k = 0; k < 6; k++)
            {
                if (!Physics.Raycast(from, dir, out hit, reach - gone, mask, QueryTriggerInteraction.Ignore)) return false;
                if (!SeeThrough(hit.collider)) { hit.distance += gone; return true; }
                float step = hit.distance + 0.02f;
                from += dir * step;
                gone += step;
                if (gone >= reach) break;
            }
            hit = default;
            return false;
        }

        private static bool InProps(Transform t)
        {
            for (; t != null; t = t.parent) if (t.name == "[Props]") return true;
            return false;
        }

        /// <summary>The thing is a prop of a room (its collider, or its sight proxy).</summary>
        private static bool IsProp(Collider c) => c.gameObject.layer == ProxyLayer ? c.name == PropProxy : InProps(c.transform);

        /// <summary>The point is over the room's plan, at least margin in from its walls.</summary>
        private static bool Inside(GlorifiedBody.Rooms.Room room, Vector3 point, float margin)
        {
            Vector3 local = point - room.transform.position;
            return local.x > room.rect.x + margin && local.x < room.rect.z - margin && local.z > room.rect.y + margin && local.z < room.rect.w - margin;
        }

        /// <summary>A standing face stands free in the room when the room's floor goes on behind it (not the room's own outer wall).</summary>
        private static bool FreeStanding(GlorifiedBody.Rooms.Room room, Vector3 point, Vector3 dir)
        {
            Vector3 flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude < 1e-4f) return false;
            Vector3 behind = point + flat.normalized * 0.6f;
            Vector3 local = behind - room.transform.position;
            const float m = 0.25f;
            return local.x > room.rect.x + m && local.x < room.rect.z - m && local.z > room.rect.y + m && local.z < room.rect.w - m;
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
