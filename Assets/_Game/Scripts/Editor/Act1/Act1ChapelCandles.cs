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
    /// The candle stand of the chapel G4 (Chapel_Candles, the stock candelabrum of Act1Rooms399) away from the pew (Bruno, 2026-12-07:
    /// "the candles are too close to the chair"). Round 399 put its foot at the end of a pew, and the candles touched the seat.
    /// The patch moves the whole stand (the model, the hidden boxes with their colliders, and its fill light) to the nearest place round
    /// the ring with Clearance to every pew and DocSpace to the book and the notice of round 617, out of every camera's sight line to them,
    /// and clear of every doorway, collider and small renderer of G4 (Fault, Build).
    /// A stand in a good place does not move, so the patch is safe to run again.
    /// Tall (Bruno, 2026-12-07: "candelabrum should be taller, slightly taller than a person"): the stock candelabrum is a table piece,
    /// 0.63 m high, and on the floor it looked easy to kick over. The stand of the chapel is a floor candelabrum made from the same mesh:
    /// 1.25 times its size, the stem drawn out so the flames are at Height, and the foot twice as wide. The mesh is an asset beside the
    /// stock model (SM_Shared_candelabrum_tall.asset), with the stock materials.
    /// In the build (Act1World, after Act1ChapelDocs) and on the saved scene with no rebuild:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1ChapelCandles.Patch. The stills: ...Act1ChapelCandles.Stills.
    /// </summary>
    public static class Act1ChapelCandles
    {
        public const string Name = "Chapel_Candles", Model = Name + "_Model", Light = "Fill_" + Name, Camera = "Cam_G4_candles";
        /// <summary>The least level gap (m) from the stand to any pew.</summary>
        public const float Clearance = 0.5f;
        /// <summary>The top of the flames over the floor (m): a little over a person.</summary>
        public const float Height = 1.95f;
        /// <summary>The whole stock mesh is scaled by Grow; the foot (under FootTop of the stock mesh) by FootWide more across; the stem is cut at Cut.</summary>
        public const float Grow = 1.25f, FootWide = 2f, FootTop = 0.035f, Cut = 0.15f;
        public const string Stock = "Assets/_Game/Art/Shared/Props/candelabrum/PF_Shared_candelabrum.prefab";
        public const string TallMesh = "Assets/_Game/Art/Shared/Props/candelabrum/SM_Shared_candelabrum_tall.asset";

        public static void Patch()
        {
            string path = Act1World.ScenePath;
            if (!File.Exists(path)) return;
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Room room = Act1ChapelDocs.Get();
            if (room == null) { Debug.LogWarning("[Act1ChapelCandles] no G4"); return; }
            Debug.Log("[Act1ChapelCandles] " + Build(room));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static void World(GameObject world)
        {
            Room room = Act1ChapelDocs.Get();
            Debug.Log("[Act1ChapelCandles] " + (room != null ? Build(room) : "no G4"));
        }

        /// <summary>The top pieces of the stand: every thing of the room named Chapel_Candles*, and its fill light.</summary>
        public static List<Transform> Group(Room room)
        {
            var all = room.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(Name) || t.name == Light).ToList();
            return all.Where(t => !all.Any(o => o != t && t.IsChildOf(o))).ToList();
        }

        /// <summary>The level bounds of the stand's model (its shown renderers).</summary>
        public static Bounds Stand(Room room)
        {
            Transform m = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Model);
            Renderer[] rs = m != null ? m.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray() : new Renderer[0];
            if (rs.Length == 0) return new Bounds();
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>The pews: the shown stock pews (Pew_i_Model) and the boxes with their colliders (Pew_i).</summary>
        public static Bounds[] Pews(Room room) => room.GetComponentsInChildren<Transform>(true)
            .Where(t => t.name.StartsWith("Pew_"))
            .SelectMany(t => t.GetComponents<Renderer>().Where(r => r.enabled).Select(r => r.bounds)
                .Concat(t.GetComponents<Collider>().Where(c => c.enabled && !c.isTrigger).Select(c => c.bounds)))
            .ToArray();

        /// <summary>The level gap (m) between two boxes: 0 when they overlap.</summary>
        public static float Gap(Bounds a, Bounds b)
        {
            float dx = Mathf.Max(0f, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x));
            float dz = Mathf.Max(0f, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static float PewGap(Room room, Bounds stand) => Pews(room).Select(p => Gap(stand, p)).DefaultIfEmpty(99f).Min();

        /// <summary>The least level distance (m) from the stand to the book and the notice of the chapel (Act1ChapelDocs).</summary>
        public const float DocSpace = 1.2f;

        /// <summary>
        /// Why the stand cannot stay in this box: too close to a pew, too close to the book or the notice, or in the sight line from a
        /// G4 camera to the book or the notice. Null when the place is good.
        /// </summary>
        public static string Fault(Room room, Bounds stand)
        {
            float gap = PewGap(room, stand);
            if (gap < Clearance) return $"{gap:0.00} m from a pew";
            Transform[] docs = room.GetComponentsInChildren<Transform>(true).Where(t => t.name == Act1ChapelDocs.Book || t.name == Act1ChapelDocs.Notice).ToArray();
            Bounds wide = stand;
            wide.Expand(0.1f);
            foreach (Transform d in docs)
            {
                Vector3 at = d.position;
                float level = new Vector2(at.x - stand.center.x, at.z - stand.center.z).magnitude;
                if (level < DocSpace) return $"{level:0.00} m from {d.name}";
                foreach (FixedCamera cam in room.GetComponentsInChildren<FixedCamera>(true))
                {
                    Vector3 to = at - cam.transform.position;
                    if (Vector3.Angle(cam.transform.forward, to) > cam.fieldOfView * 0.6f) continue;
                    if (wide.IntersectRay(new Ray(cam.transform.position, to.normalized), out float hit) && hit < to.magnitude) return $"hides {d.name} from {cam.name}";
                }
            }
            return null;
        }

        /// <summary>The floor candelabrum's mesh, made from the stock mesh (the asset is made again each time, with the same GUID).</summary>
        public static Mesh MakeTall()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Stock);
            MeshFilter mf = prefab != null ? prefab.GetComponentInChildren<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return null;
            Mesh src = mf.sharedMesh;
            Matrix4x4 m = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Vector3[] v = src.vertices.Select(x => m.MultiplyPoint3x4(x)).ToArray();
            Vector3[] n = src.normals.Select(x => m.MultiplyVector(x).normalized).ToArray();
            float floor = v.Min(x => x.y), top = v.Max(x => x.y);
            float lift = Height - (top - floor) * Grow;
            for (int i = 0; i < v.Length; i++)
            {
                float h = v[i].y - floor;
                var p = new Vector3(v[i].x * Grow, h * Grow, v[i].z * Grow);
                if (h < FootTop) { p.x *= FootWide; p.z *= FootWide; if (n.Length > i) n[i] = new Vector3(n[i].x / FootWide, n[i].y, n[i].z / FootWide).normalized; }
                if (h > Cut) p.y += lift;
                v[i] = p;
            }
            var mesh = new Mesh { name = "SM_Shared_candelabrum_tall" };
            mesh.vertices = v;
            if (n.Length == v.Length) mesh.normals = n;
            mesh.uv = src.uv;
            mesh.subMeshCount = src.subMeshCount;
            for (int k = 0; k < src.subMeshCount; k++) mesh.SetTriangles(src.GetTriangles(k), k);
            if (n.Length != v.Length) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(TallMesh);
            if (old != null) { EditorUtility.CopySerialized(mesh, old); EditorUtility.SetDirty(old); AssetDatabase.SaveAssets(); return old; }
            AssetDatabase.CreateAsset(mesh, TallMesh);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<Mesh>(TallMesh);
        }

        /// <summary>The stock table candelabrum of the stand changes to the floor candelabrum, on the same foot. Safe to run again.</summary>
        public static string Tall(Room room)
        {
            Transform old = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Model);
            if (old == null) return "no " + Model;
            Mesh mesh = MakeTall();
            if (mesh == null) return "no stock candelabrum mesh";
            Renderer[] rs = old.GetComponentsInChildren<Renderer>(true);
            Material[] mats = (rs.FirstOrDefault(r => r is MeshRenderer) ?? rs.FirstOrDefault())?.sharedMaterials;
            if (mats == null || mats.Length == 0) mats = AssetDatabase.LoadAssetAtPath<GameObject>(Stock).GetComponentInChildren<MeshRenderer>().sharedMaterials;
            Vector3 foot = new Vector3(old.position.x, room.BaseY, old.position.z);
            var go = new GameObject(Model);
            go.transform.SetParent(old.parent, false);
            go.transform.SetPositionAndRotation(foot, old.rotation);
            go.layer = old.gameObject.layer;
            GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(old.gameObject));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            if (rs.Length > 0) mr.shadowCastingMode = rs[0].shadowCastingMode;
            go.transform.SetSiblingIndex(old.GetSiblingIndex());
            Object.DestroyImmediate(old.gameObject);
            Physics.SyncTransforms();
            Bounds b = Stand(room);
            Transform fill = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Light);
            if (fill != null) fill.position = new Vector3(b.center.x, b.max.y + 0.15f, b.center.z);
            return $"the floor candelabrum {b.max.y - room.BaseY:0.00} m high, {b.size.x:0.00} x {b.size.z:0.00} m";
        }

        public static string Build(Room room)
        {
            Physics.SyncTransforms();
            string tall = Tall(room);
            Bounds stand = Stand(room);
            if (stand.size == Vector3.zero) return tall + "; no " + Model;
            float now = PewGap(room, stand);
            string fault = Fault(room, stand);
            if (fault == null) return $"{tall}; the stand at {stand.center:F2} is {now:0.00} m from the nearest pew and hides no document: no move";

            List<Transform> group = Group(room);
            Vector3 c = Act1ChapelDocs.Middle(room);
            Vector3 foot = new Vector3(stand.center.x, room.BaseY, stand.center.z);
            Vector3 from = foot - c;
            float radius = new Vector2(from.x, from.z).magnitude;
            FixedCamera cam = room.GetComponentsInChildren<FixedCamera>(true).FirstOrDefault(k => k.name == Camera);
            Renderer[] small = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.enabled && Act1CheriPlaques.Small(r) && r.GetComponentInParent<ParticleSystem>() == null && !group.Any(g => r.transform.IsChildOf(g))).ToArray();
            Vector3 half = new Vector3(stand.extents.x + 0.05f, stand.extents.y - 0.03f, stand.extents.z + 0.05f);

            // The stand's own colliders are out of the search: it leaves its place.
            Collider[] own = group.SelectMany(g => g.GetComponentsInChildren<Collider>()).Where(x => x.enabled).ToArray();
            foreach (Collider x in own) x.enabled = false;
            Physics.SyncTransforms();
            var no = new List<string>();
            // The nearest place round the whole ring first; at each angle, the same distance from the altar, then nearer and farther.
            Vector3? pick = null;
            for (float step = 2f; step <= 180f && pick == null; step += 2f)
                foreach (float s in new[] { 1f, -1f })
                {
                    foreach (float dr in new[] { 0f, -0.3f, 0.3f, -0.6f, 0.5f, -0.9f })
                    {
                        Vector3 d = Quaternion.AngleAxis(s * step, Vector3.up) * Act1ChapelDocs.Level(from);
                        Vector3 at = c + d * (radius + dr);
                        Vector3 move = at - foot;
                        Bounds there = stand;
                        there.center += move;
                        string why = Fault(room, there);
                        if (why != null) { no.Add($"{s * step:0}°/{dr:+0.0;-0.0;0} {why}"); continue; }
                        string door = Act1ChapelDocs.Doorway(room, c, d, Mathf.Max(stand.extents.x, stand.extents.z));
                        if (door != null) { no.Add($"{s * step:0}° {door}"); continue; }
                        if (radius + dr + Mathf.Max(stand.extents.x, stand.extents.z) > Act1ChapelDocs.WallRadius - 0.1f) { no.Add($"{s * step:0}°/{dr:+0.0;-0.0;0} the wall"); continue; }
                        if (!Act1ChapelDocs.Clear(there.center + Vector3.up * 0.03f, half, Quaternion.identity, small, null, out string what)) { no.Add($"{s * step:0}°/{dr:+0.0;-0.0;0} {what}"); continue; }
                        pick = move;
                        break;
                    }
                    if (pick != null) break;
                }
            foreach (Collider x in own) x.enabled = true;
            if (pick == null) return $"{tall}; the stand: {fault}; NO PLACE: {string.Join(", ", no.Take(40))}";

            foreach (Transform t in group) t.position += pick.Value;
            Physics.SyncTransforms();
            Bounds moved = Stand(room);
            return $"{tall}; the stand: {fault} -> moved {pick.Value.magnitude:0.00} m to {moved.center:F2}, {PewGap(room, moved):0.00} m from the nearest pew, "
                + $"{Act1ChapelDocs.FromWayIn(room, moved.center):0}° from the way in, {(cam == null ? "no " + Camera : InView(cam, moved) ? "in view of " + Camera : "OUT of view of " + Camera)} ({group.Count} pieces)";
        }

        /// <summary>The stand's middle is inside the camera's frame, with a margin.</summary>
        public static bool InView(FixedCamera cam, Bounds b)
        {
            Vector3 to = b.center - cam.transform.position;
            return Vector3.Angle(cam.transform.forward, to) < cam.fieldOfView * 0.45f && to.magnitude > 0.6f;
        }

        /// <summary>Every G4 camera that has the stand in view, and a close view. Nothing is saved.</summary>
        public static void Stills()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string folder = Act1ChapelDocs.StillsFolder;
            Directory.CreateDirectory(folder);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            Physics.SyncTransforms();
            Room room = Act1ChapelDocs.Get();
            if (room == null) return;
            Bounds b = Stand(room);
            foreach (FixedCamera cam in room.GetComponentsInChildren<FixedCamera>(true))
            {
                Vector3 to = b.center - cam.transform.position;
                if (Vector3.Angle(cam.transform.forward, to) > cam.fieldOfView * 0.6f) continue;
                Act1ArtPuzzleLock.Shot(Path.Combine(folder, $"candles_game_{cam.name}.png"), cam.transform.position, cam.transform.rotation, cam.fieldOfView);
            }
            Vector3 c = Act1ChapelDocs.Middle(room);
            Vector3 eye = b.center + Act1ChapelDocs.Level(c - b.center) * 2.4f + Vector3.up * 0.9f;
            Act1ArtPuzzleLock.Shot(Path.Combine(folder, "candles_close.png"), eye, Quaternion.LookRotation(b.center - eye), 60f);
            Debug.Log($"[Act1ChapelCandles] stills in {folder}, the stand {PewGap(room, b):0.00} m from the nearest pew");
        }
    }
}
#endif
