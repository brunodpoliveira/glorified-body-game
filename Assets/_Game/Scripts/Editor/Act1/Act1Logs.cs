#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Editor.Props;
using GlorifiedBody.Interaction;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The final look of every pickup of act 1 (round 399: "placeholder logs should be replaced by the final ones indicated by the
    /// writer", "final proips for the logs, tape recorders etc should be added"). Each log shows its carrier of DEMO_PLAN section 8: a
    /// clipboard, a pinned page, a recorder, a reservation book, an email on a monitor. Each drug is a two-part capsule in its colour. The
    /// pickup object, its ItemPickup and its reach stay: its coloured box goes, its trigger keeps the size, and a child "Look" holds the
    /// model, on the surface under it or on the wall behind it (a ray against the meshes that show, not the colliders). A page shows the
    /// words of the log. A pickup is unlit, as the throwable crates (Bruno, 2026-12-04: "the interactable objects should have no lighting,
    /// just like the physics objects; that way they're always visible and clearly demarcated no matter what happens"; the rule of 2026-10-22
    /// again, after round 399 gave them a faint glow on lit materials). Call Build after the art, the words and the trap (Act1Art,
    /// Act1Words, Act1Trap), with the rooms at any place.
    /// </summary>
    public static class Act1Logs
    {
        internal const string PickupFolder = Act1Art.LitFolder + "/Pickups";

        private enum On { Auto, Flat, Wall, Keep }

        /// <summary>The pickups with a carrier of their own: the model and where it sits. All others: a page (flat, or pinned on the wall).</summary>
        private static readonly Dictionary<string, (string thing, On on)> Carriers = new Dictionary<string, (string, On)>
        {
            { "L2_Chart", ("clipboard", On.Flat) }, { "L9_Chart", ("clipboard", On.Flat) }, { "L17_Health_Note", ("clipboard", On.Wall) }, { "L18_Stock_Ledger", ("clipboard", On.Wall) },
            { "L23_Growth_Study", ("clipboard", On.Wall) }, { "L34_Key_Log", ("clipboard", On.Wall) }, { "L40_Temperature_Log", ("clipboard", On.Wall) },
            { "L3_Card", ("laminated_card", On.Wall) }, { "L30_Release_Card", ("laminated_card", On.Wall) }, { "L13_Standing_Order", ("laminated_card", On.Flat) },
            { "L5_Logbook", ("logbook", On.Flat) }, { "L31_Reservation_Book", ("reservation_book", On.Flat) },
            { "L16_Counsel_Note", ("folder", On.Flat) }, { "L22_Evaluation", ("folder", On.Flat) }, { "L43_Ons_Schedule", ("folder", On.Flat) },
            { Act1Round673.Register, ("folder", On.Flat) }, // round 673: the binder of the cold room register on the site desk of U1
            { "L19_Dictaphone", ("dictaphone", On.Flat) }, { "L20_Recorder", ("tape_recorder", On.Flat) }, { "L35_Recorder", ("tape_recorder", On.Flat) },
            { "L33_Chef_Note", ("paper_pinned", On.Wall) },
            { Act1ChapelDocs.Book, ("reservation_book", On.Flat) }, { Act1ChapelDocs.Notice, ("paper_pinned", On.Wall) },
            { "Office_Key", ("office_key", On.Flat) }, { "Sunglasses", ("sunglasses", On.Flat) }, { "Fuse", ("fuse", On.Keep) },
        };

        /// <summary>
        /// The pickups that face the room's middle exactly, not along the nearest axis: the round chapel G4 (round 616), where the
        /// lectern and the wall turn to the altar.
        /// </summary>
        private static readonly HashSet<string> Radial = new HashSet<string> { Act1ChapelDocs.Book, Act1ChapelDocs.Notice };

        private static Vector3 Level(Vector3 v) => new Vector3(v.x, 0f, v.z).normalized;

        private static List<MeshRenderer> shown;
        private static readonly Dictionary<Mesh, (Vector3[] v, int[] t)> meshes = new Dictionary<Mesh, (Vector3[], int[])>();

        /// <summary>A room as this pass needs it (a DemoRoom of the build, or a Room of a saved scene).</summary>
        private sealed class Place
        {
            public string Id;
            public GameObject Root, Props;
            public Vector3 Centre;
        }

        /// <summary>The look of every pickup of these rooms (at their place now). Returns how many were done.</summary>
        public static int Build(Dictionary<string, DemoRoom> rooms) => Build(rooms.Values.Where(r => r.Root != null).Select(r => new Place
        {
            Id = r.Spec.Id, Root = r.Root, Props = r.Props,
            Centre = r.Root.transform.position + new Vector3((r.Spec.X0 + r.Spec.X1) * 0.5f, 0f, (r.Spec.Z0 + r.Spec.Z1) * 0.5f),
        }).ToList());

        /// <summary>
        /// The look of these pickups only, in the rooms of the open scene (a saved scene or a build): the new SHORT capsules of
        /// Act1PlayFixes (round 553). The other pickups keep the look they have.
        /// </summary>
        public static int Build(IEnumerable<GlorifiedBody.Rooms.Room> rooms, ICollection<ItemPickup> only) => Build(rooms
            .Where(r => r != null && r.transform.Find("[Props]") != null)
            .Select(r => new Place { Id = r.id, Root = r.gameObject, Props = r.transform.Find("[Props]").gameObject, Centre = r.Centre }).ToList(), only);

        private static int Build(List<Place> rooms, ICollection<ItemPickup> only = null)
        {
            Directory.CreateDirectory(PickupFolder);
            meshes.Clear();
            shown = rooms.SelectMany(r => r.Root.GetComponentsInChildren<MeshRenderer>())
                .Where(m => m.enabled && m.GetComponent<TextMeshPro>() == null && m.GetComponentInParent<ItemPickup>() == null && m.GetComponent<MeshFilter>() != null).Distinct().ToList();
            int done = 0;
            var lost = new List<string>();
            foreach (Place r in rooms)
                foreach (ItemPickup p in r.Root.GetComponentsInChildren<ItemPickup>(true))
                {
                    if (p.item == null || p.transform.Find("Look") != null || (only != null && !only.Contains(p))) continue;
                    if (Dress(r, p, lost)) done++;
                }
            Debug.Log($"[Act1Logs] {done} pickups have their final look (round 399); no surface found for: {(lost.Count == 0 ? "none" : string.Join(", ", lost))}");
            meshes.Clear();
            shown = null;
            return done;
        }

        /// <summary>
        /// The check: the saved Act1 scene (never saved again), the pass, one shot of each pickup from 1 m on the reader's side to
        /// renders/game/act1_slice/r399/pickups. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Logs.Preview
        /// </summary>
        public static void Preview()
        {
            string outDir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/act1_slice/r399/pickups");
            Directory.CreateDirectory(outDir);
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Act1World.ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            var rooms = Object.FindObjectsByType<GlorifiedBody.Rooms.Room>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(r => r.transform.Find("[Props]") != null)
                .Select(r => new Place { Id = r.id, Root = r.gameObject, Props = r.transform.Find("[Props]").gameObject, Centre = r.Centre }).ToList();
            Build(rooms);
            Camera cam = new GameObject("Check_Camera").AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            Light lamp = new GameObject("Check_Lamp").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 4f;
            lamp.intensity = 1.2f;
            Light[] all = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l != lamp).ToArray();
            var on = all.Where(l => l.enabled).ToList();
            foreach (Place r in rooms)
                foreach (ItemPickup p in r.Root.GetComponentsInChildren<ItemPickup>(false))
                {
                    Vector3 at = p.transform.position, to = Vector3.ProjectOnPlane(r.Centre - at, Vector3.up);
                    Transform look = p.transform.Find("Look");
                    if (look == null) continue;
                    Renderer[] rs = look.GetComponentsInChildren<Renderer>();
                    if (rs.Length > 0) at = Bounds(look.gameObject).center;
                    bool low = at.y - r.Root.transform.position.y < 1.05f;
                    if (p.name == "L4_Whiteboard") { at += Vector3.up * 0.15f; }
                    cam.transform.position = at + to.normalized * (p.name == "L4_Whiteboard" ? 1.6f : 0.75f) + Vector3.up * (low ? 0.55f : 0.1f);
                    cam.transform.LookAt(at);
                    if (look.Find("Screen_Face") != null) { at = look.position; cam.transform.position = at - look.forward * 0.8f; }
                    Transform words = p.name == "L4_Whiteboard" ? r.Props.transform.Find("Look_L4_Words") : null;
                    if (words != null) { at = words.position; cam.transform.position = at - words.forward * 1.6f; }
                    cam.transform.LookAt(at);
                    lamp.transform.position = cam.transform.position + Vector3.up * 0.3f;
                    foreach (Light l in on) l.enabled = (l.transform.position - at).sqrMagnitude < 49f; // the lights near it only
                    GlorifiedBody.Automation.ShotRenderer.Render(cam, Path.Combine(outDir, $"{r.Id}_{p.name}.png"), 400, 300, useTargetTexture: true);
                }
        }

        private static bool Dress(Place r, ItemPickup p, List<string> lost)
        {
            if (p.transform.Find("Security_Card_Model") != null) return false; // Act1Unique put the card on it
            Vector3 size = Abs(p.transform.rotation * p.transform.lossyScale);
            bool drug = p.item.kind == ItemKind.Drug;
            if (drug) size.y = Mathf.Max(size.y, 0.1f);
            Vector3 at = p.transform.position;
            Renderer own = p.GetComponent<Renderer>();
            if (drug && own != null) at = new Vector3(own.bounds.center.x, own.bounds.min.y, own.bounds.center.z);
            Strip(p, drug ? new Vector3(0.24f, 0.14f, 0.14f) : size);
            Vector3 room = r.Centre;

            if (drug) return Capsule(r, p, at, lost);
            switch (p.name)
            {
                case "L24_Station_Email": case "L27_Reply_All": case "L42_Ons_Email": return Email(p, size, room, lost);
                case "L4_Whiteboard": return Board(r, p, size, room, lost);
                case "Duty_Key": return DutyKey(r, p, room, lost);
                case "L10_Parking_Ticket": return Ticket(p, size, room, lost);
                case "L32_Comment_Card": return CommentCard(r, p, room, lost);
                case "L38_Supplier_Notice": return Tray(r, p, room, lost);
            }
            Carriers.TryGetValue(p.name, out (string thing, On on) c);
            On on = c.thing == null ? On.Auto : c.on;
            if (on == On.Auto) on = size.y <= size.x && size.y <= size.z ? On.Flat : On.Wall;
            if (on == On.Keep)
            {
                GameObject kept = Add(p.transform, c.thing);
                if (kept == null) return false;
                if (size.z > size.x) kept.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                kept.transform.position = at - Vector3.up * (Bounds(kept).center.y - kept.transform.position.y);
                return true;
            }
            if (on == On.Flat)
            {
                (Vector3 point, Vector3 normal) = Seat(at, out bool found, p.name == "L2_Chart");
                if (!found) { lost.Add($"{r.Id} {p.name}"); point = at - Vector3.up * size.y * 0.5f; normal = Vector3.up; }
                string thing = c.thing ?? "paper_flat";
                GameObject look = Add(p.transform, thing);
                if (look == null) return false;
                p.transform.position = point + normal * 0.01f;
                Vector3 reader = Radial.Contains(p.name) ? Level(room - point) : Reader(point, room, size);
                Quaternion lie = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.LookRotation(reader) * (thing == "clipboard" ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity)
                    * Quaternion.Euler(0f, Turn(p.name), 0f);
                look.transform.SetPositionAndRotation(point + normal * 0.001f, lie);
                if (thing == "paper_flat")
                {
                    float k = Mathf.Min(1f, Mathf.Max(size.x, size.z) / 0.297f);
                    look.transform.localScale = new Vector3(k, 1f, k);
                    Page(look, p.item, new Vector3(0f, 0.0034f, 0f), Quaternion.LookRotation(Vector3.down, Vector3.back), new Vector2(0.175f, 0.25f));
                }
                return true;
            }
            // On the wall behind it.
            bool wall;
            Vector3 hit, face;
            if (p.name == "L33_Chef_Note") wall = Nearest(new Vector3(at.x, r.Root.transform.position.y + 1.55f, at.z), 2.6f, out hit, out face); // pinned over the pass, not flat on it
            else if (Radial.Contains(p.name))
            {
                Vector3 d = -Level(room - at); // to the wall, from the middle
                wall = Ray(at - d * 0.2f, d, 0.8f, out hit, out face, 0.5f);
                face = -d;
            }
            else wall = Behind(at, size, 0.6f, out hit, out face);
            if (!wall) { lost.Add($"{r.Id} {p.name}"); hit = at; face = Vector3.ProjectOnPlane(Axis(size), Vector3.up).normalized; if (Vector3.Dot(face, room - at) < 0f) face = -face; }
            string carrier = c.thing ?? "paper_pinned";
            GameObject w = Add(p.transform, carrier);
            if (w == null) return false;
            if (p.name == "L18_Stock_Ledger" && Vector3.Dot(face, room - hit) < 0f) face = -face; // in the cage: it shows to her
            p.transform.position = hit + face * 0.03f;
            float tilt = Turn(p.name) * 0.35f;
            if (carrier == "paper_pinned")
            {
                float k = Mathf.Clamp(Mathf.Max(size.x, size.y, size.z) / 0.297f, 0.4f, 1f);
                Quaternion q = Quaternion.LookRotation(face) * Quaternion.Euler(0f, 0f, tilt);
                w.transform.SetPositionAndRotation(hit + face * 0.002f - q * Vector3.up * 0.1485f * k, q);
                w.transform.localScale = Vector3.one * k;
                Page(w, p.item, PinnedWordsAt, Quaternion.LookRotation(Vector3.back, Vector3.up), PinnedWordsBox);
            }
            else
            {
                // A thing that lies (its face up): it stands against the wall. The clip of the board is at its +x, the top of a card at its -z.
                Quaternion q = carrier == "clipboard" ? Quaternion.LookRotation(Vector3.Cross(Vector3.up, face), face) : Quaternion.LookRotation(Vector3.down, face);
                w.transform.SetPositionAndRotation(hit + face * 0.003f, Quaternion.AngleAxis(tilt, face) * q);
                foreach (GameObject stale in r.Props.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Look_" + p.name.Split('_')[0] + "_Clipboard").Select(t => t.gameObject).ToList())
                    Object.DestroyImmediate(stale); // Act1Words lays one under L23
                if (carrier == "laminated_card") Page(w, p.item, new Vector3(0f, 0.0032f, 0f), Quaternion.LookRotation(Vector3.down, Vector3.back), new Vector2(0.15f, 0.215f));
            }
            return true;
        }

        // ── The special carriers ────────────────────────────────────

        private static bool Capsule(Place r, ItemPickup p, Vector3 foot, List<string> lost)
        {
            (Vector3 point, Vector3 normal) = Under(foot + Vector3.up * 0.05f, out bool found);
            if (!found) { lost.Add($"{r.Id} {p.name}"); point = foot; normal = Vector3.up; }
            GameObject look = Add(p.transform, "pill_capsule");
            if (look == null) return false;
            Material shell = PickupMaterial(BuiltProps.CapsuleMaterial(p.item.itemId, p.item.colour)); // unlit (2026-12-04)
            foreach (MeshRenderer m in look.GetComponentsInChildren<MeshRenderer>())
                m.sharedMaterials = m.sharedMaterials.Select(x => x != null && x.name.Contains("shell_a") ? shell : x).ToArray();
            look.transform.SetPositionAndRotation(point, Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Turn(p.name) * 6f, 0f));
            p.transform.position = point + normal * 0.05f;
            look.transform.position = point;
            return true;
        }

        /// <summary>An email: a lit page on the glass of the monitor.</summary>
        private static bool Email(ItemPickup p, Vector3 size, Vector3 room, List<string> lost)
        {
            // The nearest monitor model: its screen is its front (+z of its root).
            Vector3 hit = p.transform.position, face = size.x < size.z ? Vector3.right : Vector3.forward, up = Vector3.up;
            if (Vector3.Dot(face, room - hit) < 0f) face = -face;
            MeshRenderer monitor = shown.Where(m => m != null && m.enabled && m.GetComponent<MeshFilter>().sharedMesh != null && m.GetComponent<MeshFilter>().sharedMesh.name.Contains("monitor"))
                .OrderBy(m => (m.bounds.center - p.transform.position).sqrMagnitude).FirstOrDefault();
            if (monitor != null && (monitor.bounds.center - p.transform.position).magnitude < 1.2f)
            {
                Vector3 f = monitor.transform.forward;
                Vector3 c = monitor.bounds.center + monitor.transform.up * 0.05f;
                if (Ray(c + f * 0.5f, -f, 1f, out Vector3 glass, out Vector3 n, 0.5f)) { hit = glass; face = n; }
                else { hit = c + f * 0.03f; face = f; lost.Add(p.name + " (no glass)"); }
            }
            else lost.Add(p.name + " (no monitor)");
            GameObject look = Holder(p.transform);
            look.transform.SetPositionAndRotation(hit + face * 0.004f, Quaternion.LookRotation(-face)); // a quad and a text are read from their -z side
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Screen_Face";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(look.transform, false);
            q.transform.localScale = new Vector3(0.5f, 0.27f, 1f);
            MeshRenderer m = q.GetComponent<MeshRenderer>();
            m.sharedMaterial = Act1Art.Emissive("email_screen", new Color(0.1f, 0.19f, 0.34f), 0.55f);
            m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            TextMeshPro t = SignText.Make(look, "Words", WordsOf(p.item, 420), new Vector2(0.46f, 0.24f), SignText.Face.Arimo, new Color(0.86f, 0.92f, 1f), true, false, 0.014f);
            t.alignment = TextAlignmentOptions.TopLeft;
            Ink(t);
            t.transform.localPosition = new Vector3(0f, 0f, -0.003f);
            t.gameObject.isStatic = false;
            return true;
        }

        /// <summary>The whiteboard of W11: the words are on the board and stay there; the pickup is the read.</summary>
        private static bool Board(Place r, ItemPickup p, Vector3 size, Vector3 room, List<string> lost)
        {
            MeshRenderer board = Model("whiteboard", p.transform.position, 2.5f);
            Vector3 hit, face, up = Vector3.zero;
            if (board != null && Ray(board.bounds.center + Flat(board, room) * 0.5f, -Flat(board, room), 1f, out hit, out _, -1f)) face = Flat(board, room); // any face: the white sheet of the model shows from both sides
            else if (!Behind(p.transform.position, size, 0.6f, out hit, out face)) { lost.Add(p.name); return false; }
            else up = Vector3.up * 0.12f;
            var sign = new GameObject("Look_L4_Words");
            sign.transform.SetParent(r.Props.transform, false);
            sign.transform.SetPositionAndRotation(hit + face * 0.02f + up, Quaternion.LookRotation(-face)); // 2 cm: the board hangs a little turned
            Act1Round647.BoardText(sign, p.item); // round 647: the board's own words, the transfer time, the column CORES to the right
            Holder(p.transform); // no model of its own
            return true;
        }

        /// <summary>The nearest shown mesh whose name holds one of the words.</summary>
        private static MeshRenderer Model(string words, Vector3 at, float reach) => shown.Where(m => m != null && m.enabled && m.GetComponent<MeshFilter>().sharedMesh != null
                && words.Split('|').Any(w => m.GetComponent<MeshFilter>().sharedMesh.name.Contains(w) || m.transform.parent != null && m.transform.parent.name.Contains(w) || m.transform.root != null && m.name.Contains(w)))
            .OrderBy(m => (m.bounds.center - at).sqrMagnitude).FirstOrDefault(m => (m.bounds.center - at).magnitude < reach);

        /// <summary>The flat way of a thin thing on a wall (its thin side), toward the room.</summary>
        private static Vector3 Flat(MeshRenderer m, Vector3 room)
        {
            Vector3 axis = m.bounds.size.x < m.bounds.size.z ? Vector3.right : Vector3.forward;
            return Vector3.Dot(axis, room - m.bounds.center) < 0f ? -axis : axis;
        }

        /// <summary>The key board of the G19 office (T54) in place of its box, and the DUTY KEY on its hook (the two share an origin).</summary>
        private static bool DutyKey(Place r, ItemPickup p, Vector3 room, List<string> lost)
        {
            Transform box = r.Props.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Key_Board");
            Vector3 centre = p.transform.position, face = Vector3.forward;
            if (box != null)
            {
                centre = box.position;
                face = Vector3.ProjectOnPlane(room - centre, Vector3.up);
                face = Mathf.Abs(face.x) > Mathf.Abs(face.z) && box.lossyScale.x < box.lossyScale.z ? new Vector3(Mathf.Sign(face.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(face.z));
                foreach (Renderer x in box.GetComponentsInChildren<Renderer>(true)) x.enabled = false;
                shown.RemoveAll(m => m != null && !m.enabled);
            }
            Vector3 hit = Ray(centre + face * 0.3f, -face, 1f, out Vector3 point, out _, 0.4f) ? point : centre - face * 0.02f;
            Transform old = r.Props.transform.Find("Look_Key_Board");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject board = Spawn("key_board", r.Props.transform, "Look_Key_Board");
            GameObject key = Add(p.transform, "key_board", "duty_key");
            if (board == null || key == null) { lost.Add(p.name); return false; }
            Quaternion q = Quaternion.LookRotation(face);
            board.transform.SetPositionAndRotation(hit + face * 0.002f, q);
            p.transform.position = hit + q * new Vector3(-0.165f, -0.205f, 0.04f);
            key.transform.SetPositionAndRotation(hit + face * 0.002f, q);
            return true;
        }

        /// <summary>The parking ticket taped to the builders' door, the car key on its ring under it (L10).</summary>
        private static bool Ticket(ItemPickup p, Vector3 size, Vector3 room, List<string> lost)
        {
            if (!Behind(p.transform.position, size, 0.6f, out Vector3 hit, out Vector3 face)) { lost.Add(p.name); hit = p.transform.position; face = Vector3.Dot(Vector3.forward, room - hit) < 0f ? Vector3.back : Vector3.forward; }
            GameObject look = Holder(p.transform);
            p.transform.position = hit + face * 0.03f;
            GameObject card = AddTo(look.transform, "paper_pinned");
            Quaternion q = Quaternion.LookRotation(face) * Quaternion.Euler(0f, 0f, 4f);
            card.transform.localScale = new Vector3(0.45f, 0.55f, 1f);
            card.transform.SetPositionAndRotation(hit + face * 0.002f - q * Vector3.up * 0.0817f, q);
            Page(card, p.item, PinnedWordsAt, Quaternion.LookRotation(Vector3.back, Vector3.up), PinnedWordsBox);
            GameObject key = AddTo(look.transform, "car_key");
            // The key lies in its file (its face up, the blade at -x in Unity): it hangs, the blade down.
            key.transform.SetPositionAndRotation(hit + face * 0.006f - Vector3.up * 0.13f, Quaternion.LookRotation(Vector3.Cross(Vector3.up, face), face));
            return true;
        }

        private static bool CommentCard(Place r, ItemPickup p, Vector3 room, List<string> lost)
        {
            (Vector3 point, Vector3 normal) = Under(p.transform.position, out bool found);
            if (!found) { lost.Add(p.name); return false; }
            Vector3 reader = Reader(point, room, Vector3.one);
            GameObject box = Spawn("comment_box", r.Props.transform, "Look_Comment_Box");
            if (box != null)
            {
                // On the same top, 0.16 m behind the card (it does not hang over the edge when the top ends there: the ray says so).
                Vector3 spot = Under(point - reader * 0.17f + Vector3.up * 0.1f, out bool top).point;
                if (top && Mathf.Abs(spot.y - point.y) < 0.12f) box.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(reader));
                else Object.DestroyImmediate(box);
            }
            GameObject card = Add(p.transform, "paper_flat");
            p.transform.position = point + normal * 0.01f;
            card.transform.SetPositionAndRotation(point + normal * 0.001f, Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.LookRotation(reader) * Quaternion.Euler(0f, 12f, 0f));
            card.transform.localScale = new Vector3(0.48f, 1f, 0.48f);
            Page(card, p.item, new Vector3(0f, 0.0034f, 0f), Quaternion.LookRotation(Vector3.down, Vector3.back), new Vector2(0.175f, 0.25f));
            return true;
        }

        /// <summary>The supplier notice in the in-tray of G13: the tray in place of its box, the notice on its top tier.</summary>
        private static bool Tray(Place r, ItemPickup p, Vector3 room, List<string> lost)
        {
            foreach (Transform t in r.Props.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("In_Tray")).ToList())
                foreach (Renderer x in t.GetComponentsInChildren<Renderer>(true)) x.enabled = false;
            shown.RemoveAll(m => m == null || !m.enabled);
            (Vector3 point, Vector3 normal) = Under(p.transform.position + Vector3.up * 0.1f, out bool found);
            if (!found) { lost.Add(p.name); return false; }
            Vector3 reader = Reader(point, room, Vector3.one);
            GameObject tray = Spawn("in_tray", r.Props.transform, "Look_In_Tray");
            if (tray == null) return false;
            tray.transform.SetPositionAndRotation(point, Quaternion.LookRotation(reader));
            GameObject look = Add(p.transform, "paper_flat");
            p.transform.position = point + Vector3.up * 0.11f;
            look.transform.SetPositionAndRotation(point + Vector3.up * 0.1015f, Quaternion.LookRotation(reader) * Quaternion.Euler(0f, 3f, 0f));
            Page(look, p.item, new Vector3(0f, 0.0034f, 0f), Quaternion.LookRotation(Vector3.down, Vector3.back), new Vector2(0.175f, 0.25f));
            return true;
        }

        // ── The parts ───────────────────────────────────────────────

        /// <summary>The coloured primitive goes; the object keeps a trigger box of the size, at scale 1 and no turn (the Look is its child).</summary>
        private static void Strip(ItemPickup p, Vector3 size)
        {
            MeshFilter mf = p.GetComponent<MeshFilter>();
            MeshRenderer mr = p.GetComponent<MeshRenderer>();
            if (mr != null) Object.DestroyImmediate(mr);
            if (mf != null) Object.DestroyImmediate(mf);
            foreach (Collider c in p.GetComponents<Collider>()) Object.DestroyImmediate(c);
            p.transform.rotation = Quaternion.identity;
            Vector3 parent = p.transform.parent != null ? p.transform.parent.lossyScale : Vector3.one;
            p.transform.localScale = new Vector3(1f / parent.x, 1f / parent.y, 1f / parent.z);
            BoxCollider box = p.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = Vector3.Max(size, Vector3.one * 0.05f);
        }

        private static GameObject Holder(Transform parent)
        {
            var look = new GameObject("Look");
            look.transform.SetParent(parent, false);
            return look;
        }

        private static GameObject Add(Transform pickup, string folder, string thing = null) => Glowing(Spawn(folder, pickup, "Look", thing));
        private static GameObject AddTo(Transform holder, string thing) => Glowing(Spawn(thing, holder, thing));

        private static GameObject Spawn(string folder, Transform parent, string name, string thing = null)
        {
            string path = $"{Act1Art.PropsFolder}/{folder}/PF_Shared_{thing ?? folder}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("[Act1Logs] no prop " + path); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            return go;
        }

        /// <summary>The materials of a pickup's model, as unlit copies (Bruno, 2026-12-04): the prop's own materials stay.</summary>
        private static GameObject Glowing(GameObject go)
        {
            if (go == null) return null;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterials = r.sharedMaterials.Select(PickupMaterial).ToArray();
            return go;
        }

        /// <summary>
        /// The unlit copy of a pickup's material (Bruno, 2026-12-04): its texture and its colour at full value, no light or shadow on it,
        /// as the interactables of round 618 (the crates are lit since then). A material already unlit, and a screen, stay. A copy made before (a lit "_pickup") turns unlit in place.
        /// </summary>
        internal static Material PickupMaterial(Material source)
        {
            if (source == null || source.shader == null || !source.HasProperty("_BaseColor")) return source;
            if (source.shader.name == ItemAssets.UnlitShaderName || source.name.ToLowerInvariant().Contains("screen")) return source;
            bool copy = source.name.EndsWith("_pickup") && AssetDatabase.GetAssetPath(source).StartsWith(PickupFolder);
            Material m = copy ? source : null;
            if (m == null)
            {
                string path = $"{PickupFolder}/{source.name}_pickup.mat";
                m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(source); AssetDatabase.CreateAsset(m, path); }
                else { m.shader = source.shader; m.CopyPropertiesFromMaterial(source); }
                m.name = source.name + "_pickup";
            }
            Texture map = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            Vector2 tiling = m.HasProperty("_BaseMap") ? m.GetTextureScale("_BaseMap") : Vector2.one, offset = m.HasProperty("_BaseMap") ? m.GetTextureOffset("_BaseMap") : Vector2.zero;
            Color colour = m.GetColor("_BaseColor");
            bool clip = m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f;
            float cutoff = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f;
            m.shader = Shader.Find(ItemAssets.UnlitShaderName);
            m.SetTexture("_BaseMap", map);
            m.SetTextureScale("_BaseMap", tiling);
            m.SetTextureOffset("_BaseMap", offset);
            m.SetColor("_BaseColor", new Color(colour.r, colour.g, colour.b, 1f));
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_AlphaClip", clip ? 1f : 0f);
            m.SetFloat("_Cutoff", cutoff);
            if (clip) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_EMISSION");
            m.renderQueue = clip ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : (int)UnityEngine.Rendering.RenderQueue.Geometry;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The words of the log on a page: its name, then its first lines (dark ink, the room light on them).</summary>
        /// <summary>
        /// The words on a pinned page (the paper is 0.21 x 0.297 m, its foot at the look's origin): 1.75 cm side margins, 3.2 cm at the top
        /// under the pin, 1.5 cm at the foot (round 553: the box ended 6.5 cm over the foot and the text stopped at 360 characters, so the
        /// L26 email showed on the top 40 % of the page).
        /// </summary>
        public static readonly Vector3 PinnedWordsAt = new Vector3(0f, 0.14f, 0.0052f);
        public static readonly Vector2 PinnedWordsBox = new Vector2(0.175f, 0.25f);
        /// <summary>The most characters of a log on its page (the whole of every log of §8 fits); the size shrinks to fit (SignText.Fit).</summary>
        public const int PageMostChars = 1600;

        private static void Page(GameObject page, ItemDefinition item, Vector3 at, Quaternion turn, Vector2 box)
        {
            string words = WordsOf(item, PageMostChars);
            if (words.Length == 0) return;
            TextMeshPro t = SignText.Make(page, "Words", words, box, SignText.Face.Arimo, new Color(0.07f, 0.07f, 0.1f), true, false, 0.0125f); // unlit: the lit text shows a teal fringe at this size, and dark ink needs no light
            t.alignment = TextAlignmentOptions.TopLeft;
            t.overflowMode = TextOverflowModes.Ellipsis; // a log too long for the page at the smallest size ends with "...": the reader shows it all
            Ink(t);
            t.transform.localPosition = at;
            t.transform.localRotation = turn;
            t.gameObject.isStatic = false;
        }

        /// <summary>
        /// The text material without the outline layers: the TMP default has a cyan first outline (_OutlineColor1 0, 1, 1) that shows as a
        /// teal fringe on small text, also at width 0.
        /// </summary>
        /// <summary>The ink of a log's words (the board of W11, Act1Round647).</summary>
        internal static void InkText(TextMeshPro t) => Ink(t);

        private static void Ink(TextMeshPro t)
        {
            Material source = SignText.TextMaterial(SignText.Face.Arimo, true);
            string path = $"{PickupFolder}/M_Pickup_text.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(source); AssetDatabase.CreateAsset(m, path); }
            else { m.shader = source.shader; m.CopyPropertiesFromMaterial(source); }
            m.name = "M_Pickup_text";
            foreach (string c in new[] { "_OutlineColor", "_OutlineColor1", "_OutlineColor2", "_OutlineColor3", "_UnderlayColor" }) if (m.HasProperty(c)) m.SetColor(c, Color.clear);
            EditorUtility.SetDirty(m);
            t.fontSharedMaterial = m;
            t.ForceMeshUpdate(true, true);
        }

        /// <summary>The page of one paper log to its item's words (the page rule of round 553). Returns the pages it set (0 for no page).</summary>
        public static int RefreshPage(ItemPickup p)
        {
            if (p == null || p.item == null || p.item.kind != ItemKind.Log) return 0;
            int n = 0;
            foreach (TextMeshPro t in p.GetComponentsInChildren<TextMeshPro>(true))
            {
                if (t.name != "Words" || t.fontSharedMaterial == null || t.fontSharedMaterial.name != "M_Pickup_text") continue;
                RectTransform rt = t.rectTransform;
                if (Mathf.Abs(rt.sizeDelta.y - 0.2f) < 0.001f && Mathf.Abs(t.transform.localPosition.y - 0.165f) < 0.001f)
                {
                    rt.sizeDelta = PinnedWordsBox;
                    t.transform.localPosition = PinnedWordsAt;
                }
                int before = t.text.Length;
                t.text = WordsOf(p.item, PageMostChars);
                t.overflowMode = TextOverflowModes.Overflow;
                SignText.Fit(t, 0.0125f);
                t.overflowMode = TextOverflowModes.Ellipsis;
                t.ForceMeshUpdate(true, true);
                EditorUtility.SetDirty(t);
                n++;
                Debug.Log($"[Act1Logs] {p.gameObject.scene.name}/{p.name}: {before} -> {t.text.Length} characters, size {t.fontSize:0.000}{(t.isTextTruncated ? ", cut with ..." : "")}");
            }
            return n;
        }

        /// <summary>
        /// The pages of the paper logs in the saved scenes (Act1 and the ward slice) to the page rule of round 553: the whole log, the
        /// pinned box to the foot of the paper, the size fitted again, "..." at the end only when the smallest size does not hold it.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Logs.RefreshPages
        /// </summary>
        public static void RefreshPages()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                int n = 0;
                foreach (ItemPickup p in Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    n += RefreshPage(p);
                }
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"[Act1Logs] {scene.name}: {n} pages refreshed (round 553)");
            }
        }

        private static string WordsOf(ItemDefinition item, int most)
        {
            var sb = new StringBuilder(item.displayName ?? "");
            string body = (item.logText ?? "").Trim();
            if (body.StartsWith(sb.ToString())) sb.Clear();
            if (sb.Length > 0 && body.Length > 0) sb.Append("\n\n");
            sb.Append(body);
            return sb.Length <= most ? sb.ToString() : sb.ToString(0, most).TrimEnd() + "…";
        }

        // ── Where it sits ───────────────────────────────────────────

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        private static Vector3 Axis(Vector3 size) => size.x < size.z ? Vector3.right : Vector3.forward;

        /// <summary>A few degrees, the same at each build (from the name).</summary>
        private static float Turn(string name)
        {
            int h = 17;
            foreach (char c in name) h = h * 31 + c;
            return (Mathf.Abs(h) % 1000) / 1000f * 14f - 7f;
        }

        /// <summary>Where the reader stands: along the long side of the old box, on the room's side.</summary>
        private static Vector3 Reader(Vector3 point, Vector3 room, Vector3 size)
        {
            Vector3 to = room - point;
            bool alongX = Mathf.Abs(size.x - size.z) < 0.02f ? Mathf.Abs(to.x) > Mathf.Abs(to.z) : size.x > size.z;
            return alongX ? new Vector3(to.x < 0f ? -1f : 1f, 0f, 0f) : new Vector3(0f, 0f, to.z < 0f ? -1f : 1f);
        }

        /// <summary>The surface under a point (a top that faces up, from 0.15 m over it, to 1.8 m under).</summary>
        private static (Vector3 point, Vector3 normal) Under(Vector3 at, out bool found)
        {
            found = Ray(at + Vector3.up * 0.15f, Vector3.down, 1.95f, out Vector3 p, out Vector3 n, 0.6f);
            return (p, n);
        }

        /// <summary>The surface under a point; when that is more than 0.3 m lower (the true-size model is not where the greybox box was), the nearest top at its height within 0.8 m.</summary>
        private static (Vector3 point, Vector3 normal) Seat(Vector3 at, out bool found, bool bed = false)
        {
            (Vector3 point, Vector3 normal) = Under(at, out found);
            if (bed && !(found && at.y - point.y <= 0.3f))
            {
                // The chart at the foot of the bed (L2): on the bed, 0.25 m in from the end nearest to it.
                MeshRenderer b = Model("hospital_bed|mattress|Bed|bed", at, 3f);
                if (b != null)
                {
                    Vector3 c = b.bounds.center, q = b.bounds.ClosestPoint(at);
                    Vector3 spot = new Vector3(Mathf.MoveTowards(q.x, c.x, 0.3f), b.bounds.max.y + 0.05f, Mathf.MoveTowards(q.z, c.z, 0.3f));
                    (Vector3 top, Vector3 n) = Under(spot, out bool ok);
                    if (ok && top.y > point.y + 0.2f) { found = true; return (top, n); }
                }
            }
            if (found && at.y - point.y <= 0.3f || at.y < 0.35f && found) return (point, normal);
            float best = float.MaxValue;
            for (float x = -0.8f; x <= 0.81f; x += 0.1f)
                for (float z = -0.8f; z <= 0.81f; z += 0.1f)
                {
                    float off = new Vector2(x, z).magnitude;
                    if (off > 0.8f || off >= best) continue;
                    (Vector3 q, Vector3 n) = Under(at + new Vector3(x, 0.1f, z), out bool top);
                    if (!top || Mathf.Abs(q.y - at.y) > 0.3f) continue;
                    // Its whole page lies on the top: the four corners too.
                    bool whole = true;
                    foreach (Vector3 c in new[] { new Vector3(0.1f, 0f, 0.13f), new Vector3(-0.1f, 0f, 0.13f), new Vector3(0.1f, 0f, -0.13f), new Vector3(-0.1f, 0f, -0.13f) })
                        whole &= Mathf.Abs(Under(q + c, out bool ct).point.y - q.y) < 0.05f && ct;
                    if (!whole) continue;
                    best = off; point = q; normal = n; found = true;
                }
            return (point, normal);
        }

        /// <summary>The wall, board or thing behind a hanging item: along its thin side, the nearer of the two ways.</summary>
        private static bool Behind(Vector3 at, Vector3 size, float reach, out Vector3 point, out Vector3 face)
        {
            Vector3 axis = Axis(size);
            point = face = Vector3.zero;
            float best = float.MaxValue;
            foreach (Vector3 d in new[] { axis, -axis })
            {
                if (!Ray(at - d * 0.2f, d, reach + 0.2f, out Vector3 p, out Vector3 n, 0.5f)) continue;
                float off = Mathf.Abs(Vector3.Dot(p - at, d));
                if (off >= best) continue;
                best = off; point = p; face = -d;
            }
            return best < float.MaxValue;
        }

        /// <summary>The nearest wall round a point, in four ways.</summary>
        private static bool Nearest(Vector3 at, float reach, out Vector3 point, out Vector3 face)
        {
            point = face = Vector3.zero;
            float best = float.MaxValue;
            foreach (Vector3 d in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                if (!Ray(at, d, reach, out Vector3 p, out Vector3 n, 0.7f)) continue;
                float off = Vector3.Distance(at, p);
                if (off >= best) continue;
                best = off; point = p; face = -d;
            }
            return best < float.MaxValue;
        }

        /// <summary>The first triangle of a shown mesh on the ray, its face to the ray by at least the cosine.</summary>
        private static bool Ray(Vector3 origin, Vector3 dir, float length, out Vector3 point, out Vector3 normal, float facing)
        {
            point = normal = Vector3.zero;
            float best = length;
            bool any = false;
            var ray = new UnityEngine.Ray(origin, dir);
            foreach (MeshRenderer m in shown)
            {
                if (m == null || !m.enabled) continue;
                Bounds b = m.bounds;
                b.Expand(0.01f);
                if (!b.Contains(origin) && (!b.IntersectRay(ray, out float enter) || enter > best)) continue;
                MeshFilter mf = m.GetComponent<MeshFilter>();
                Mesh mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) continue;
                if (!meshes.TryGetValue(mesh, out (Vector3[] v, int[] t) data)) meshes[mesh] = data = (mesh.vertices, mesh.triangles);
                Matrix4x4 toLocal = m.transform.worldToLocalMatrix, toWorld = m.transform.localToWorldMatrix;
                bool mirrored = toWorld.determinant < 0f;
                Vector3 o = toLocal.MultiplyPoint3x4(origin), d = toLocal.MultiplyVector(dir); // not normalised: t stays in world metres
                for (int i = 0; i + 2 < data.t.Length; i += 3)
                {
                    Vector3 a = data.v[data.t[i]], e1 = data.v[data.t[i + 1]] - a, e2 = data.v[data.t[i + 2]] - a;
                    Vector3 p = Vector3.Cross(d, e2);
                    float det = Vector3.Dot(e1, p);
                    if (Mathf.Abs(det) < 1e-12f) continue;
                    float inv = 1f / det;
                    Vector3 s = o - a;
                    float u = Vector3.Dot(s, p) * inv;
                    if (u < 0f || u > 1f) continue;
                    Vector3 q = Vector3.Cross(s, e1);
                    float w = Vector3.Dot(d, q) * inv;
                    if (w < 0f || u + w > 1f) continue;
                    float t = Vector3.Dot(e2, q) * inv;
                    if (t < 0f || t >= best) continue;
                    Vector3 n = Vector3.Cross(e1, e2);
                    if (mirrored) n = -n;
                    n = toLocal.transpose.MultiplyVector(n).normalized;
                    if (Vector3.Dot(n, dir) > -facing) continue;
                    best = t; any = true;
                    point = origin + dir * t;
                    normal = n;
                }
            }
            return any;
        }

        private static Bounds Bounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds;
            foreach (Renderer x in rs) b.Encapsulate(x.bounds);
            return b;
        }
    }
}
#endif
