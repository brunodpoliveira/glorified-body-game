#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The motivational poster of the family rooms G7 (round 615, Bruno's pick: renders/selected/act1/props/g7_poster_motorbike_fall.png).
    /// A framed print, about 0.6 x 0.9 m, at eye height on a G7 wall. It is a plain wall prop: no examine, no pickup, no collider.
    /// The place: every free place on the four walls (the wall behind all four corners, nothing in front of it, no prop through it), and
    /// of those the place that a fixed camera of G7 shows largest, whole and with a clear line to each corner. The texture is sized by
    /// what that camera shows (round 305): the next power of two over the poster's height on a 1080-line screen, from 256 to 1024.
    /// In the build (Act1World, after Act1Shortcuts) and on the saved scenes with no rebuild (safe to run again):
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1G7Poster.Patch. The stills: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1G7Poster.Stills.
    /// </summary>
    public static class Act1G7Poster
    {
        public const string RoomId = "G7";
        public const string Name = "Poster_G7_Motorbike";
        public const string Folder = "Assets/_Game/Art/Rooms/G7";
        public const string TexturePath = Folder + "/T_G7_poster_motorbike_fall.png";
        public const string FaceMaterialPath = Folder + "/M_G7_poster_motorbike_fall.mat";
        public const string FrameMaterialPath = Folder + "/M_G7_poster_frame.mat";

        /// <summary>The print (m): the picture is 848 x 1264, so 0.60 x 0.894.</summary>
        public static readonly Vector2 Print = new Vector2(0.60f, 0.60f * 1264f / 848f);
        /// <summary>The frame: the width of a bar and the depth off the wall (m).</summary>
        public const float Bar = 0.03f, Depth = 0.025f;
        public static Vector2 Outer => Print + Vector2.one * (2f * Bar);
        /// <summary>The middle of the poster over the floor (m): eye height.</summary>
        public const float Middle = 1.55f;
        /// <summary>The clear gap round the frame, and how far into the room the place must be clear (m).</summary>
        public const float Clear = 0.05f, Front = 0.4f;

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Room room = Get();
                Debug.Log($"[Act1G7Poster] {scene.name}: {(room != null ? Build(room) : "no " + RoomId)}");
                if (room == null) continue;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        public static void World(GameObject world)
        {
            Room room = Get();
            Debug.Log("[Act1G7Poster] " + (room != null ? Build(room) : "no " + RoomId));
        }

        private static Room Get() => Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == RoomId);

        public static string Build(Room room)
        {
            Transform props = room.transform.Find("[Props]");
            if (props == null) return "no [Props]";
            foreach (Transform old in props.Cast<Transform>().Where(t => t.name == Name).ToList()) Object.DestroyImmediate(old.gameObject);
            Physics.SyncTransforms();
            if (!Spot(room, props, out Vector3 centre, out Vector3 normal, out string cam, out float pixels, out string why))
            {
                Debug.LogWarning($"[Act1G7Poster] {why}");
                return why;
            }
            int size = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.CeilToInt(pixels)), 256, 1024);

            var poster = new GameObject(Name);
            poster.transform.SetParent(props, false);
            poster.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(-normal, Vector3.up)); // +z into the wall
            Material frame = FrameMaterial();
            // The back board, then the four bars of the frame, then the print just behind the front of the bars.
            Box(poster.transform, "Back", new Vector3(0f, 0f, -0.004f), new Vector3(Outer.x, Outer.y, 0.008f), frame);
            Box(poster.transform, "Frame_Top", new Vector3(0f, (Outer.y - Bar) * 0.5f, -Depth * 0.5f), new Vector3(Outer.x, Bar, Depth), frame);
            Box(poster.transform, "Frame_Bottom", new Vector3(0f, -(Outer.y - Bar) * 0.5f, -Depth * 0.5f), new Vector3(Outer.x, Bar, Depth), frame);
            Box(poster.transform, "Frame_Left", new Vector3(-(Outer.x - Bar) * 0.5f, 0f, -Depth * 0.5f), new Vector3(Bar, Print.y, Depth), frame);
            Box(poster.transform, "Frame_Right", new Vector3((Outer.x - Bar) * 0.5f, 0f, -Depth * 0.5f), new Vector3(Bar, Print.y, Depth), frame);
            var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name = "Print";
            Object.DestroyImmediate(face.GetComponent<Collider>());
            face.transform.SetParent(poster.transform, false);
            face.transform.localPosition = new Vector3(0f, 0f, -Depth + 0.006f);
            face.transform.localScale = new Vector3(Print.x, Print.y, 1f); // a Quad faces -z: into the room
            face.GetComponent<Renderer>().sharedMaterial = FaceMaterial(size);
            face.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (Transform t in poster.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;

            Act1Art.Changes.Add($"{RoomId}\t{Name}\tthe motivational poster of round 615 (the motorbike racer who falls), framed, at eye height");
            Vector3 local = room.transform.InverseTransformPoint(centre);
            return $"at {centre:F2} (room {local:F2}), facing {normal:F1}, best seen by {cam} ({pixels:0} px high on a 1080-line screen), texture {size}";
        }

        private static void Box(Transform parent, string name, Vector3 at, Vector3 size, Material m)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = name;
            Object.DestroyImmediate(b.GetComponent<Collider>());
            b.transform.SetParent(parent, false);
            b.transform.localPosition = at;
            b.transform.localScale = size;
            b.GetComponent<Renderer>().sharedMaterial = m;
        }

        /// <summary>
        /// The place: the four walls of the room (found with a ray from 0.6 m inside each side of the room's rect), at Middle, each 0.2 m
        /// along. A free place scores the height in pixels of the poster in the best fixed camera of the room that sees all of it (the
        /// corners in the view, a clear line to each, the face toward the camera). The highest score wins.
        /// </summary>
        public static bool Spot(Room room, Transform props, out Vector3 centre, out Vector3 normal, out string cam, out float pixels, out string why)
        {
            centre = default; normal = default; cam = ""; pixels = 0f; why = "";
            FixedCamera[] cams = room.GetComponentsInChildren<FixedCamera>(true);
            if (cams.Length == 0) { why = "no fixed camera in " + room.id; return false; }
            var others = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.enabled && !Under(r.transform, Name) && Act1CheriPlaques.Small(r)).ToArray();
            Transform root = room.transform;
            float y = root.position.y + Middle;
            int free = 0;
            string lastFault = "";
            foreach ((Vector3 outLocal, float a0, float a1, bool alongX) in new[]
            {
                (Vector3.forward, room.rect.x, room.rect.z, true), (Vector3.back, room.rect.x, room.rect.z, true),
                (Vector3.right, room.rect.y, room.rect.w, false), (Vector3.left, room.rect.y, room.rect.w, false),
            })
            {
                Vector3 outward = root.TransformDirection(outLocal);
                Vector3 tangent = root.TransformDirection(alongX ? Vector3.right : Vector3.forward);
                float line = outLocal == Vector3.forward ? room.rect.w : outLocal == Vector3.back ? room.rect.y : outLocal == Vector3.right ? room.rect.z : room.rect.x;
                for (float a = a0 + 0.5f; a <= a1 - 0.5f; a += 0.2f)
                {
                    Vector3 inside = root.TransformPoint(alongX ? new Vector3(a, 0f, line) : new Vector3(line, 0f, a)) - outward * 0.6f;
                    inside.y = y;
                    if (!Physics.Raycast(inside, outward, out RaycastHit wall, 1.2f, ~0, QueryTriggerInteraction.Ignore) || Under(wall.collider.transform, null, props)) continue;
                    Vector3 c = wall.point;
                    Vector3 n = -outward;
                    if (!Good(room, props, others, c, n, tangent, out string fault)) { lastFault = fault; continue; }
                    free++;
                    foreach (FixedCamera fc in cams)
                    {
                        float px = Seen(fc, c + n * Depth, n, tangent);
                        if (px > pixels) { pixels = px; centre = c; normal = n; cam = fc.name; }
                    }
                }
            }
            if (pixels > 0f) return true;
            why = free == 0 ? $"no free place on the walls of {room.id} ({lastFault})" : $"{free} free places, but no camera of {room.id} sees one whole";
            return false;
        }

        /// <summary>The poster's height in pixels on a 1080-line screen from this camera, or 0 when the camera does not see all of it.</summary>
        public static float Seen(FixedCamera fc, Vector3 face, Vector3 normal, Vector3 tangent)
        {
            Vector3 eye = fc.transform.position;
            if (Vector3.Dot(normal, (eye - face).normalized) < 0.25f) return 0f; // from the side or from behind
            float tanV = Mathf.Tan(fc.fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * 16f / 9f;
            Transform t = fc.transform;
            foreach (float u in new[] { -1f, 0f, 1f })
                foreach (float v in new[] { -1f, 0f, 1f })
                {
                    if (u == 0f && v != 0f || v == 0f && u != 0f) continue; // the corners and the middle
                    Vector3 p = face + tangent * (u * Outer.x * 0.5f) + Vector3.up * (v * Outer.y * 0.5f) + normal * 0.01f;
                    Vector3 local = t.InverseTransformPoint(p);
                    if (local.z < 0.3f || Mathf.Abs(local.x / local.z) > tanH * 0.96f || Mathf.Abs(local.y / local.z) > tanV * 0.96f) return 0f;
                    Vector3 to = p - eye;
                    if (Physics.Raycast(eye, to.normalized, to.magnitude - 0.03f, ~0, QueryTriggerInteraction.Ignore)) return 0f;
                }
            Vector3 top = t.InverseTransformPoint(face + Vector3.up * (Print.y * 0.5f)), bottom = t.InverseTransformPoint(face - Vector3.up * (Print.y * 0.5f));
            return Mathf.Abs(top.y / top.z - bottom.y / bottom.z) / (2f * tanV) * 1080f;
        }

        private static bool Good(Room room, Transform props, Renderer[] others, Vector3 c, Vector3 normal, Vector3 tangent, out string fault)
        {
            fault = "";
            foreach (float u in new[] { -1f, 1f })
                if (!room.Contains(c + tangent * (u * Outer.x * 0.5f) + normal * 0.5f, -0.15f)) { fault = "outside the room"; return false; }
            foreach (float u in new[] { -1f, 1f })
                foreach (float v in new[] { -1f, 1f })
                {
                    Vector3 corner = c + tangent * (u * Outer.x * 0.5f) + Vector3.up * (v * Outer.y * 0.5f) + normal * 0.1f;
                    if (!Physics.Raycast(corner, -normal, out RaycastHit hit, 0.25f, ~0, QueryTriggerInteraction.Ignore) || Under(hit.collider.transform, null, props)
                        || hit.distance < 0.05f) { fault = "no flat wall behind a corner"; return false; }
                }
            Vector3 half = new Vector3(Outer.x * 0.5f + Clear, Outer.y * 0.5f + Clear, 0f);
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

        /// <summary>True when t is the poster (named) or under it, or under parent.</summary>
        private static bool Under(Transform t, string named, Transform parent = null)
        {
            for (Transform p = t; p != null; p = p.parent)
                if (named != null && p.name == named || parent != null && p == parent) return true;
            return false;
        }

        /// <summary>The print: Bruno's pick as it is, sized by the camera, a little gloss of the glass.</summary>
        private static Material FaceMaterial(int size)
        {
            if (!File.Exists(TexturePath))
            {
                string pick = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/selected/act1/props/g7_poster_motorbike_fall.png");
                File.Copy(pick, TexturePath);
                AssetDatabase.ImportAsset(TexturePath);
            }
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter ti && (ti.userData != "g7_poster" || ti.maxTextureSize != size))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.alphaSource = TextureImporterAlphaSource.None;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.anisoLevel = 4;
                ti.maxTextureSize = size;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.userData = "g7_poster";
                ti.SaveAndReimport();
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(FaceMaterialPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, FaceMaterialPath); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.35f);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A plain black frame of a print shop.</summary>
        private static Material FrameMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(FrameMaterialPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, FrameMaterialPath); }
            m.SetColor("_BaseColor", new Color(0.07f, 0.07f, 0.075f));
            m.SetFloat("_Smoothness", 0.3f);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ── The stills for Bruno ─────────────────────────────────────

        public static string StillsFolder => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/act1_slice/g7_poster");

        /// <summary>Every fixed camera of G7 that sees the poster whole, and a close view. Nothing is saved. PNGs in StillsFolder.</summary>
        public static void Stills()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(StillsFolder);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            Physics.SyncTransforms();
            Room room = Get();
            Transform poster = room != null ? room.transform.Find("[Props]/" + Name) : null;
            if (poster == null) { Debug.LogWarning("[Act1G7Poster] stills: no poster"); return; }
            Vector3 normal = -poster.forward, tangent = poster.right;
            int n = 0;
            foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true))
            {
                float px = Seen(fc, poster.position + normal * Depth, normal, tangent);
                Debug.Log($"[Act1G7Poster] {fc.name}: {(px > 0f ? $"sees it whole, {px:0} px high" : "does not see it whole")}");
                if (px <= 0f) continue;
                Act1ArtPuzzleLock.Shot(Path.Combine(StillsFolder, $"g7_poster_game_{fc.name}.png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView);
                n++;
            }
            Vector3 eye = poster.position + normal * 1.6f + Vector3.up * 0.05f;
            Act1ArtPuzzleLock.Shot(Path.Combine(StillsFolder, "g7_poster_close.png"), eye, Quaternion.LookRotation(poster.position - eye), 50f);
            Debug.Log($"[Act1G7Poster] {n + 1} stills in {StillsFolder}");
        }
    }
}
#endif
