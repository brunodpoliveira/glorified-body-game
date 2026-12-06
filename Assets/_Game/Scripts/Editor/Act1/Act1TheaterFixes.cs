#if UNITY_EDITOR
using System.Linq;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The Theater H4 teaches mk_erebus (Bruno, 2026-12-05: "every room teaches one power: warspite, erebus, then orzabal. as it is the
    /// theater control room can be passed without using erebus power"; "remove the glass break solution; make sure to have the flamable
    /// bed as the alternate solution"). Fire on the nurse, or on the drapes of the surgery table, rings the alarm, and the alarm opens
    /// the doors. Two fixes in the saved scenes (the builders DemoHold and GlassPanes.BoothDoor make the same on the next build):
    ///   1. The booth door is Invincible glass with no lock target. Before, two blasts of mk_warspite or the gurney thrown at it broke it.
    ///      GlassDoor also does this when the level wakes, so a scene that misses this patch still holds.
    ///   2. The fire of the drapes burns on the table. The table and the gurney changed places on 2026-11-16, and the flames stayed at
    ///      the old place, over the gurney, 4.5 m from the drapes. Now the flames stand over the drapes and cover the whole table.
    ///   3. The table under the drapes (2026-12-06, Bruno: "I can't switch targets to the bed to set it on fire"). The collider of the
    ///      stock exam table (Act1Art.Fit) was the box of the whole model: 1.38 m high, because its back rest stands up at one end. The
    ///      drapes lie at 0.86 to 0.98 m, so their lock point was inside the table's box, and the line of the lock hit the table first.
    ///      Now the table's box stops under the cloth, and the back rest has its own box (FitTable). The builder does the same
    ///      (Act1World, after the art).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1TheaterFixes.Patch
    /// </summary>
    public static class Act1TheaterFixes
    {
        public const string DrapesName = "Drapes", FlamesName = "Drape_Flames", FireName = "Fire";
        public const string TableName = "Surgery_Table", BackRestName = "Table_Back_Rest";

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                string done = Apply();
                Debug.Log($"[Act1TheaterFixes] {scene.name}: {done}");
                string[] buried = BuriedLockPoints();
                Debug.Log($"[Act1TheaterFixes] {scene.name}: {buried.Length} lock point(s) inside a collider of another thing{(buried.Length > 0 ? ": " + string.Join(" | ", buried) : "")}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        /// <summary>Both fixes in the open scene. Returns what it did.</summary>
        public static string Apply()
        {
            int doors = 0;
            foreach (GlassDoor door in Object.FindObjectsByType<GlassDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                GlorifiedBody.Editor.Destruction.GlassPanes.BoothDoor(door);
                doors++;
            }
            return $"{doors} booth door(s) Invincible; the drape fire: {MoveDrapeFire()}; the table: {FitTable()}";
        }

        /// <summary>Moves the flames of the drapes over the drapes, and sizes the fire to the table. Run again, it moves nothing.</summary>
        public static string MoveDrapeFire()
        {
            Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Transform drapes = all.FirstOrDefault(t => t.name == DrapesName);
            Transform flames = all.FirstOrDefault(t => t.name == FlamesName);
            if (drapes == null || flames == null) return "no drapes or no flames here";
            Bounds cloth = drapes.TryGetComponent(out Renderer r) ? r.bounds
                : drapes.TryGetComponent(out Collider c) ? c.bounds : new Bounds(drapes.position, Vector3.one * 0.5f);
            Transform fire = flames.Find(FireName);
            Vector3 from = fire != null ? fire.position : flames.Cast<Transform>().Aggregate(Vector3.zero, (a, t) => a + t.position) / Mathf.Max(1, flames.childCount);
            Vector3 delta = new Vector3(cloth.center.x - from.x, 0f, cloth.center.z - from.z);
            foreach (Transform child in flames.Cast<Transform>().ToArray())
            {
                Undo.RecordObject(child, "drape fire");
                child.position += delta;
                EditorUtility.SetDirty(child);
            }
            if (fire != null && fire.TryGetComponent(out FireFx fx))
            {
                fx.size = new Vector3(Mathf.Max(0.5f, cloth.size.x), fx.size.y, Mathf.Max(0.3f, cloth.size.z));
                EditorUtility.SetDirty(fx);
            }
            return $"moved {delta.magnitude:0.00} m to {cloth.center.x:0.00}, {cloth.center.z:0.00} (the drapes {cloth.size.x:0.00} x {cloth.size.z:0.00} m)";
        }

        /// <summary>
        /// The audit of 2026-12-06: each lock target whose lock point is inside a solid collider of another thing (the Default layer,
        /// which the line of the lock sees). The switch and the hold need a clear line to the lock point, or a first hit on the
        /// target itself, so such a target is offered from few spots or none. As "room/name at (x, y, z) in path".
        /// </summary>
        public static string[] BuriedLockPoints()
        {
            Physics.SyncTransforms();
            var found = new System.Collections.Generic.List<string>();
            foreach (GlorifiedBody.Combat.LockOnTargetable t in Object.FindObjectsByType<GlorifiedBody.Combat.LockOnTargetable>(FindObjectsSortMode.None))
            {
                if (!t.isActiveAndEnabled) continue;
                Vector3 p = t.GetLockPoint();
                foreach (Collider c in Physics.OverlapSphere(p, 0.01f, 1, QueryTriggerInteraction.Ignore))
                {
                    if (c.transform == t.transform || c.transform.IsChildOf(t.transform) || t.transform.IsChildOf(c.transform)) continue;
                    GlorifiedBody.Rooms.Room room = t.GetComponentInParent<GlorifiedBody.Rooms.Room>(true);
                    found.Add($"{(room != null ? room.id : "-")}/{t.name} at ({p.x:0.00}, {p.y:0.00}, {p.z:0.00}) in {PathOf(c.transform)}");
                }
            }
            return found.OrderBy(x => x, System.StringComparer.Ordinal).ToArray();
        }

        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        /// <summary>
        /// The colliders of the surgery table, from the points of its stock model (exam_table: the deck at 0.71 m, the back rest up to
        /// 1.39 m over the last 0.37 m of its length):
        ///   - the table's box (Surgery_Table) takes the whole plan of the model, from the floor to the bottom of the drapes. So the
        ///     drapes lie on it, and nothing slips between the deck and the cloth.
        ///   - the back rest gets a box of its own over the deck (Table_Back_Rest), from the bottom of the drapes to the top of the
        ///     back rest. It is a child of the drapes: the cloth lies over it, and a line of the lock that meets the back rest meets
        ///     the bed she aims at (TargetRegistry and LockOnController count a hit on a child of the target as a hit on the target).
        ///     A child of the table, it hid the drapes from each spot behind the back rest.
        /// Run again, it makes the same boxes.
        /// </summary>
        public static string FitTable()
        {
            Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Transform drapes = all.FirstOrDefault(t => t.name == DrapesName && t.GetComponent<Collider>() != null);
            Transform table = all.FirstOrDefault(t => t.name == TableName && t.GetComponent<BoxCollider>() != null);
            Transform model = all.FirstOrDefault(t => t.name == TableName + "_Model");
            if (drapes == null || table == null || model == null) return "no table, model or drapes here";
            Bounds cloth = drapes.GetComponent<Collider>().bounds;

            // The points of the model in the world (the editor reads a mesh with Read/Write off).
            var points = new System.Collections.Generic.List<Vector3>();
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null)
                    foreach (Vector3 v in mf.sharedMesh.vertices) points.Add(mf.transform.TransformPoint(v));
            if (points.Count == 0) return "the table model has no points to read: no change";
            var shown = new Bounds(points[0], Vector3.zero);
            foreach (Vector3 p in points) shown.Encapsulate(p);
            bool alongX = shown.size.x >= shown.size.z;
            float Along(Vector3 p) => alongX ? p.x : p.z;
            float a0 = alongX ? shown.min.x : shown.min.z, length = alongX ? shown.size.x : shown.size.z;
            // The deck: the highest point of the middle half of the length (the back rest stands at one end).
            float deck = points.Where(p => Along(p) > a0 + length * 0.25f && Along(p) < a0 + length * 0.75f).Select(p => p.y).DefaultIfEmpty(shown.max.y).Max();
            float top = Mathf.Min(cloth.min.y, shown.max.y) - 0.005f;

            var box = new Bounds();
            box.SetMinMax(shown.min, new Vector3(shown.max.x, top, shown.max.z));
            BoxCollider col = table.GetComponent<BoxCollider>();
            Undo.RecordObject(col, "table under the drapes");
            Vector3 s = table.lossyScale;
            Vector3 inv = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(s.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(s.y)), 1f / Mathf.Max(0.0001f, Mathf.Abs(s.z)));
            col.center = table.InverseTransformPoint(box.center);
            col.size = Vector3.Scale(box.size, inv);
            EditorUtility.SetDirty(col);

            // The back rest: the points over the deck.
            var rest = points.Where(p => p.y > deck + 0.1f).ToList();
            Transform restT = drapes.Find(BackRestName);
            string restText = "no back rest";
            if (rest.Count > 0 && rest.Max(p => p.y) > top + 0.02f)
            {
                float r0 = rest.Min(Along), r1 = rest.Max(Along);
                var back = new Bounds();
                back.SetMinMax(alongX ? new Vector3(r0, top, shown.min.z) : new Vector3(shown.min.x, top, r0),
                               alongX ? new Vector3(r1, rest.Max(p => p.y), shown.max.z) : new Vector3(shown.max.x, rest.Max(p => p.y), r1));
                if (restT == null)
                {
                    restT = new GameObject(BackRestName).transform;
                    Undo.RegisterCreatedObjectUndo(restT.gameObject, "back rest");
                    restT.SetParent(drapes, false);
                }
                restT.localPosition = Vector3.zero;
                restT.localRotation = Quaternion.identity;
                restT.localScale = Vector3.one;
                restT.gameObject.layer = drapes.gameObject.layer;
                restT.gameObject.isStatic = false;
                if (!restT.TryGetComponent(out BoxCollider rc)) rc = restT.gameObject.AddComponent<BoxCollider>();
                Vector3 ds = drapes.lossyScale;
                rc.center = drapes.InverseTransformPoint(back.center);
                rc.size = new Vector3(back.size.x / Mathf.Max(0.0001f, Mathf.Abs(ds.x)), back.size.y / Mathf.Max(0.0001f, Mathf.Abs(ds.y)), back.size.z / Mathf.Max(0.0001f, Mathf.Abs(ds.z)));
                EditorUtility.SetDirty(rc);
                restText = $"the back rest {(alongX ? "x" : "z")} {r0:0.00} to {r1:0.00}, y {back.min.y:0.00} to {back.max.y:0.00} (a child of the drapes)";
            }
            else if (restT != null) Object.DestroyImmediate(restT.gameObject);
            return $"the table's box y {box.min.y:0.00} to {box.max.y:0.00} (the model {shown.max.y:0.00} m high, its deck {deck:0.00} m, the drapes from {cloth.min.y:0.00} m); {restText}";
        }
    }
}
#endif
