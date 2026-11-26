using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Spectacle;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The props that break stay out of the NavMesh bake and carve their hole while they stand (Bruno, 2026-11-26:
    /// "can you take a look at the NavMesh hole?", then "Rebuild it now"). The bake took every prop box, so a broken desk
    /// left its hole for good: the enemies walked 6.9 m round a gap of 2.5 m (probe of 2026-11-26). The rule of
    /// 2026-11-15 for the things that move (PropAssets.OutOfTheBake) now covers the props of PropBreakables too. A break
    /// turns the intact root off (Breakable.SetBroken), so the carve goes with it.
    /// A prop that stays whole (PropBreakables.LeftOut, a part of the story) stays in the bake.
    /// </summary>
    public static class Act1NavProps
    {
        /// <summary>Marks the breakable props of every [Props] under the root. Returns the number marked.</summary>
        public static int OutOfTheBake(GameObject root)
        {
            int marked = 0, members = 0;
            var byType = new SortedDictionary<string, int>();
            foreach (Transform props in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "[Props]").ToList())
            {
                foreach (Transform model in props.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith("_Model")).ToList())
                {
                    string boxName = model.name.Substring(0, model.name.Length - "_Model".Length);
                    Transform box = model.parent != null && model.parent.name == boxName ? model.parent : model.parent == props ? props.Find(boxName) : null;
                    if (box == null || box.parent != props) continue;
                    if (!PropBreakables.TypeOf(boxName, out string type, out _, out _)) continue;
                    if (HasStory(box) || HasStory(model) || Moves(box) || Moves(model)) continue;
                    // A box that carves already (this pass ran before, or another pass set it) keeps its carve.
                    if (box.GetComponent<NavMeshObstacle>() == null)
                    {
                        if (!LocalBounds(box, model, out Bounds local)) continue;
                        PropAssets.OutOfTheBake(box.gameObject, local.center, local.size);
                    }
                    // A model beside its box: its colliders leave the bake too (its own modifier, no second carve).
                    if (!model.IsChildOf(box)) MenuLoopSetup.EnsureComponent<NavMeshModifier>(model.gameObject).ignoreFromBuild = true;
                    EditorUtility.SetDirty(box.gameObject);
                    marked++;
                    // A row (a bank of lockers, a run of consoles): the other boxes of the row break with it
                    // (PropBreakables.Wrap, the same rule), so they leave the bake and carve too.
                    foreach (Transform member in RowMembers(props, box, model, type))
                    {
                        BoxCollider mc = member.GetComponent<BoxCollider>();
                        if (mc == null || member.GetComponent<NavMeshObstacle>() != null) continue;
                        PropAssets.OutOfTheBake(member.gameObject, mc.center, mc.size);
                        EditorUtility.SetDirty(member.gameObject);
                        members++;
                    }
                    byType[type] = byType.TryGetValue(type, out int n) ? n + 1 : 1;
                }
            }
            Debug.Log($"[Act1NavProps] {marked} breakable props (and {members} row boxes) out of the bake, each carves while it stands: " +
                      string.Join(", ", byType.Select(p => p.Key + " " + p.Value)));
            return marked;
        }

        /// <summary>The whole level: the pass, then the NavMesh again (tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1NavProps.Rebake).</summary>
        public static void Rebake()
        {
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath);
            GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<NavMeshSurface>() != null);
            if (navRoot == null) { Debug.LogError("[Act1NavProps] no NavMeshSurface in " + Act1World.ScenePath); return; }
            OutOfTheBake(navRoot);
            Physics.SyncTransforms();
            RoomKit.BakeNavMesh(navRoot, Act1World.NavPath);
            Debug.Log("[Act1NavProps] the R2 to R3 door after the bake: " + Act1Audit.DoorRow(88.5f, -11f));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The other boxes of a row: hidden collider boxes of the same type inside the model (PropBreakables.Wrap).</summary>
        private static List<Transform> RowMembers(Transform props, Transform box, Transform model, string rowType)
        {
            var found = new List<Transform>();
            Bounds bounds = default;
            bool any = false;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            if (!any) return found;
            Bounds inner = bounds;
            inner.Expand(-0.1f);
            foreach (Transform other in props.Cast<Transform>())
            {
                if (other == box || other == model || other.name.EndsWith("_Model")) continue;
                if (other.Find(other.name + "_Model") != null) continue;
                Collider c = other.GetComponent<Collider>();
                Renderer rr = other.GetComponent<Renderer>();
                if (c == null || (rr != null && rr.enabled) || !c.bounds.Intersects(inner)) continue;
                if (!PropBreakables.TypeOf(other.name, out string otherType, out _, out _) || otherType != rowType) continue;
                found.Add(other);
            }
            return found;
        }

        private static bool HasStory(Transform t)
        {
            foreach (GlorifiedBody.Interaction.Interactable i in t.GetComponentsInChildren<GlorifiedBody.Interaction.Interactable>(true))
                if (!(i is GlorifiedBody.Interaction.Examinable)) return true;
            return t.GetComponentInChildren<GlorifiedBody.Core.Health>(true) != null;
        }

        private static bool Moves(Transform t) =>
            t.GetComponentInChildren<GlorifiedBody.Interaction.MovableProp>(true) != null
            || t.GetComponentInChildren<Rigidbody>(true) != null
            || t.GetComponentInChildren<GlorifiedBody.Combat.LockOnTargetable>(true) != null;

        /// <summary>The solid colliders of the box and its model, in the box's local space.</summary>
        private static bool LocalBounds(Transform box, Transform model, out Bounds local)
        {
            local = default;
            // The box's own collider is exact in its own space (a turned box keeps its true size).
            BoxCollider own = box.GetComponent<BoxCollider>();
            if (own != null && own.enabled && !own.isTrigger && model.IsChildOf(box) && box.GetComponentsInChildren<Collider>(true).Count(c => c.enabled && !c.isTrigger) == 1)
            {
                local = new Bounds(own.center, own.size);
                return true;
            }
            if (own != null && own.enabled && !own.isTrigger && !model.IsChildOf(box) && box.GetComponentsInChildren<Collider>(true).Count(c => c.enabled && !c.isTrigger) == 1
                && model.GetComponentsInChildren<Collider>(true).All(c => !c.enabled || c.isTrigger))
            {
                local = new Bounds(own.center, own.size);
                return true;
            }
            bool any = false;
            var colliders = box.GetComponentsInChildren<Collider>(true).ToList();
            if (!model.IsChildOf(box)) colliders.AddRange(model.GetComponentsInChildren<Collider>(true));
            foreach (Collider c in colliders)
            {
                if (c.isTrigger || !c.enabled) continue;
                Bounds w = c.bounds;
                if (w.size.sqrMagnitude < 1e-6f) continue;
                foreach (Vector3 corner in Corners(w))
                {
                    Vector3 p = box.InverseTransformPoint(corner);
                    if (!any) { local = new Bounds(p, Vector3.zero); any = true; } else local.Encapsulate(p);
                }
            }
            return any;
        }

        private static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
        }
    }
}
