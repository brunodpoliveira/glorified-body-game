#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Chéri, the hospital cat, as Employee of the Month (Bruno, 2026-12-07: "add a plaque on the wall on g11 and g10: that chéri is
    /// employee of the month"): one walnut plaque with the cat's photo and two engraved brass plates in the staff cafeteria G10 and one in the
    /// break room G11. The art: T77 (renders/tests/T77_cheri_w2, the photo and the blank plaque on Nano Banana Pro, the words engraved in
    /// EB Garamond by production/tests/T77_cheri_w2/plaque.py). A readable sign, like the warning signs (ReadableSign): read in place, not taken, no line of hers.
    /// Each plaque hangs on the wall of the room's corkboard, beside it, at the corkboard's height: the first place along that wall
    /// with wall behind all four corners and no prop or collider in the way (Spot). So a later move of the corkboard or a new prop
    /// moves the plaque on the next run instead of hiding it.
    /// In the build (Act1World, after Act1W14Drawings) and on the saved scenes with no rebuild:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1CheriPlaques.Patch (safe to run again).
    /// The stills for Bruno (nothing saved): tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1CheriPlaques.Stills.
    /// </summary>
    public static class Act1CheriPlaques
    {
        public const string Name = "Plaque_Cheri";
        public const string TexturePath = "Assets/_Game/Art/Shared/Signs/Textures/T_Shared_sign_G10_cheri_plaque_BaseColor.png";
        public const string FaceMaterialPath = "Assets/_Game/Art/Shared/Signs/Materials/M_Sign_G10_cheri_plaque.mat";
        public const string BodyMaterialPath = "Assets/_Game/Art/Shared/Signs/Materials/M_Sign_G10_cheri_plaque_body.mat";
        public static readonly string[] Rooms = { "G10", "G11" };

        /// <summary>The name in the hint ("read the plaque").</summary>
        public const string Title = "the plaque";
        /// <summary>The row of DEMO_PLAN §7 that holds the words of the plaque (round 609).</summary>
        public const string PlaqueRow = "G10, the staff cafeteria, and G11";
        public const string PlaqueWords = "EMPLOYEE OF THE MONTH\nCHÉRI\nThe Winwood Reade Memorial";

        /// <summary>The words of the plaque: DEMO_PLAN §7, else the words of the texture.</summary>
        public static string Words() => GlorifiedBody.Editor.Demo.DemoPlan.Sign(PlaqueRow, PlaqueWords);

        /// <summary>The plaque (m): the texture is 768 x 1028, so 0.30 x 0.40; the walnut board is 2 cm deep.</summary>
        public static readonly Vector2 Size = new Vector2(0.30f, 0.40f);
        public const float Depth = 0.02f;
        /// <summary>The clear gap around the plaque in the place test (m).</summary>
        public const float Clear = 0.06f;
        /// <summary>How far into the room the place must be clear (m).</summary>
        public const float Front = 0.45f;

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Debug.Log($"[Act1CheriPlaques] {scene.name}: {BuildAll()}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        public static void World(GameObject world) => Debug.Log("[Act1CheriPlaques] " + BuildAll());

        public static string BuildAll()
        {
            Room[] all = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var log = new List<string>();
            foreach (string id in Rooms)
            {
                Room room = all.FirstOrDefault(r => r.id == id);
                log.Add(room == null ? $"no {id}" : $"{id}: {Build(room)}");
            }
            log.Add("W2 letter: " + W2Words(all));
            return string.Join("; ", log);
        }

        /// <summary>The words of the W2 letter, as DEMO_PLAN §7 gives them (round 609: the Winwood Reade quote; the texture of T77).</summary>
        public const string W2Row = "W2, W5, the ward corridors";

        /// <summary>
        /// The W2 letter (Sign_Pain) is an own-texture sign: its words are in the picture, and SignWords and the reader (ReadableSign) keep
        /// a copy. Round 609 changed the picture, so the copies take the words of §7 again. Returns the signs changed.
        /// </summary>
        public static string W2Words(IEnumerable<Room> rooms)
        {
            string words = GlorifiedBody.Editor.Demo.DemoPlan.Sign(W2Row, "");
            if (string.IsNullOrEmpty(words)) return "no row in DEMO_PLAN §7";
            int n = 0;
            foreach (Room room in rooms)
                foreach (SignWords s in room.GetComponentsInChildren<SignWords>(true).Where(s => s.name == "Sign_Pain"))
                {
                    s.words = words;
                    EditorUtility.SetDirty(s);
                    if (s.TryGetComponent(out ReadableSign read)) { read.words = words; EditorUtility.SetDirty(read); }
                    n++;
                }
            return $"{n} signs";
        }

        public static string Build(Room room)
        {
            Transform props = room.transform.Find("[Props]");
            if (props == null) return "no [Props]";
            foreach (Transform old in props.Cast<Transform>().Where(t => t.name == Name).ToList()) Object.DestroyImmediate(old.gameObject);
            Physics.SyncTransforms();
            if (!Spot(room, props, out Vector3 centre, out Vector3 normal, out string why)) { Debug.LogWarning($"[Act1CheriPlaques] {room.id}: {why}"); return why; }

            var plaque = new GameObject(Name);
            plaque.transform.SetParent(props, false);
            plaque.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(-normal, Vector3.up)); // +z into the wall, the face looks into the room
            plaque.isStatic = true;

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(plaque.transform, false);
            body.transform.localPosition = new Vector3(0f, 0f, -Depth * 0.5f);
            body.transform.localScale = new Vector3(Size.x, Size.y, Depth);
            body.GetComponent<Renderer>().sharedMaterial = BodyMaterial();

            var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name = "Face";
            Object.DestroyImmediate(face.GetComponent<Collider>());
            face.transform.SetParent(plaque.transform, false);
            face.transform.localPosition = new Vector3(0f, 0f, -Depth - 0.001f);
            face.transform.localScale = new Vector3(Size.x, Size.y, 1f); // a Quad faces -z: here, into the room
            face.GetComponent<Renderer>().sharedMaterial = FaceMaterial();
            face.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (Transform t in plaque.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;

            // Read in place, never taken, like the warning signs (Bruno, 2026-12-07: "make the plaques interactables but not collectables like
            // the warning signs"): Interact shows the closeup of the face, then the words, and nothing goes into the inventory.
            var point = new GameObject("Read_Point").transform;
            point.SetParent(plaque.transform, false);
            point.localPosition = new Vector3(0f, 0f, -Depth - 0.05f);
            ReadableSign read = plaque.AddComponent<ReadableSign>();
            read.title = Title;
            read.words = Words();
            read.page = face.transform;
            read.range = 1.6f;
            read.needsSight = true;
            read.point = point;
            EditorUtility.SetDirty(read);

            Act1Art.Changes.Add($"{room.id}\t{Name}\tChéri, Employee of the Month: the walnut plaque with the cat's photo, by the corkboard (Bruno, 2026-12-07)");
            Vector3 local = room.transform.InverseTransformPoint(centre);
            return $"at {centre:F2} (room {local:F2}), facing {normal:F1}";
        }

        /// <summary>
        /// The place of the plaque: the corkboard's wall (the thin side of its bounds, the side away from the room's middle), at the height of
        /// its middle, then along the wall on both sides, nearest first. A place is good when the wall is behind all four corners (rays),
        /// no collider is in the box in front of the wall (Front deep), no other small renderer (a prop, a door frame) touches it, and it stays inside the room.
        /// </summary>
        public static bool Spot(Room room, Transform props, out Vector3 centre, out Vector3 normal, out string why)
        {
            centre = default; normal = default; why = "";
            Renderer[] cork = props.Cast<Transform>().Where(t => t.name.StartsWith("Corkboard"))
                .SelectMany(t => t.GetComponentsInChildren<Renderer>(true)).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
            if (cork.Length == 0) { why = "no corkboard"; return false; }
            Bounds cb = cork[0].bounds;
            foreach (Renderer r in cork) cb.Encapsulate(r.bounds);

            // The thin axis is the wall's normal; the wall is on the side of the bounds away from the room's middle.
            bool alongX = cb.size.x <= cb.size.z; // thin in x: the wall runs along z
            Vector3 mid = room.Centre;
            float sign = alongX ? Mathf.Sign(cb.center.x - mid.x) : Mathf.Sign(cb.center.z - mid.z);
            Vector3 outward = alongX ? new Vector3(sign, 0f, 0f) : new Vector3(0f, 0f, sign);
            normal = -outward;
            Vector3 tangent = alongX ? Vector3.forward : Vector3.right;
            float wallCoord = alongX ? (sign > 0 ? cb.max.x : cb.min.x) : (sign > 0 ? cb.max.z : cb.min.z);
            // The corkboard can stand off the wall: find the wall with a ray from the corkboard's middle outward.
            Vector3 probe = cb.center + normal * 0.3f;
            if (Physics.Raycast(probe, outward, out RaycastHit wallHit, 1.5f, ~0, QueryTriggerInteraction.Ignore) && !IsUnder(wallHit.collider.transform, props))
                wallCoord = alongX ? wallHit.point.x : wallHit.point.z;

            float halfCork = (alongX ? cb.size.z : cb.size.x) * 0.5f;
            float y = cb.center.y;
            // Every small renderer of the scene: the props, and also the door frames and trims, which are not under [Props] (the first G11
            // place covered a door jamb). The room shell (walls, floor, ceiling) is Shell or larger on one side, so it stays out.
            var others = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.enabled && !IsUnder(r.transform, props, Name) && Small(r)).ToArray();
            for (float step = 0f; step <= 3.0f; step += 0.1f)
                foreach (float side in new[] { 1f, -1f })
                {
                    float along = side * (halfCork + Size.x * 0.5f + 0.25f + step);
                    Vector3 onCork = new Vector3(alongX ? wallCoord : cb.center.x, y, alongX ? cb.center.z : wallCoord);
                    Vector3 c = onCork + tangent * along + normal * (Depth * 0.5f);
                    if (Good(room, props, others, c, normal, tangent, out string fault)) { centre = c - normal * (Depth * 0.5f); return true; }
                    why = fault;
                }
            why = "no free place on the corkboard's wall: " + why;
            return false;
        }

        private static bool Good(Room room, Transform props, Renderer[] others, Vector3 c, Vector3 normal, Vector3 tangent, out string fault)
        {
            fault = "";
            // Both side edges, half a metre into the room, keep 15 cm from the room's corners.
            foreach (float u in new[] { -1f, 1f })
                if (!room.Contains(c + tangent * (u * Size.x * 0.5f) + normal * 0.5f, -0.15f)) { fault = "outside the room"; return false; }
            Vector3 half = new Vector3(Size.x * 0.5f + Clear, Size.y * 0.5f + Clear, 0f);
            foreach (float u in new[] { -1f, 1f })
                foreach (float v in new[] { -1f, 1f })
                {
                    Vector3 corner = c + tangent * (u * Size.x * 0.5f) + Vector3.up * (v * Size.y * 0.5f) + normal * 0.1f;
                    if (!Physics.Raycast(corner, -normal, out RaycastHit hit, 0.25f, ~0, QueryTriggerInteraction.Ignore) || IsUnder(hit.collider.transform, props))
                    { fault = "no wall behind a corner"; return false; }
                }
            // The box in front of the wall, from 1 cm off it to Front into the room: nothing may stand in front of the plaque (a fridge
            // 15 cm off the wall hid the first G11 place).
            Vector3 boxCentre = c + normal * (0.01f + (Front - 0.01f) * 0.5f);
            Vector3 extents = tangent * half.x + Vector3.up * half.y + normal * ((Front - 0.01f) * 0.5f);
            Vector3 abs = new Vector3(Mathf.Abs(extents.x), Mathf.Abs(extents.y), Mathf.Abs(extents.z));
            Collider hitCol = Physics.OverlapBox(boxCentre, abs, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).FirstOrDefault();
            if (hitCol != null) { fault = "collider " + hitCol.name; return false; }
            var box = new Bounds(boxCentre, abs * 2f);
            Renderer hitR = others.FirstOrDefault(r => r.bounds.Intersects(box));
            if (hitR != null) { fault = "prop " + hitR.name; return false; }
            return true;
        }

        /// <summary>A renderer larger than this on any side is the room shell, not a thing on the wall (m).</summary>
        public const float Shell = 2.6f;

        public static bool Small(Renderer r) => r.bounds.size.x < Shell && r.bounds.size.y < Shell && r.bounds.size.z < Shell;

        private static bool IsUnder(Transform t, Transform parent, string named = null)
        {
            for (Transform p = t; p != null; p = p.parent)
            {
                if (named != null && p.name == named) return true;
                if (named == null && p == parent) return true;
            }
            return false;
        }

        private static Material FaceMaterial()
        {
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter ti && ti.userData != "cheri_plaque")
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.alphaSource = TextureImporterAlphaSource.None;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.anisoLevel = 4;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.userData = "cheri_plaque";
                ti.SaveAndReimport();
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(FaceMaterialPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, FaceMaterialPath); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.45f);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material BodyMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(BodyMaterialPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, BodyMaterialPath); }
            m.SetColor("_BaseColor", new Color(0.16f, 0.09f, 0.055f)); // the walnut of the board's edge
            m.SetFloat("_Smoothness", 0.4f);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ── The stills for Bruno ─────────────────────────────────────

        public static string Folder => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/tests/T77_cheri_w2/game");

        /// <summary>
        /// For each plaque: every fixed camera of its room that sees it (in the view and no collider between), and a close view; and the
        /// W2 letter (Sign_Pain) the same way. Nothing is saved. PNGs in Folder.
        /// </summary>
        public static void Stills()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(Folder);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            Physics.SyncTransforms();
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int n = 0;
            foreach ((string roomId, string focus, float close) in new[] { ("G10", Name, 1.1f), ("G11", Name, 1.1f), ("W2", "Sign_Pain", 2.4f) })
            {
                Room room = rooms.FirstOrDefault(r => r.id == roomId);
                Transform t = room != null ? room.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == focus) : null;
                if (t == null) { Debug.LogWarning($"[Act1CheriPlaques] stills: no {focus} in {roomId}"); continue; }
                Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                foreach (FixedCamera cam in room.GetComponentsInChildren<FixedCamera>(true))
                {
                    Vector3 to = b.center - cam.transform.position;
                    bool inView = Vector3.Angle(cam.transform.forward, to) < cam.fieldOfView * 0.6f;
                    bool clear = !Physics.Raycast(cam.transform.position, to.normalized, out RaycastHit hit, to.magnitude - 0.15f, ~0, QueryTriggerInteraction.Ignore);
                    Debug.Log($"[Act1CheriPlaques] {roomId} {cam.name}: in view {inView}, clear {clear}{(clear ? "" : " (" + hit.collider.name + ")")}, {to.magnitude:0.0} m");
                    if (!inView) continue;
                    Act1ArtPuzzleLock.Shot(Path.Combine(Folder, $"{roomId}_{focus}_game_{cam.name}.png"), cam.transform.position, cam.transform.rotation, cam.fieldOfView);
                    n++;
                }
                Vector3 face = t.forward.sqrMagnitude > 0 && focus == Name ? -t.forward : (room.Centre - b.center).normalized;
                face.y = 0f;
                Vector3 eye = b.center + face.normalized * close + Vector3.up * 0.1f;
                Act1ArtPuzzleLock.Shot(Path.Combine(Folder, $"{roomId}_{focus}_close.png"), eye, Quaternion.LookRotation(b.center - eye), 50f);
                n++;
            }
            Debug.Log($"[Act1CheriPlaques] {n} stills in {Folder}");
        }
    }
}
#endif
