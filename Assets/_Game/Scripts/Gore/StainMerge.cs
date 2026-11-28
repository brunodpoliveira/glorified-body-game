using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Rooms;

namespace GlorifiedBody.Gore
{
    /// <summary>
    /// The blood that stays, drawn as one mesh for each room and material (round 483, Bruno: "The blood pools, decals etc are meant to
    /// stay in same as the destroyed debris etc. They can be baked or set to static after a set time"). Each floor stain, wall stain and
    /// body pool is a quad of its own (FloorStains, BodyBloodPool): up to 1,500 draws, and the room cull did not know them, so the blood of
    /// a hidden room drew too. When the blood of a room is still for a second (four seconds at most in a long fight), its stains build
    /// one mesh for each material under the Room (Mesh.CombineMeshes), the stains stop drawing (forceRenderingOff) and RoomTracker adopts
    /// the mesh, so it hides with its room. The stain objects stay: the save reads them (RoomGore), and the cap of FloorStains removes the
    /// oldest, which builds the group again. A stain outside every room draws as before.
    /// </summary>
    public sealed class StainMerge : MonoBehaviour
    {
        private const float Wait = 1f;     // s of quiet before a group builds
        private const float MaxWait = 4f;  // s after the first new stain: a long fight still builds

        private sealed class Group
        {
            public Room room;
            public Material material;
            public readonly List<Renderer> members = new List<Renderer>();
            public GameObject merged;
            public float due = -1f, first = -1f;
        }

        private static StainMerge runner;
        private static readonly Dictionary<(Room, Material), Group> groups = new Dictionary<(Room, Material), Group>();
        private static readonly Dictionary<Renderer, Group> groupOf = new Dictionary<Renderer, Group>();
        private static readonly List<Group> due = new List<Group>();
        private static readonly List<CombineInstance> parts = new List<CombineInstance>();
        private float next, nextSweep;

        /// <summary>Merged meshes now (the tests).</summary>
        public static int Meshes { get; private set; }
        /// <summary>Stains drawn by a merged mesh now (the tests).</summary>
        public static int Merged
        {
            get { int n = 0; foreach (Group g in groups.Values) if (g.merged != null) n += CountOn(g); return n; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            runner = null;
            groups.Clear();
            groupOf.Clear();
            due.Clear();
            Meshes = 0;
        }

        /// <summary>A stain is laid (or a pool is at its full size): it joins its room's group.</summary>
        public static void Add(GameObject stain)
        {
            if (stain == null || !stain.TryGetComponent(out Renderer r) || r.sharedMaterial == null || groupOf.ContainsKey(r)) return;
            // The side the stain faces (a quad faces along -forward): a wall stain belongs to the room in front of the wall.
            Transform t = stain.transform;
            Room room = Room.At(t.position - t.forward * 0.1f) ?? Room.At(t.position + Vector3.up * 0.1f);
            if (room == null) return;
            var key = (room, r.sharedMaterial);
            if (!groups.TryGetValue(key, out Group g)) groups[key] = g = new Group { room = room, material = r.sharedMaterial };
            g.members.Add(r);
            groupOf[r] = g;
            Touch(g);
        }

        /// <summary>A stain goes (the cap of FloorStains): its group builds again without it.</summary>
        public static void Gone(GameObject stain)
        {
            if (stain == null || !stain.TryGetComponent(out Renderer r) || !groupOf.TryGetValue(r, out Group g)) return;
            groupOf.Remove(r);
            g.members.Remove(r);
            Touch(g);
        }

        private static void Touch(Group g)
        {
            float now = Time.time;
            if (g.first < 0f) g.first = now;
            g.due = Mathf.Min(now + Wait, g.first + MaxWait);
            if (runner == null) runner = new GameObject("[StainMerge]").AddComponent<StainMerge>(); // in the scene: it goes with the level
        }

        private void Update()
        {
            float now = Time.time;
            if (now >= nextSweep)
            {
                // A stain that other code destroyed: its group builds again (a merged mesh must not draw blood that is gone).
                nextSweep = now + 2f;
                foreach (Group g in groups.Values)
                    if (g.members.Exists(m => m == null)) Touch(g);
            }
            if (now < next) return;
            next = now + 0.25f;
            due.Clear();
            foreach (Group g in groups.Values) if (g.due >= 0f && now >= g.due) due.Add(g);
            foreach (Group g in due)
            {
                g.due = -1f;
                g.first = -1f;
                Build(g);
            }
        }

        private void OnDestroy()
        {
            if (runner != this) return;
            runner = null;
            groups.Clear();
            groupOf.Clear();
            Meshes = 0;
        }

        private static void Build(Group g)
        {
            if (g.merged != null) { Destroy(g.merged.GetComponent<MeshFilter>().sharedMesh); Destroy(g.merged); Meshes--; }
            g.merged = null;
            for (int i = g.members.Count - 1; i >= 0; i--) if (g.members[i] == null) g.members.RemoveAt(i);
            if (g.room == null) { foreach (Renderer r in g.members) groupOf.Remove(r); groups.Remove((g.room, g.material)); return; }

            parts.Clear();
            int verts = 0;
            Matrix4x4 toRoom = g.room.transform.worldToLocalMatrix;
            foreach (Renderer r in g.members)
            {
                if (!r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null || !f.sharedMesh.isReadable) continue;
                parts.Add(new CombineInstance { mesh = f.sharedMesh, transform = toRoom * r.transform.localToWorldMatrix });
                verts += f.sharedMesh.vertexCount;
            }
            if (parts.Count < 2)
            {
                foreach (Renderer r in g.members) r.forceRenderingOff = false; // one stain gains nothing: it draws itself
                return;
            }

            // The lay order stays (CombineMeshes keeps it): a newer stain draws over an older one, as before.
            var mesh = new Mesh { name = "blood_" + g.room.id };
            if (verts > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.CombineMeshes(parts.ToArray(), true, true);
            var go = new GameObject("MergedBlood");
            go.layer = g.members[0].gameObject.layer;
            go.transform.SetParent(g.room.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = g.material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            foreach (Renderer r in g.members)
                if (r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null && f.sharedMesh.isReadable) r.forceRenderingOff = true;
            g.merged = go;
            Meshes++;
            RoomTracker.Instance?.Adopt(mr);
        }

        private static int CountOn(Group g)
        {
            int n = 0;
            foreach (Renderer r in g.members) if (r != null && r.forceRenderingOff) n++;
            return n;
        }
    }
}
