using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Rendering
{
    /// <summary>
    /// The mirror of W4, the old Silent Hill way (round 290, Bruno: "the old Silent Hill method, a mirrored copy of the room
    /// behind a glass"). This object stands on the mirror plane with a scale of -1 across it. The editor build puts a copy of the
    /// room under it (Act1Art.Mirror), so the copy is the room seen in the glass. At run time this script adds the double of
    /// Lucy: a copy of her model (the same meshes, materials and bones, no scripts) whose bones copy hers every frame, so the
    /// double moves as her reflection. DEMO_PLAN §4: the mirror shows the Crown for the first time (it is part of her model).
    /// The double shows only while she is in the room (roomRect: x0, z0, x1, z1). The copied lamps follow the real ones (a
    /// broken lamp is dark in the glass too). The glass room draws only while the camera is in the room (Show).
    /// </summary>
    public sealed class MirrorDouble : MonoBehaviour
    {
        public Vector4 roomRect;
        public Light[] realLights = new Light[0];
        public Light[] glassLights = new Light[0];

        private Transform player, model, copy;
        private readonly List<(Transform src, Transform dst)> pairs = new List<(Transform, Transform)>();

        /// <summary>True while the double shows (for the bot and the tests).</summary>
        public bool Showing => copy != null && copy.gameObject.activeSelf;

        private Renderer[] glassRenderers;
        private bool? shown;

        /// <summary>
        /// The room behind the glass overlaps the floor next to W4 (W3 stands there). It draws only while the camera is in W4: the
        /// fixed cameras of the room are inside it, so the main camera's place says which room the frame shows.
        /// </summary>
        private void Show()
        {
            Camera view = Camera.main;
            bool want = view != null && Inside(view.transform.position, 0.2f);
            if (shown == want) return;
            shown = want;
            if (glassRenderers == null) glassRenderers = GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in glassRenderers) if (r != null) r.enabled = want;
            foreach (Light l in glassLights) if (l != null) l.gameObject.SetActive(want);
        }

        private bool Inside(Vector3 p, float margin) => p.x >= roomRect.x - margin && p.x <= roomRect.z + margin && p.z >= roomRect.y - margin && p.z <= roomRect.w + margin;

        private void LateUpdate()
        {
            Show();
            for (int i = 0; i < realLights.Length && i < glassLights.Length; i++)
                if (realLights[i] != null && glassLights[i] != null)
                {
                    glassLights[i].enabled = realLights[i].enabled && realLights[i].gameObject.activeInHierarchy;
                    glassLights[i].intensity = realLights[i].intensity;
                }
            if (player == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p == null) return;
                player = p.transform;
            }
            Vector3 at = player.position;
            bool inside = Inside(at, 0f) && shown == true;
            Animator animator = player.GetComponentInChildren<Animator>();
            Transform now = animator != null ? animator.transform : null;
            if (!inside || now == null)
            {
                if (copy != null) copy.gameObject.SetActive(false);
                return;
            }
            if (copy == null || now != model) Build(now);
            copy.gameObject.SetActive(true);
            // The root: her model's place relative to the plane; the -1 scale of this object turns it into the reflection.
            copy.localPosition = model.position - transform.position; // this object has no turn, only the -1 scale across the plane
            copy.localRotation = model.rotation;
            copy.localScale = model.lossyScale;
            foreach ((Transform src, Transform dst) in pairs)
            {
                dst.localPosition = src.localPosition;
                dst.localRotation = src.localRotation;
                dst.localScale = src.localScale;
            }
        }

        /// <summary>The double: the transform tree of her model, and each renderer on the copied bones. No script, no collider.</summary>
        private void Build(Transform source)
        {
            if (copy != null) Destroy(copy.gameObject);
            pairs.Clear();
            model = source;
            var map = new Dictionary<Transform, Transform>();
            copy = Clone(source, transform, map);
            copy.name = "Lucy_Double";
            foreach (KeyValuePair<Transform, Transform> pair in map)
            {
                Transform src = pair.Key, dst = pair.Value;
                if (src != source) pairs.Add((src, dst));
                if (src.TryGetComponent(out SkinnedMeshRenderer skin))
                {
                    var s = dst.gameObject.AddComponent<SkinnedMeshRenderer>();
                    s.sharedMesh = skin.sharedMesh;
                    s.sharedMaterials = skin.sharedMaterials;
                    var bones = new Transform[skin.bones.Length];
                    for (int i = 0; i < bones.Length; i++) bones[i] = skin.bones[i] != null && map.TryGetValue(skin.bones[i], out Transform b) ? b : null;
                    s.bones = bones;
                    s.rootBone = skin.rootBone != null && map.TryGetValue(skin.rootBone, out Transform rb) ? rb : null;
                    s.updateWhenOffscreen = true;
                    s.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    s.enabled = skin.enabled;
                }
                else if (src.TryGetComponent(out MeshRenderer mr) && src.TryGetComponent(out MeshFilter mf))
                {
                    dst.gameObject.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    var r = dst.gameObject.AddComponent<MeshRenderer>();
                    r.sharedMaterials = mr.sharedMaterials;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.enabled = mr.enabled;
                }
            }
        }

        private static Transform Clone(Transform src, Transform parent, Dictionary<Transform, Transform> map)
        {
            var go = new GameObject(src.name);
            go.layer = src.gameObject.layer;
            go.SetActive(src.gameObject.activeSelf);
            Transform t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = src.localPosition;
            t.localRotation = src.localRotation;
            t.localScale = src.localScale;
            map[src] = t;
            foreach (Transform c in src) Clone(c, t, map);
            return t;
        }
    }
}
