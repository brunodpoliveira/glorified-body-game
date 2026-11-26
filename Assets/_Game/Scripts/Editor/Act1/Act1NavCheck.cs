#if UNITY_EDITOR
using System.Linq;
using GlorifiedBody.Rooms;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>A NavMesh path check of one room of the saved Act1 (round 399 test triage): from each doorway to the middle, and what stands on the line. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1NavCheck.Run -gbRooms U1</summary>
    public static class Act1NavCheck
    {
        public static void Run()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int k = System.Array.IndexOf(args, "-gbRooms");
            string[] ids = k >= 0 ? args[k + 1].Split(',') : new[] { "U1" };
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            int w = System.Array.IndexOf(args, "-gbWhat");
            if (w >= 0)
                foreach (string path in args[w + 1].Split(','))
                {
                    Transform t = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => (x.parent != null ? x.parent.name + "/" : "") + x.name == path);
                    if (t == null) { Debug.Log("[NavCheck] no " + path); continue; }
                    Debug.Log($"[NavCheck] {path} at {t.position} forward {t.forward}");
                    foreach (Collider c in Physics.OverlapSphere(t.position, 0.25f, ~0, QueryTriggerInteraction.Ignore))
                        Debug.Log($"[NavCheck]    touches {c.name} ({c.GetType().Name}) under {(c.transform.parent != null ? c.transform.parent.name : "-")}/{(c.transform.parent != null && c.transform.parent.parent != null ? c.transform.parent.parent.name : "-")}, bounds {c.bounds.center} {c.bounds.size}");
                }
            foreach (string id in ids)
            {
                Room room = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == id);
                Vector3 mid = new Vector3(room.Centre.x, room.BaseY, room.Centre.z);
                bool m = NavMesh.SamplePosition(mid, out NavMeshHit mh, 2f, NavMesh.AllAreas);
                Debug.Log($"[NavCheck] {id}: middle {mid} on the mesh {m} at {mh.position}");
                foreach (Room.Exit e in room.exits)
                {
                    Vector3 door = room.transform.position + e.mouth - e.outward * 0.6f;
                    bool d = NavMesh.SamplePosition(door, out NavMeshHit dh, 1.5f, NavMesh.AllAreas);
                    var path = new NavMeshPath();
                    bool ok = d && m && NavMesh.CalculatePath(dh.position, mh.position, NavMesh.AllAreas, path);
                    Debug.Log($"[NavCheck] {id}: from the door to {e.to} at {door}: sampled {d} at {dh.position}, path {ok} {path.status}, corners {path.corners.Length}");
                    foreach (Collider c in Physics.OverlapCapsule(door + Vector3.up * 0.3f, mid + Vector3.up * 0.3f, 0.35f, ~0, QueryTriggerInteraction.Ignore))
                        Debug.Log($"[NavCheck]    on the line: {c.name} ({c.GetType().Name}) under {(c.transform.parent != null ? c.transform.parent.name : "-")}, bounds {c.bounds.center} {c.bounds.size}");
                }
            }
        }
    }
}
#endif
