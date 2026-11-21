using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using GlorifiedBody.Characters;
using GlorifiedBody.Editor.Characters;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// Lucy's heavy armour (T63, round 368; tools/heavy_armour.sh, HeavyArmourAssets.Build): the prefab stands 2.7 m on its
    /// feet facing +z, the base, the power pack and the 21 slabs are separate meshes (each slab its own child with its origin
    /// at its centre, so it can fall off on its own, round 355), no mesh is inside out (the four mirrored copies of round
    /// 367), the counts stay in the player budget, and nothing hooks it into the game yet.
    /// </summary>
    public class HeavyArmourImportTests
    {
        private static GameObject Prefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeavyArmourAssets.PrefabPath);
            Assert.IsNotNull(prefab, HeavyArmourAssets.PrefabPath + " (HeavyArmourAssets.Build)");
            return prefab;
        }

        /// <summary>A part: its transform and its mesh (a MeshFilter, or the skinned base of the rigged suit).</summary>
        private sealed class Part
        {
            public string name;
            public Transform transform;
            public Mesh sharedMesh;
        }

        private static Dictionary<string, Part> Parts(GameObject prefab)
        {
            var parts = new Dictionary<string, Part>();
            foreach (MeshFilter f in prefab.GetComponentsInChildren<MeshFilter>(true))
                parts[f.name] = new Part { name = f.name, transform = f.transform, sharedMesh = f.sharedMesh };
            foreach (SkinnedMeshRenderer r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                parts[r.name] = new Part { name = r.name, transform = r.transform, sharedMesh = r.sharedMesh };
            return parts;
        }

        private static Bounds WorldBounds(GameObject prefab)
        {
            Bounds? b = null;
            foreach (Part f in Parts(prefab).Values)
            {
                foreach (Vector3 v in f.sharedMesh.vertices)
                {
                    Vector3 w = f.transform.TransformPoint(v);
                    if (b == null) b = new Bounds(w, Vector3.zero);
                    else { Bounds x = b.Value; x.Encapsulate(w); b = x; }
                }
            }
            return b.Value;
        }

        private static int Tris(Mesh m) => m.triangles.Length / 3;

        [Test]
        public void TheSuit_Stands2_7mOnItsFeet_FacingPlusZ()
        {
            GameObject prefab = Prefab();
            Bounds b = WorldBounds(prefab);
            Debug.Log($"[HeavyArmourTests] bounds min {b.min:F3} max {b.max:F3} size {b.size:F3}");
            Assert.That(b.size.y, Is.InRange(2.6f, 2.8f), "the height (T63: 2.7 m)");
            Assert.That(b.min.y, Is.InRange(-0.02f, 0.02f), "the feet on the root");
            Assert.That(Mathf.Abs(b.center.x), Is.LessThan(0.05f), "centred on x");
            Dictionary<string, Part> parts = Parts(prefab);
            // The chest blade is on the front, the power pack on the back: the front at +z (the Unity character forward).
            float chest = parts["slab_01_chest_blade"].transform.position.z, pack = parts["power_pack"].transform.position.z;
            Debug.Log($"[HeavyArmourTests] chest blade z {chest:F3}, power pack z {pack:F3}");
            Assert.Greater(chest, 0.2f);
            Assert.Less(pack, -0.2f);
            // The suit's left (slab_03_shoulder_L) is on its left side: -x when it faces +z.
            Assert.Less(parts["slab_03_shoulder_L"].transform.position.x, -0.3f);
        }

        [Test]
        public void EverySlab_IsItsOwnChild_InTheFallOffOrder_WithItsOriginAtItsCentre()
        {
            GameObject prefab = Prefab();
            HeavyArmourAssets.SlabFile file = HeavyArmourAssets.ReadSlabs();
            Assert.IsNotNull(file, HeavyArmourAssets.SlabsJsonPath);
            Assert.AreEqual(21, file.slabs.Length, "14 canon slabs (round 362) and Bruno's 7 copies (round 367)");
            Dictionary<string, Part> parts = Parts(prefab);
            Assert.IsTrue(parts.ContainsKey("heavy_armour_base"), "the base");
            Assert.IsTrue(parts.ContainsKey("power_pack"), "the power pack (round 368)");
            Assert.AreEqual(23, parts.Count, "the base, the pack, 21 slabs: " + string.Join(", ", parts.Keys));
            for (int i = 0; i < file.slabs.Length; i++)
            {
                HeavyArmourAssets.SlabRecord s = file.slabs[i];
                Assert.AreEqual(i + 1, s.order);
                StringAssert.StartsWith($"slab_{i + 1:00}_", s.name);
                Assert.IsTrue(parts.TryGetValue(s.name, out Part f), s.name + " in the prefab");
                Assert.AreNotSame(parts["heavy_armour_base"].transform, f.transform.parent, s.name + " is not under the base");
                Assert.AreEqual(0, f.transform.childCount, s.name + " carries nothing");
                Vector3 c = f.sharedMesh.bounds.center;
                Assert.Less(c.magnitude, 0.06f, $"{s.name}: the mesh centre {c:F3} is near its origin");
                Vector3 scale = f.transform.lossyScale;
                Assert.IsTrue(scale.x > 0f && scale.y > 0f && scale.z > 0f, $"{s.name}: no mirror in the transform ({scale})");
                // The FBX import drops degenerate triangles (the visor: 216 in Blender, 210 in Unity): within 5 %.
                Assert.That(Tris(f.sharedMesh), Is.InRange(s.tris * 0.95f, s.tris), s.name + " triangles as the json says");
            }
        }

        /// <summary>
        /// A mesh is inside out when its triangles wind against its normals or point into the body. For every part: the
        /// winding normal (Unity: cross(b - a, c - a)) agrees with the vertex normals, and points away from the centre.
        /// </summary>
        [Test]
        public void NoPart_IsInsideOut()
        {
            foreach (Part f in Parts(Prefab()).Values)
            {
                Mesh m = f.sharedMesh;
                Vector3[] v = m.vertices, n = m.normals;
                int[] t = m.triangles;
                Vector3 centre = m.bounds.center;
                double agree = 0, outward = 0, area = 0;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                    Vector3 cross = Vector3.Cross(b - a, c - a);
                    float w = cross.magnitude;
                    if (w < 1e-12f) continue;
                    Vector3 fn = cross / w;
                    Vector3 vn = (n[t[i]] + n[t[i + 1]] + n[t[i + 2]]).normalized;
                    area += w;
                    if (Vector3.Dot(fn, vn) > 0f) agree += w;
                    if (Vector3.Dot(fn, (a + b + c) / 3f - centre) > 0f) outward += w;
                }
                double agreeShare = agree / area, outShare = outward / area;
                Debug.Log($"[HeavyArmourTests] {f.name}: {Tris(m)} tris, winding with normals {agreeShare:P1}, outward {outShare:P1}");
                Assert.Greater(agreeShare, 0.97, f.name + ": the winding follows the normals");
                Assert.Greater(outShare, 0.6, f.name + ": the faces point out of the part");
            }
        }

        [Test]
        public void TheCounts_StayInThePlayerBudget_AndTheMapsAre1024()
        {
            GameObject prefab = Prefab();
            Dictionary<string, Part> parts = Parts(prefab);
            int baseTris = Tris(parts["heavy_armour_base"].sharedMesh);
            int pack = Tris(parts["power_pack"].sharedMesh);
            int slabs = parts.Where(p => p.Key.StartsWith("slab_")).Sum(p => Tris(p.Value.sharedMesh));
            Debug.Log($"[HeavyArmourTests] base {baseTris}, pack {pack}, slabs {slabs}, total {baseTris + pack + slabs}");
            // Lucy: 18,000 and the 2,800 Crown (T27, T49). The suit: about the same.
            Assert.That(baseTris, Is.InRange(9000, 14000)); // the rig cuts the 9,000 along the joint planes
            Assert.Less(baseTris + pack + slabs, 26000);
            foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                Material m = r.sharedMaterial;
                Assert.IsNotNull(m, r.name);
                Assert.AreEqual("Universal Render Pipeline/Lit", m.shader.name, r.name);
                string want = r.name == "heavy_armour_base" ? "heavy_armour" : "heavy_armour_plates";
                Assert.AreEqual(want, m.name, r.name);
                foreach (string slot in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
                {
                    Texture tex = m.GetTexture(slot);
                    Assert.IsNotNull(tex, $"{m.name} {slot}");
                    Assert.LessOrEqual(Mathf.Max(tex.width, tex.height), HeavyArmourAssets.TextureSize, $"{m.name} {slot}");
                }
                Assert.AreEqual(LayerMask.NameToLayer("Player"), r.gameObject.layer, r.name + " on the Player layer");
            }
        }

        /// <summary>
        /// Round 369 ("rig it next, with lucy's animations"): a Humanoid of its own with Lucy's 23 bones, Lucy's controller,
        /// rigid pieces (every vertex of the base 100 % on one bone), each slab and the pack parented to a bone.
        /// </summary>
        [Test]
        public void TheRig_IsAHumanoid_WithLucysController_AndRigidPieces()
        {
            if (!HeavyArmourAssets.Rigged) Assert.Ignore("no rig yet (heavy_armour.rig.json)");
            GameObject prefab = Prefab();
            var importer = (ModelImporter)AssetImporter.GetAtPath(HeavyArmourAssets.FbxPath);
            Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType);
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(HeavyArmourAssets.FbxPath).OfType<Avatar>().FirstOrDefault();
            Assert.IsTrue(avatar != null && avatar.isValid && avatar.isHuman, "a valid Humanoid avatar");
            Animator animator = prefab.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator);
            Assert.AreSame(avatar, animator.avatar);
            Assert.IsFalse(animator.applyRootMotion);
            var lucy = AssetDatabase.LoadAssetAtPath<GameObject>(CreateCharacterAssets.PrefabsFolder + "/lucy_bare.prefab");
            Assert.IsNotNull(lucy);
            Assert.AreSame(lucy.GetComponentInChildren<Animator>().runtimeAnimatorController, animator.runtimeAnimatorController,
                "Lucy's controller (after CreateCharacterAssets.BuildAll the suit is built again)");
            // Lucy's map (HeavyArmourAssets.MapLikeLucy): her 22 human bones, no eye (Unity's own map took the visor slab as an eye).
            var lucyImporter = (ModelImporter)AssetImporter.GetAtPath(CreateCharacterAssets.ModelsFolder + "/lucy_bare.fbx");
            HumanBone[] mine = importer.humanDescription.human, hers = lucyImporter.humanDescription.human;
            Assert.AreEqual(hers.Length, mine.Length, "as many human bones as Lucy");
            foreach (HumanBone h in hers)
                Assert.IsTrue(mine.Any(m => m.humanName == h.humanName && m.boneName == h.boneName), $"{h.humanName} on {h.boneName}");
            Assert.IsNull(animator.GetBoneTransform(HumanBodyBones.RightEye), "no eye");
            foreach (HumanBodyBones bone in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Head,
                         HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
                         HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                Assert.IsNotNull(animator.GetBoneTransform(bone), bone + " is mapped");

            SkinnedMeshRenderer skin = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            Assert.AreEqual("heavy_armour_base", skin.name);
            Debug.Log($"[HeavyArmourTests] skin bones {skin.bones.Length}, vertices {skin.sharedMesh.vertexCount}");
            int soft = skin.sharedMesh.boneWeights.Count(w => w.weight0 < 0.999f);
            Assert.AreEqual(0, soft, "every vertex follows one bone (rigid pieces)");

            string rig = System.IO.File.ReadAllText(HeavyArmourAssets.RigJsonPath);
            foreach (MeshFilter f in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                Transform parent = f.transform.parent;
                StringAssert.StartsWith("mixamorig:", parent.name, f.name + " rides a bone");
                StringAssert.Contains($"\"{f.name}\": \"{parent.name}\"", rig, f.name + " on the bone of heavy_armour.rig.json");
            }
        }

        [Test]
        public void TheSuit_HasNoGameplayHookYet()
        {
            GameObject prefab = Prefab();
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CreateCharacterAssets.CatalogPath);
            if (catalog != null)
                Assert.IsFalse(catalog.entries.Any(e => e != null && (e.prefab == prefab || e.id == "heavy_armour")), "no catalog row (round 368)");
            Assert.AreEqual(0, prefab.GetComponentsInChildren<MonoBehaviour>(true).Length, "no scripts on the prefab (the Animator is not a script)");
        }
    }
}
