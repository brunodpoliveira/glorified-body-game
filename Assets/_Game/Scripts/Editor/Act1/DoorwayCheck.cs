#if UNITY_EDITOR
using System.Linq;
using GlorifiedBody.Rooms;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// A doorway the walk bot could not cross (round 549: the act1walk run found no NavMesh path from the gallery G20 into the main
    /// entrance G13b). For each door in Doors, on the plan frame of the level (the room origin): the NavMesh under a point 1 m inside each
    /// side, the path between them, and every collider and NavMesh obstacle in the doorway (0.6 m each side of the wall line, 2 m wide,
    /// up to 2.2 m). Read only: it saves nothing. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.DoorwayCheck.Run
    /// </summary>
    public static class DoorwayCheck
    {
        // (the name, the door point on the plan, the way across it from the first room to the second)
        private static readonly (string name, Vector2 door, Vector2 across)[] Doors =
        {
            ("G20 S to G13b", new Vector2(8f, 0f), new Vector2(0f, -1f)),
            ("G13b S to G7", new Vector2(8f, -9f), new Vector2(0f, -1f)),
            ("G13b S to G13", new Vector2(0f, -9f), new Vector2(0f, -1f)),
            ("G13b E to G5", new Vector2(12f, -4f), new Vector2(1f, 0f)),
            ("G20 E to G2", new Vector2(10f, 2.5f), new Vector2(1f, 0f)),
        };

        private const bool verbose = false; // true: every collider in each doorway

        public static void Run()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room g13b = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "G13b");
            if (g13b == null) { Debug.LogError("[DoorwayCheck] no room G13b"); return; }
            Vector3 o = g13b.transform.position;
            Debug.Log($"[DoorwayCheck] the plan origin (room G13b) {o}");
            Physics.SyncTransforms();
            foreach (var d in Doors)
            {
                Vector3 door = o + new Vector3(d.door.x, 0f, d.door.y);
                Vector3 across = new Vector3(d.across.x, 0f, d.across.y);
                Vector3 a = door - across, b = door + across;
                bool hitA = NavMesh.SamplePosition(a + Vector3.up * 0.2f, out NavMeshHit na, 1.5f, NavMesh.AllAreas);
                bool hitB = NavMesh.SamplePosition(b + Vector3.up * 0.2f, out NavMeshHit nb, 1.5f, NavMesh.AllAreas);
                bool hitDoor = NavMesh.SamplePosition(door + Vector3.up * 0.2f, out NavMeshHit nd, 0.5f, NavMesh.AllAreas);
                string path = "-";
                if (hitA && hitB)
                {
                    var p = new NavMeshPath();
                    NavMesh.CalculatePath(na.position, nb.position, NavMesh.AllAreas, p);
                    float length = 0f;
                    for (int i = 1; i < p.corners.Length; i++) length += Vector3.Distance(p.corners[i - 1], p.corners[i]);
                    path = $"{p.status}, {p.corners.Length} corners, {length:0.0} m";
                    // Where the mesh stops on the straight line across the door (an edge of the mesh, or none).
                    bool blocked = NavMesh.Raycast(na.position, nb.position, out NavMeshHit edge, NavMesh.AllAreas);
                    path += blocked ? $"; the straight line stops at {edge.position - o} (plan), {edge.distance:0.00} m from side A" : "; the straight line is open";
                    if (hitDoor)
                    {
                        var toDoor = new NavMeshPath();
                        NavMesh.CalculatePath(na.position, nd.position, NavMesh.AllAreas, toDoor);
                        float l2 = 0f;
                        for (int i = 1; i < toDoor.corners.Length; i++) l2 += Vector3.Distance(toDoor.corners[i - 1], toDoor.corners[i]);
                        path += $"; side A to the door {toDoor.status} {l2:0.0} m";
                    }
                }
                Debug.Log($"[DoorwayCheck] {d.name}: door {door}; mesh on side A {(hitA ? na.position.ToString() : "NONE")}, side B {(hitB ? nb.position.ToString() : "NONE")}, " +
                          $"in the door {(hitDoor ? nd.position.ToString() : "NONE within 0.5 m")}; path {path}");
                Vector3 side = Vector3.Cross(Vector3.up, across);
                var box = new Vector3(Mathf.Abs(side.x) * 1f + Mathf.Abs(across.x) * 0.6f, 1.1f, Mathf.Abs(side.z) * 1f + Mathf.Abs(across.z) * 0.6f);
                foreach (Collider c in Physics.OverlapBox(door + Vector3.up * 1.15f, box, Quaternion.identity, ~0, QueryTriggerInteraction.Collide))
                {
                    Room room = c.GetComponentInParent<Room>(true);
                    if (verbose) Debug.Log($"[DoorwayCheck]   collider {c.name} ({c.GetType().Name}, layer {LayerMask.LayerToName(c.gameObject.layer)}, trigger {c.isTrigger}, " +
                              $"room {(room != null ? room.id : "-")}, bounds {c.bounds.min - o} to {c.bounds.max - o}) {Path(c.transform)}");
                }
                foreach (NavMeshObstacle ob in Object.FindObjectsByType<NavMeshObstacle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (Vector3.Distance(ob.transform.position, door) < 2.5f)
                        Debug.Log($"[DoorwayCheck]   obstacle {ob.name} carve {ob.carving} enabled {ob.enabled && ob.gameObject.activeInHierarchy} at {ob.transform.position - o} size {ob.size} {Path(ob.transform)}");
            }
            // The strip of the gallery in front of its south door (round 549: the mesh stopped between z 0 and z 1 there).
            var strip = new Bounds(o + new Vector3(8f, 1.05f, 0.9f), new Vector3(3.2f, 1.9f, 1.8f));
            foreach (Collider c in Physics.OverlapBox(strip.center, strip.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                Debug.Log($"[DoorwayCheck] strip collider {c.name} ({c.GetType().Name}, layer {LayerMask.LayerToName(c.gameObject.layer)}, enabled {c.enabled}, " +
                          $"bounds {c.bounds.min - o} to {c.bounds.max - o}) {Path(c.transform)}");
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.bounds.Intersects(strip) && r.bounds.size.y < 3f)
                    Debug.Log($"[DoorwayCheck] strip renderer {r.name} bounds {r.bounds.min - o} to {r.bounds.max - o} {Path(r.transform)}");
            for (float z = 0.1f; z <= 1.6f; z += 0.25f)
            {
                bool on = NavMesh.SamplePosition(o + new Vector3(8f, 0.1f, z), out NavMeshHit h, 0.2f, NavMesh.AllAreas);
                Debug.Log($"[DoorwayCheck] strip mesh at plan (8, {z:0.00}): {(on ? (h.position - o).ToString() : "none within 0.2 m")}");
            }
            Debug.Log("[DoorwayCheck] done");
        }

        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
    }
}
#endif
