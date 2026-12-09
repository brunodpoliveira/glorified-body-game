#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using GlorifiedBody.Enemy;

namespace GlorifiedBody.Editor.Characters
{
    /// <summary>
    /// The eyes of the cryo hybrid (round 642, face v3; round 650, Bruno: "Approve, add sprites"), on the prefab that
    /// CreateCharacterAssets.BuildHybrid builds:
    /// 1. Her material takes Models/cryo_hybrid_emission.png (tools/characters_basecolor.py writes it from the emissive map of the
    ///    v3 game file) as _EmissionMap, with _EMISSION on and an HDR white _EmissionColor; HybridEyes gives black out of W16 (a
    ///    property block). No baked light comes from it.
    /// 2. The two eyes are found from the same map: the vertices whose UV is bright in it, at the bind pose, in the head bone's
    ///    space, split in two along their longest spread. An anchor goes on the head bone at each eye, and a glow sprite under it
    ///    (a quad, GB/EyeGlow, Characters/Materials/cryo_hybrid_eyeglow.mat). No Light component (round 452).
    /// 3. HybridEyes on the root holds the renderers, the anchors and the sprites.
    /// </summary>
    public static class HybridEyesSetup
    {
        public const string Class = "cryo_hybrid";
        public const string GlowMaterialPath = CreateCharacterAssets.MaterialsFolder + "/cryo_hybrid_eyeglow.mat";
        /// <summary>The width of a glow sprite in the world (m): the eyes are about 0.1 m apart on her 2.2 m.</summary>
        public const float SpriteSize = 0.09f;
        public const float Threshold = 0.5f;
        /// <summary>The HDR intensity of the emission map's white (round 642: about 2 to 4).</summary>
        public const float Glow = 3f;

        public static string EmissionPath => $"{CreateCharacterAssets.ModelsFolder}/{Class}_emission.png";

        /// <summary>The emission map on her material: on, HDR white x Glow (HybridEyes gives black out of W16).</summary>
        public static void SetupMaterial(Material material)
        {
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(EmissionPath);
            if (map == null) { Debug.LogError($"[HybridEyesSetup] no {EmissionPath} (tools/characters.sh {Class})"); return; }
            material.SetTexture("_EmissionMap", map);
            // The colour is not black: URP turns _EMISSION off on a black emission colour when it checks the material (2026-12-08).
            // A property block can not turn a keyword on, so the material keeps the glow and HybridEyes gives black out of W16.
            material.SetColor("_EmissionColor", Color.white * Glow);
            material.EnableKeyword("_EMISSION");
            // BakedEmissive, or URP drops _EMISSION later (T38, BuiltProps). She is a moving figure: nothing bakes light from her.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(material);
        }

