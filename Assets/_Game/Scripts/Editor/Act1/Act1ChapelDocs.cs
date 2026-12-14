#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The two documents of the chapel G4 (round 616, Bruno, 2026-12-07: "form 1 and form 3"; the words in DEMO_PLAN §8 and
    /// game/lines/L45_chapel_intentions.md, L46_chapel_notice.md). L45, the book of intentions, lies open on a lectern (the stock
    /// host_stand, a courtroom lectern) beside the way in. L46, the chapel notice of the week, is pinned on the round wall on the
    /// other side of the way in, at eye height. Both are pickups, like every other log of act 1, and Act1Logs gives them their look
    /// (a reservation book, a pinned page), turned to the altar.
    /// The places: from the way in (the exit of G4), round the ring in steps, the first place where nothing stands (no collider in the
    /// lectern's foot or in the reader's space before it, no small renderer through the page or the lectern, and no doorway: the way in
    /// and the shortcut door SC3 from G16 stay clear), and no fixed camera in the lectern or behind it at its lens (LensFault, T84).
    /// In the build (Act1World, after Act1G7Poster) and on the saved scenes with no rebuild (safe to run again):
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1ChapelDocs.Patch. The stills: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1ChapelDocs.Stills.
    /// </summary>
    public static class Act1ChapelDocs
    {
        public const string RoomId = "G4";
        public const string Book = "L45_Book_Of_Intentions", Notice = "L46_Chapel_Notice", Lectern = "Chapel_Lectern";
        public const string Thing = "host_stand";
        /// <summary>The pickup boxes (m): a book that lies (its long side across the reader), a page that hangs.</summary>
        public static readonly Vector3 BookSize = new Vector3(0.30f, 0.04f, 0.22f), NoticeSize = new Vector3(0.21f, 0.30f, 0.02f);
        /// <summary>The middle of the notice over the floor (m).</summary>
        public const float NoticeHeight = 1.5f;
        /// <summary>Half the opening of the ring at the way in (degrees, Act1Rooms399), and the reader's space before the lectern (m).</summary>
        public const float Gap = 14f, ReaderSpace = 0.7f;
        /// <summary>The inner face of the round wall from the middle (m): the ring of Act1Rooms399 is at the radius less 7 cm.</summary>
        public static float WallRadius => DemoPublic.ChapelRadius - 0.07f;

        public static ItemDefinition L45() => DemoItems.Log("l45_book_of_intentions", "THE BOOK OF INTENTIONS",
            DemoPlan.Log("L45", "BOOK OF INTENTIONS\nWrite here whatever you would like this chapel to hold tonight. The Chaplain reads every page.")); // the fallback
        public static ItemDefinition L46() => DemoItems.Log("l46_chapel_notice", "THE CHAPEL NOTICE",
            DemoPlan.Log("L46", "WINWOOD READE MEMORIAL — THE CHAPEL\nThursday, December 31: the chapel is open all night.")); // the fallback

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Room room = Get();
                Debug.Log($"[Act1ChapelDocs] {scene.name}: {(room != null ? Build(room) : "no " + RoomId)}");
                if (room == null) continue;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        public static void World(GameObject world)
        {
            Room room = Get();
            Debug.Log("[Act1ChapelDocs] " + (room != null ? Build(room) : "no " + RoomId));
        }

        public static Room Get() => Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == RoomId);

        /// <summary>The middle of the chapel on the floor: the altar (Act1Rooms399 puts it on the middle), else the room's middle.</summary>
        public static Vector3 Middle(Room room)
        {
            Transform altar = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Altar");
            Vector3 c = altar != null ? altar.position : room.Centre;
            return new Vector3(c.x, room.BaseY, c.z);
        }

        /// <summary>From the middle to the way in, level.</summary>
        public static Vector3 WayIn(Room room, Vector3 c)
        {
            if (room.exits == null || room.exits.Length == 0) return Vector3.back;
            Room.Exit e = room.exits.FirstOrDefault(x => x.to == "G2");
            if (string.IsNullOrEmpty(e.to)) e = room.exits[0];
            return Level(room.transform.TransformPoint(e.mouth) - c);
        }

        public static Vector3 Level(Vector3 v) => new Vector3(v.x, 0f, v.z).normalized;

        /// <summary>
        /// The doorway that a thing of this half width (m) stands in or beside, seen from the middle in the way d: the way in, the
        /// shortcut door SC3 from G16 (round 598) or any other exit of the room, with 0.3 m to spare. Null when it is clear of them all.
        /// </summary>
        public static string Doorway(Room room, Vector3 c, Vector3 d, float half)
        {
            foreach (Room.Exit e in room.exits ?? new Room.Exit[0])
            {
                Vector3 to = Level(room.transform.TransformPoint(e.mouth) - c);
                float open = Mathf.Asin(Mathf.Clamp01((e.width * 0.5f + half + 0.3f) / WallRadius)) * Mathf.Rad2Deg;
                if (Vector3.Angle(d, to) < open) return "the doorway to " + e.to;
            }
            return null;
        }

        /// <summary>The angle (degrees, 0 to 180) between a point and the way in, seen from the middle.</summary>
        public static float FromWayIn(Room room, Vector3 p)
        {
            Vector3 c = Middle(room);
            return Vector3.Angle(WayIn(room, c), Level(p - c));
        }

        /// <summary>
        /// The notice first on the side +1, the lectern on the other side; with no place for the lectern, the sides change (T84,
        /// 2026-12-13: at -22 degrees the low lens of Cam_G4_shaft stands at the wall, and the pews take the rest of the ring).
        /// </summary>
        public static string Build(Room room)
        {
            string first = Build(room, 1f);
            if (!first.Contains("NO PLACE FOR THE LECTERN")) return first;
            string second = Build(room, -1f);
            if (!second.Contains("NO PLACE FOR THE LECTERN")) return "the notice on the side -1 (no place for the lectern with the notice on +1): " + second;
            // No place clear of the lenses: the old place search (a fault for Bruno to rule on, never a room with no documents).
            LensRule = false;
            try { return "LENS RULE NOT MET, no place clear of the lenses on either side; the place search with no lens rule: " + Build(room, 1f); }
            finally { LensRule = true; }
        }

        /// <summary>The place search keeps the lectern clear of the lenses (LensFault). Off only for the last try of Build.</summary>
        public static bool LensRule = true;

        private static string Build(Room room, float noticeFirst)
        {
            Transform props = room.transform.Find("[Props]");
            if (props == null) return "no [Props]";
            // The old ones go out of the search (off), and stay when no place is found (T84: a failed search left the chapel with no documents).
            List<GameObject> old = props.Cast<Transform>().Where(t => t.name == Book || t.name == Notice || t.name == Lectern).Select(t => t.gameObject).ToList();
            var wasOn = old.Where(g => g.activeSelf).ToList();
            foreach (GameObject g in old) g.SetActive(false);
            Physics.SyncTransforms();
            string Keep(string why)
            {
                foreach (GameObject g in wasOn) g.SetActive(true);
                Physics.SyncTransforms();
                return why + (old.Count > 0 ? $"; the {old.Count} old ones stay" : "");
            }
            Vector3 c = Middle(room), way = WayIn(room, c);
            Renderer[] small = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.enabled && Act1CheriPlaques.Small(r) && r.GetComponentInParent<ParticleSystem>() == null).ToArray();
            var log = new List<string> { $"middle {c:F2}, way in {way:F2}, the room's middle {room.Centre:F2}" };

            // The notice: on the wall, the nearest free place to the way in, on either side.
            float side = 0f, noticeStep = 0f;
            Vector3 noticeAt = Vector3.zero;
            for (float step = Gap + 4f; step <= 80f && side == 0f; step += 2f)
                foreach (float s in new[] { noticeFirst, -noticeFirst })
                {
                    Vector3 d = Quaternion.AngleAxis(s * step, Vector3.up) * way;
                    Vector3 at = c + d * (WallRadius - 0.03f) + Vector3.up * NoticeHeight;
                    if (Doorway(room, c, d, NoticeSize.x * 0.5f) != null) continue;
                    if (!Clear(at - d * 0.22f, new Vector3(0.15f, 0.2f, 0.2f), Quaternion.LookRotation(d), small, null)) continue;
                    side = s;
                    noticeStep = step;
                    noticeAt = at;
                    log.Add($"notice at {s * step:0}° from the way in");
                    break;
                }
            if (side == 0f) return Keep(string.Join("; ", log) + "; NO PLACE FOR THE NOTICE");

            // The lectern: on the other side of the way in, its foot against the wall, its reader's space clear.
            GameObject lectern = null;
            var no = new List<string>();
            // T84: 1 degree steps, the nearest free place to the way in on either side (the lectern's side from Gap + 4, the notice's side
            // 15 degrees past the notice), round the ring to the far side (the lens of Cam_G4_shaft is by the wall at -22 degrees, and
            // the pews take the ring from 26 to 120 degrees). The search puts the lectern L45 at 141 degrees by the far wall (round 736).
            for (float step = Gap + 4f; step <= 178f && lectern == null; step += 1f)
                foreach (float s in new[] { -side, side })
                {
                    if (lectern != null || (s == side && step < noticeStep + 15f)) continue;
                    Vector3 d = Quaternion.AngleAxis(s * step, Vector3.up) * way;
                    string door = Doorway(room, c, d, 0.4f);
                    if (door != null) { no.Add($"{s * step:0}° {door}"); continue; }
                    string why = "";
                    foreach (float gap in new[] { 0.05f, 0.15f, 0.25f, 0.35f })
                    {
                        lectern = Stand(props, c, d, gap, small, out why);
                        if (lectern == null) continue;
                        log.Add($"lectern at {s * step:0}° from the way in, {gap:0.00} m off the wall");
                        break;
                    }
                    if (lectern == null) no.Add($"{s * step:0}° {why}");
                }
            if (lectern == null) return Keep(string.Join("; ", log) + "; NO PLACE FOR THE LECTERN: " + string.Join(", ", no));
            foreach (GameObject g in old) Object.DestroyImmediate(g);

            Vector3 top = Top(lectern, out float slope);
            var fresh = new List<ItemPickup>();
            GameObject book = ItemAssets.Pickup(props.gameObject, Book, L45(), PrimitiveType.Cube, props.InverseTransformPoint(top + Vector3.up * 0.06f), BookSize, props.rotation);
            fresh.Add(book.GetComponent<ItemPickup>());
            GameObject notice = ItemAssets.Pickup(props.gameObject, Notice, L46(), PrimitiveType.Cube, props.InverseTransformPoint(noticeAt), NoticeSize, props.rotation);
            fresh.Add(notice.GetComponent<ItemPickup>());
            log.Add($"{Act1Logs.Build(new[] { room }, fresh)} dressed");
            log.Add($"the book at {book.transform.position:F2} (the top slopes {slope:0}°), the notice at {notice.transform.position:F2}");
            return string.Join("; ", log);
        }

        /// <summary>
        /// The lectern at the wall in the way d from the middle, its low edge to the middle (the reader stands there), with a collider.
        /// Null when anything stands in its place or in the reader's space.
        /// </summary>
        private static GameObject Stand(Transform props, Vector3 c, Vector3 d, float gap, Renderer[] small, out string why)
        {
            why = "";
            Vector3 foot = c + d * (WallRadius - 0.45f);
            GameObject m = Act1Details.Stock(props.gameObject, Thing, Lectern, foot, Quaternion.identity, 0f);
            if (m == null) { why = "no stock " + Thing; return null; }
            Bounds b = Act1Audit.Bounds(m);
            var solid = new GameObject("Solid");
            solid.transform.SetParent(m.transform, false);
            solid.transform.position = b.center;
            solid.transform.rotation = Quaternion.identity;
            Vector3 ls = m.transform.lossyScale;
            solid.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
            solid.AddComponent<BoxCollider>().size = b.size;
            // Turn it: the top rises away from the reader, so its uphill way points to the wall.
            Top(m, out _, out Vector3 uphill);
            Vector3 want = uphill.sqrMagnitude > 0.01f ? uphill : Vector3.forward;
            m.transform.RotateAround(foot, Vector3.up, Vector3.SignedAngle(want, d, Vector3.up));
            // Its back to the wall: the farthest point 5 cm inside the wall.
            float far = Points(m).Max(p => Vector3.Dot(p - c, d));
            m.transform.position += d * (WallRadius - gap - far);
            Physics.SyncTransforms();
            // The lectern's own box, turned with it (an axis box of a turned lectern reaches into the wall panels behind it).
            Vector3 half = b.extents - new Vector3(0.02f, 0.07f, 0.02f);
            Vector3 mid = solid.transform.position + Vector3.up * 0.05f;
            Quaternion turn = solid.transform.rotation;
            float front = Vector3.Dot(mid - c, d) - Mathf.Abs(Vector3.Dot(turn * Vector3.right, d)) * b.extents.x - Mathf.Abs(Vector3.Dot(turn * Vector3.forward, d)) * b.extents.z;
            Vector3 readerAt = c + d * (front - ReaderSpace * 0.5f) + Vector3.up * 0.95f;
            bool inPlace = Clear(mid, half, turn, small, m.transform, out string a);
            bool reader = inPlace && Clear(readerAt, new Vector3(0.3f, 0.8f, ReaderSpace * 0.5f), Quaternion.LookRotation(d), small, m.transform, out a);
            string lens = inPlace && reader && LensRule ? LensFault(m) : null;
            if (!inPlace || !reader || lens != null)
            {
                why = lens != null ? "lens: " + lens : (inPlace ? "reader: " : "place: ") + a;
                Object.DestroyImmediate(m);
                return null;
            }
            return m;
        }

        /// <summary>The share of a lens frustum that a thing may fill when it stands within LensNear of the lens (T84).</summary>
        public const float LensFill = 0.1f, LensNear = 2f, LensSpare = 0.1f;

        /// <summary>
        /// T84 (2026-12-13: Cam_G4_shaft stood inside the lectern): the reason a thing in this place is in the way of a fixed camera, or
        /// null. No lens within CameraCoverage.LensClearance (0.35 m) plus LensSpare of its colliders, and within LensNear (2 m) of the lens
        /// it fills at most LensFill of the frame (a grid of 12 x 7 rays: a ray counts when the first thing it hits is the thing).
        /// </summary>
        public static string LensFault(GameObject thing)
        {
            Physics.SyncTransforms();
            Collider[] own = thing.GetComponentsInChildren<Collider>().Where(x => x.enabled && !x.isTrigger).ToArray();
            if (own.Length == 0) return null;
            Bounds b = own[0].bounds;
            foreach (Collider x in own) b.Encapsulate(x.bounds);
            foreach (FixedCamera fc in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Vector3 lens = fc.transform.position;
                if (b.SqrDistance(lens) > LensNear * LensNear * 4f) continue;
                float near = own.Min(x => Vector3.Distance(x.ClosestPoint(lens), lens));
                if (near < GlorifiedBody.Automation.CameraCoverage.LensClearance + LensSpare) return $"{fc.name} {near:0.00} m from it";
                if (near > LensNear) continue;
                float tanV = Mathf.Tan(fc.fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * GlorifiedBody.Automation.CameraCoverage.Aspect;
                int hits = 0, total = 0;
                for (int i = 0; i < 12; i++)
                    for (int j = 0; j < 7; j++)
                    {
                        Vector3 dir = fc.transform.rotation * new Vector3(((i + 0.5f) / 12f * 2f - 1f) * tanH, ((j + 0.5f) / 7f * 2f - 1f) * tanV, 1f);
                        total++;
                        if (Physics.Raycast(lens, dir.normalized, out RaycastHit hit, LensNear + 1f, ~0, QueryTriggerInteraction.Ignore) && own.Contains(hit.collider)) hits++;
                    }
                if (hits > LensFill * total) return $"{fc.name} {near:0.00} m from it, it fills {(float)hits / total:P0} of the frame";
            }
            return null;
        }

        /// <summary>True when no collider (but the floor and triggers) and no small renderer is in the box.</summary>
        private static bool Clear(Vector3 centre, Vector3 half, Quaternion turn, Renderer[] small, Transform own) => Clear(centre, half, turn, small, own, out _);

        public static bool Clear(Vector3 centre, Vector3 half, Quaternion turn, Renderer[] small, Transform own, out string what)
        {
            what = "";
            foreach (Collider x in Physics.OverlapBox(centre, half, turn, ~0, QueryTriggerInteraction.Ignore))
            {
                if (own != null && x.transform.IsChildOf(own)) continue;
                if (x.bounds.max.y < centre.y - half.y + 0.02f) continue; // the floor, a step under it
                what = "collider " + x.name;
                return false;
            }
            var box = new Bounds(centre, Vector3.zero);
            foreach (Vector3 k in new[] { new Vector3(1, 1, 1), new Vector3(-1, 1, 1), new Vector3(1, -1, 1), new Vector3(1, 1, -1), new Vector3(-1, -1, 1), new Vector3(-1, 1, -1), new Vector3(1, -1, -1), new Vector3(-1, -1, -1) })
                box.Encapsulate(centre + turn * Vector3.Scale(half, k));
            Renderer hit = small.FirstOrDefault(r => r != null && (own == null || !r.transform.IsChildOf(own)) && r.bounds.Intersects(box));
            if (hit != null) what = "renderer " + hit.name;
            return hit == null;
        }

        private static IEnumerable<Vector3> Points(GameObject m) => m.GetComponentsInChildren<MeshFilter>()
            .Where(f => f.sharedMesh != null && f.GetComponent<Renderer>() != null && f.GetComponent<Renderer>().enabled)
            .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v)));

        public static Vector3 Top(GameObject m, out float slope) => Top(m, out slope, out _);

        /// <summary>The middle of the reading top (the points in its top 15 cm), how steep it is, and its uphill way (level).</summary>
        public static Vector3 Top(GameObject m, out float slope, out Vector3 uphill)
        {
            Vector3[] all = Points(m).ToArray();
            float max = all.Max(p => p.y);
            Vector3[] top = all.Where(p => p.y > max - 0.15f).ToArray();
            Vector3 mean = top.Aggregate(Vector3.zero, (a, p) => a + p) / top.Length;
            // A level line through the top points: y against x and z, by least squares.
            float sxx = 0f, szz = 0f, sxz = 0f, sxy = 0f, szy = 0f;
            foreach (Vector3 p in top)
            {
                Vector3 q = p - mean;
                sxx += q.x * q.x; szz += q.z * q.z; sxz += q.x * q.z; sxy += q.x * q.y; szy += q.z * q.y;
            }
            float det = sxx * szz - sxz * sxz;
            Vector2 g = Mathf.Abs(det) < 1e-9f ? Vector2.zero : new Vector2((sxy * szz - szy * sxz) / det, (szy * sxx - sxy * sxz) / det);
            slope = Mathf.Atan(g.magnitude) * Mathf.Rad2Deg;
            uphill = slope < 3f ? Vector3.zero : new Vector3(g.x, 0f, g.y).normalized;
            return mean;
        }

        public static string StillsFolder => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/act1_slice/g4_chapel_docs");

        /// <summary>Every fixed camera of G4 that has the book or the notice in view, and a close view of each. Nothing is saved.</summary>
        public static void Stills()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(StillsFolder);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            Physics.SyncTransforms();
            Room room = Get();
            if (room == null) { Debug.LogWarning("[Act1ChapelDocs] no G4"); return; }
            Vector3 c = Middle(room);
            int n = 0;
            foreach (string focus in new[] { Book, Notice })
            {
                Transform t = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == focus);
                if (t == null) { Debug.LogWarning("[Act1ChapelDocs] stills: no " + focus); continue; }
                Renderer[] rs = t.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                foreach (FixedCamera cam in room.GetComponentsInChildren<FixedCamera>(true))
                {
                    Vector3 to = b.center - cam.transform.position;
                    bool inView = Vector3.Angle(cam.transform.forward, to) < cam.fieldOfView * 0.6f;
                    bool clear = !Physics.Raycast(cam.transform.position, to.normalized, out RaycastHit hit, to.magnitude - 0.25f, ~0, QueryTriggerInteraction.Ignore);
                    Debug.Log($"[Act1ChapelDocs] {focus} {cam.name}: in view {inView}, clear {clear}{(clear ? "" : " (" + hit.collider.name + ")")}, {to.magnitude:0.0} m");
                    if (!inView) continue;
                    Act1ArtPuzzleLock.Shot(Path.Combine(StillsFolder, $"{focus}_game_{cam.name}.png"), cam.transform.position, cam.transform.rotation, cam.fieldOfView);
                    n++;
                }
                Vector3 face = Level(c - b.center);
                Vector3 eye = b.center + face * (focus == Book ? 1.0f : 0.8f) + Vector3.up * (focus == Book ? 0.55f : 0.05f);
                Act1ArtPuzzleLock.Shot(Path.Combine(StillsFolder, $"{focus}_close.png"), eye, Quaternion.LookRotation(b.center - eye), 50f);
                Vector3 wide = b.center + face * 2.6f + Vector3.up * 0.4f;
                Act1ArtPuzzleLock.Shot(Path.Combine(StillsFolder, $"{focus}_wide.png"), wide, Quaternion.LookRotation(b.center - wide), 55f);
                n += 2;
            }
            Debug.Log($"[Act1ChapelDocs] {n} stills in {StillsFolder}");
        }
    }
}
#endif
