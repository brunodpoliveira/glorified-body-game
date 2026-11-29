using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Destruction
{
    /// <summary>
    /// The settled debris of a prop drawn as one mesh (round 477: a wrecked G18 drew 1,600 draws, 700 with the debris hidden). When a piece
    /// of a broken prop settles (DebrisPiece freezes), it joins its prop's group; half a second after the last one settled, the group
    /// builds one mesh for each material of its pieces (Mesh.CombineMeshes, in the prop's space) and the merged pieces stop drawing
    /// (forceRenderingOff: the room cull keeps its own switch, Renderer.enabled, so it never brings a piece back over the merged mesh).
    /// RoomTracker adopts the merged renderer into the prop's room, so it hides with the room. A piece that flies again draws again,
    /// and its group builds again. Only readable meshes merge (the pieces the game makes are); the others draw as before.
    /// </summary>
    public sealed class DebrisMerge : MonoBehaviour
    {
        private const float Wait = 0.5f;

        private sealed class Group
        {
            public Breakable owner;
            public readonly List<DebrisPiece> pieces = new List<DebrisPiece>();
            public readonly List<GameObject> merged = new List<GameObject>();
            public float due = -1f;
        }

        private static DebrisMerge runner;
        private static readonly Dictionary<Breakable, Group> groups = new Dictionary<Breakable, Group>();
        private static readonly List<Group> due = new List<Group>();
        private float next;

        /// <summary>Merged meshes built (the tests).</summary>
        public static int Built { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            runner = null;
            groups.Clear();
            due.Clear();
            Built = 0;
        }

        /// <summary>A piece settled.</summary>
        public static void Settled(DebrisPiece piece)
        {
            if (piece == null || piece.Owner == null) return;
            if (!groups.TryGetValue(piece.Owner, out Group g)) groups[piece.Owner] = g = new Group { owner = piece.Owner };
            if (!g.pieces.Contains(piece)) g.pieces.Add(piece);
            g.due = Time.time + Wait;
            Ensure();
        }

        /// <summary>A piece flies again: it draws again, and its group builds without it.</summary>
        public static void Woken(DebrisPiece piece)
        {
            if (piece == null) return;
            if (piece.TryGetComponent(out Renderer r)) r.forceRenderingOff = false;
            if (piece.Owner == null || !groups.TryGetValue(piece.Owner, out Group g)) return;
            if (!g.pieces.Remove(piece)) return;
            g.due = Time.time + Wait;
            Ensure();
        }

        private static void Ensure()
        {
            if (runner != null) return;
            runner = new GameObject("[DebrisMerge]").AddComponent<DebrisMerge>(); // in the scene: it goes with the level
        }

        private void Update()
        {
            if (Time.time < next) return;
            next = Time.time + 0.25f;
            due.Clear();
            foreach (Group g in groups.Values) if (g.due >= 0f && Time.time >= g.due) due.Add(g);
            foreach (Group g in due)
            {
                g.due = -1f;
                if (g.owner == null) { groups.Remove(g.owner); continue; }
                Build(g);
            }
        }

        private void OnDestroy()
        {
            if (runner == this) { runner = null; groups.Clear(); }
        }

        private static readonly List<CombineInstance> parts = new List<CombineInstance>();

        private static void Build(Group g)
        {
            foreach (GameObject m in g.merged)
            {
                if (m == null) continue;
                // Round 545: the merged mesh goes with its object (each rebuild left the old one in memory to the next level).
                if (m.TryGetComponent(out MeshFilter f) && f.sharedMesh != null) Destroy(f.sharedMesh);
                Destroy(m);
            }
            g.merged.Clear();
            g.pieces.RemoveAll(p => p == null);
            Transform space = g.owner.transform;
            Matrix4x4 toOwner = space.worldToLocalMatrix;
            var byMaterial = new Dictionary<(Material mat, bool shadow), List<(DebrisPiece piece, MeshRenderer r, Mesh mesh)>>();
            foreach (DebrisPiece p in g.pieces)
            {
                if (!p.Settled || !p.TryGetComponent(out MeshRenderer r) || !p.TryGetComponent(out MeshFilter f)) continue;
                Mesh mesh = f.sharedMesh;
                if (mesh == null || !mesh.isReadable || r.sharedMaterial == null || !p.gameObject.activeInHierarchy) continue;
                var key = (r.sharedMaterial, r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off);
                if (!byMaterial.TryGetValue(key, out var list)) byMaterial[key] = list = new List<(DebrisPiece, MeshRenderer, Mesh)>();
                list.Add((p, r, mesh));
            }
            foreach (KeyValuePair<(Material mat, bool shadow), List<(DebrisPiece piece, MeshRenderer r, Mesh mesh)>> pair in byMaterial)
            {
                if (pair.Value.Count < 2) continue; // one piece gains nothing
                parts.Clear();
                int verts = 0;
                foreach ((DebrisPiece piece, MeshRenderer r, Mesh mesh) in pair.Value)
                {
                    parts.Add(new CombineInstance { mesh = mesh, transform = toOwner * piece.transform.localToWorldMatrix });
                    verts += mesh.vertexCount;
                }
                var combined = new Mesh { name = "debris_" + g.owner.name };
                if (verts > 65000) combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                combined.CombineMeshes(parts.ToArray(), true, true);
                var go = new GameObject("MergedDebris");
                go.layer = pair.Value[0].piece.gameObject.layer;
                go.transform.SetParent(space, false);
                go.AddComponent<MeshFilter>().sharedMesh = combined;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = pair.Key.mat;
                mr.shadowCastingMode = pair.Key.shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach ((DebrisPiece piece, MeshRenderer r, Mesh mesh) in pair.Value) r.forceRenderingOff = true;
                g.merged.Add(go);
                GlorifiedBody.Rooms.RoomTracker.Instance?.Adopt(mr);
                Built++;
            }
        }
    }
}