        public static Material GlowMaterial()
        {
            Shader shader = Shader.Find("GB/EyeGlow");
            if (shader == null) { Debug.LogError("[HybridEyesSetup] no shader GB/EyeGlow (Assets/_Game/Shaders/GB_EyeGlow.shader)"); return null; }
            var m = AssetDatabase.LoadAssetAtPath<Material>(GlowMaterialPath);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, GlowMaterialPath); }
            m.shader = shader;
            m.SetColor("_Color", new Color(0.42f, 0.24f, 1.0f, 1f));
            m.SetColor("_Core", new Color(0.92f, 0.86f, 1.0f, 1f));
            m.SetFloat("_Intensity", 3f);
            m.SetFloat("_CoreSize", 0.28f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The anchors, the sprites and HybridEyes on the prefab contents (the root of the prefab).</summary>
        public static void Apply(GameObject contents)
        {
            Animator animator = contents.GetComponentInChildren<Animator>();
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            SkinnedMeshRenderer skin = contents.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(s => s.sharedMesh != null ? s.sharedMesh.vertexCount : 0).FirstOrDefault();
            if (head == null || skin == null || skin.sharedMesh == null) { Debug.LogError("[HybridEyesSetup] no head bone or no skinned mesh"); return; }
            int hb = System.Array.IndexOf(skin.bones, head);
            if (hb < 0) { Debug.LogError("[HybridEyesSetup] the head bone is not a bone of the mesh"); return; }
            if (!File.Exists(EmissionPath)) { Debug.LogError($"[HybridEyesSetup] no {EmissionPath}"); return; }
            var map = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            map.LoadImage(File.ReadAllBytes(EmissionPath));
            Mesh mesh = skin.sharedMesh;
            Vector3[] v = mesh.vertices; Vector2[] uv = mesh.uv; Matrix4x4 bind = mesh.bindposes[hb];
            var pts = new List<Vector3>(); var wts = new List<float>();
            for (int i = 0; i < v.Length && i < uv.Length; i++)
            {
                Color c = map.GetPixelBilinear(uv[i].x, uv[i].y);
                float w = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                if (w < Threshold) continue;
                pts.Add(bind.MultiplyPoint3x4(v[i])); wts.Add(w);
            }
            Object.DestroyImmediate(map);
            if (pts.Count < 2) { Debug.LogError($"[HybridEyesSetup] only {pts.Count} bright vertices in the emission map"); return; }
            // Two eyes: two clusters (2-means), seeded with the point farthest from the middle and the point farthest from that one.
            // (The bind-pose head space is small: a covariance in floats fell under Unity's normalize limit, 2026-12-08.)
            Vector3 mean = Vector3.zero;
            foreach (Vector3 p in pts) mean += p;
            mean /= pts.Count;
            Vector3 c0 = pts.OrderByDescending(p => (p - mean).sqrMagnitude).First();
            Vector3 c1 = pts.OrderByDescending(p => (p - c0).sqrMagnitude).First();
            float w0 = 0f, w1 = 0f;
            for (int it = 0; it < 20; it++)
            {
                Vector3 s0 = Vector3.zero, s1 = Vector3.zero; w0 = 0f; w1 = 0f;
                for (int i = 0; i < pts.Count; i++)
                {
                    if ((pts[i] - c0).sqrMagnitude <= (pts[i] - c1).sqrMagnitude) { s0 += pts[i] * wts[i]; w0 += wts[i]; }
                    else { s1 += pts[i] * wts[i]; w1 += wts[i]; }
                }
                if (w0 <= 0f || w1 <= 0f) break;
                c0 = s0 / w0; c1 = s1 / w1;
            }
            if (w0 <= 0f || w1 <= 0f) { Debug.LogError("[HybridEyesSetup] the bright vertices do not split in two"); return; }
            Material glow = GlowMaterial();
            Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            int layer = contents.layer;
            var anchors = new Transform[2]; var sprites = new Transform[2];
            Vector3[] at = { c0, c1 };
            for (int k = 0; k < 2; k++)
            {
                string side = k == 0 ? "A" : "B";
                Transform old = head.Find($"Eye_{side}_Anchor");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var anchor = new GameObject($"Eye_{side}_Anchor") { layer = layer };
                anchor.transform.SetParent(head, false);
                anchor.transform.localPosition = at[k];
                anchor.transform.localRotation = Quaternion.identity;
                var sprite = new GameObject($"Eye_{side}_Glow") { layer = layer };
                sprite.transform.SetParent(anchor.transform, false);
                Vector3 ls = head.lossyScale;
                sprite.transform.localScale = Vector3.one * (SpriteSize / Mathf.Max(1e-4f, (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f));
                sprite.AddComponent<MeshFilter>().sharedMesh = quad;
                var mr = sprite.AddComponent<MeshRenderer>();
                mr.sharedMaterial = glow;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                mr.allowOcclusionWhenDynamic = false;
                sprite.SetActive(false); // HybridEyes turns it on in W16
                anchors[k] = anchor.transform; sprites[k] = sprite.transform;
            }
            HybridEyes eyes = contents.GetComponent<HybridEyes>() ?? contents.AddComponent<HybridEyes>();
            eyes.body = contents.GetComponentsInChildren<SkinnedMeshRenderer>().Cast<Renderer>().ToArray();
            eyes.anchors = anchors; eyes.sprites = sprites;
            eyes.emission = Glow;
            float apart = Vector3.Distance(head.TransformPoint(c0), head.TransformPoint(c1));
            Debug.Log($"[HybridEyesSetup] {pts.Count} bright vertices ({w0:0.0} and {w1:0.0} of weight); the eyes at {head.TransformPoint(c0).ToString("F3")} and {head.TransformPoint(c1).ToString("F3")} " +
                      $"(the prefab at rest), {apart:0.000} m apart; the head bone at {head.position.ToString("F3")}; sprites {SpriteSize:0.00} m");
        }
    }
}
#endif
