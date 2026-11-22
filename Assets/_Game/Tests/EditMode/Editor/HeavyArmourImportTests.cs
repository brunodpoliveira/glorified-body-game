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
            // Round 374: the suit plays its own copy of Lucy's controller (her clips, the suit's pace); her controller stays hers.
            var lucyController = lucy.GetComponentInChildren<Animator>().runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
            var suitController = animator.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
            Assert.IsNotNull(suitController);
            Assert.AreEqual(HeavyArmourAssets.SuitControllerPath, AssetDatabase.GetAssetPath(suitController), "the suit's copy");
            Assert.AreNotSame(lucyController, suitController, "not Lucy's own controller");
            foreach (float threshold in new[] { 0f, 0.5f, 1f })
            {
                Motion lucyClip = HeavyArmourMeasure.Locomotion(lucyController).children.First(c => Mathf.Approximately(c.threshold, threshold)).motion;
                Motion its = HeavyArmourMeasure.Locomotion(suitController).children.First(c => Mathf.Approximately(c.threshold, threshold)).motion;
                if (threshold < 0.25f) Assert.AreSame(lucyClip, its, "Lucy's idle");
                else
                {
                    // The walk and the run: the suit's copies of hers with half the body pitch (HeavyArmourAssets.LeanClips).
                    Assert.AreEqual("heavy_armour_" + lucyClip.name, its.name, $"the copy of Lucy's clip at Speed {threshold}");
                    Assert.AreEqual($"{HeavyArmourAssets.Folder}/heavy_armour_{lucyClip.name}.anim", AssetDatabase.GetAssetPath(its));
                    StringAssert.EndsWith(".fbx", AssetDatabase.GetAssetPath(lucyClip), "Lucy's own clip stays in her FBX");
                }
            }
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

        // ---- Round 374 (Bruno: "do the fixes and test them"): the five faults of the rig, measured on the prefab.

        private static HeavyArmourMeasure.Result measured;

        private static HeavyArmourMeasure.Result Measured()
        {
            if (!HeavyArmourAssets.Rigged) Assert.Ignore("no rig yet (heavy_armour.rig.json)");
            if (measured == null)
            {
                measured = HeavyArmourMeasure.Measure(Prefab());
                Debug.Log("[HeavyArmourTests] " + HeavyArmourMeasure.Describe(measured));
            }
            return measured;
        }

        /// <summary>
        /// Fault 1: Lucy's run bent the suit's upper chest 30 degrees over its belly (her own body: 26), and her body pitch
        /// leaned the whole suit forward. The suit keeps 0.4 of the spine and nod range and half of the body pitch.
        /// </summary>
        [Test]
        public void TheRun_KeepsTheSuitNearlyUpright()
        {
            HeavyArmourMeasure.Result r = Measured();
            Assert.Less(r.runChestBendMax, 15f, "the upper chest against the hips in the run (degrees)");
            Assert.Less(r.runChestBendMax, 0.6f * r.lucyRunChestBendMax, "well under Lucy's own bend");
            Assert.Less(Mathf.Abs(r.runHeadBendMax), 15f, "the head against the upper chest (degrees)");
            // The body pitch of the run (the suit's copy of her run, HeavyArmourAssets.BodyLeanScale): well under hers.
            Assert.Less(r.runTorsoPitchMax, 0.8f * r.lucyRunTorsoPitchMax, "the upper chest against the world in the run");
        }

        /// <summary>
        /// Fault 2: at Lucy's pace the planted foot slid in the run (HeavyArmourMeasure: the travel of the planted foot in
        /// each stance, summed over a cycle). The suit's own pace: under 3 cm a cycle, and less than at Lucy's pace.
        /// </summary>
        [Test]
        public void ThePlantedFoot_DoesNotSlide_AtTheSuitsPace()
        {
            HeavyArmourMeasure.Result r = Measured();
            Assert.Less(r.walkSlide, 0.03f, "the walk: the slide of the planted foot in one cycle (m)");
            Assert.Less(r.runSlide, 0.03f, "the run: the slide of the planted foot in one cycle (m)");
            Assert.Less(r.runSlide, r.lucyPaceRunSlide, "the run slides less than at Lucy's pace");
        }

        /// <summary>
        /// Fault 3: the cap rode the upper arm and the pad the clavicle, so a high swing pushed the cap into the pad. Now both
        /// ride the clavicle: the gap stays as it is at rest, in the walk, the run and a high swing (70 forward, 45 back, 60 out).
        /// </summary>
        [Test]
        public void TheShoulderCap_StaysOutOfThePad()
        {
            HeavyArmourMeasure.Result r = Measured();
            Assert.Greater(r.capPadWalk, r.capPadRest - 0.002f, "the walk (m)");
            Assert.Greater(r.capPadRun, r.capPadRest - 0.002f, "the run (m)");
            Assert.Greater(r.capPadSwing, r.capPadRest - 0.002f, "the high swing (m)");
            Assert.Greater(r.armPadWalk, -0.005f, "the upper arm under the pad in the walk (m)");
            Assert.Greater(r.armPadRun, -0.005f, "the upper arm under the pad in the run (m)");
        }

        /// <summary>
        /// Fault 4: white specks on the plates, texels the bake did not reach (smoothness 1 in the _ms map). Now a dilate pass
        /// fills them: no triangle of a plate has a texel at its centre with a smoothness over 0.97 (the lens is 0.95).
        /// </summary>
        [Test]
        public void ThePlates_HaveNoUnbakedTexels()
        {
            foreach (string stem in new[] { "heavy_armour_plates", "heavy_armour" })
            {
                var map = new Texture2D(2, 2);
                map.LoadImage(System.IO.File.ReadAllBytes($"{HeavyArmourAssets.Folder}/{stem}_ms.png"));
                int bad = 0, total = 0;
                foreach (Part p in Parts(Prefab()).Values)
                {
                    bool plate = p.name != "heavy_armour_base";
                    if (plate != (stem == "heavy_armour_plates")) continue;
                    Vector2[] uv = p.sharedMesh.uv;
                    int[] t = p.sharedMesh.triangles;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector2 c = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f;
                        if (map.GetPixelBilinear(c.x, c.y).a > 0.97f) bad++;
                        total++;
                    }
                }
                Debug.Log($"[HeavyArmourTests] {stem}: {bad} of {total} triangles on an unbaked texel");
                Assert.AreEqual(0, bad, stem + ": triangles whose centre texel the bake did not reach");
                Object.DestroyImmediate(map);
            }
        }

        /// <summary>
        /// Fault 5: Smart UV gave the base 1,482 islands and used 33 % of the atlas. Now the islands are pieces by axis: few,
        /// large, and most of the atlas in use. An island: the triangles joined through vertices with the same UV.
        /// </summary>
        [Test]
        public void TheBaseAtlas_HasFewLargeIslands()
        {
            Mesh m = Parts(Prefab())["heavy_armour_base"].sharedMesh;
            Vector2[] uv = m.uv;
            int[] t = m.triangles;
            var parent = new Dictionary<Vector2Int, Vector2Int>();
            Vector2Int Key(Vector2 u) => new Vector2Int(Mathf.RoundToInt(u.x * 65536f), Mathf.RoundToInt(u.y * 65536f));
            Vector2Int Find(Vector2Int k)
            {
                if (!parent.TryGetValue(k, out Vector2Int p)) { parent[k] = k; return k; }
                if (p == k) return k;
                Vector2Int r = Find(p);
                parent[k] = r;
                return r;
            }
            double area = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector2Int a = Find(Key(uv[t[i]])), b = Find(Key(uv[t[i + 1]])), c = Find(Key(uv[t[i + 2]]));
                parent[b] = a;
                parent[Find(c)] = a;
                Vector2 e1 = uv[t[i + 1]] - uv[t[i]], e2 = uv[t[i + 2]] - uv[t[i]];
                area += Mathf.Abs(e1.x * e2.y - e1.y * e2.x) * 0.5f;
            }
            int islands = parent.Keys.ToList().Select(Find).Distinct().Count();
            Debug.Log($"[HeavyArmourTests] the base atlas: {islands} islands, UV area {area:P1}");
            Assert.Less(islands, 150, "islands (Smart UV: 1,482)");
            Assert.Greater(area, 0.5, "the share of the atlas the triangles cover (Smart UV: 33 %)");
        }

        /// <summary>Round 376: the outfit outfit_heavy_armour wears the class heavy_armour, so the suit has one catalog row (LucyModel.Wear).</summary>
        [Test]
        public void TheSuit_HasOneCatalogRow_AndNoScripts()
        {
            GameObject prefab = Prefab();
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CreateCharacterAssets.CatalogPath);
            Assert.IsNotNull(catalog, "the catalog");
            CharacterEntry[] rows = catalog.entries.Where(e => e != null && e.id == HeavyArmourAssets.OutfitId).ToArray();
            Assert.AreEqual(1, rows.Length, "one catalog row heavy_armour (HeavyArmourAssets.CatalogRow)");
            Assert.AreSame(prefab, rows[0].prefab, "the row holds the suit's prefab");
            Assert.AreEqual(CharacterRole.Player, rows[0].role, "a Lucy class");
            Assert.AreEqual(HeavyArmourAssets.OutfitId, rows[0].outfitId);
            Assert.AreEqual(0, prefab.GetComponentsInChildren<MonoBehaviour>(true).Length, "no scripts on the prefab (the Animator is not a script)");
        }

        /// <summary>Round 376: the outfit numbers. The suit x0.7 walk and run, x0.6 dodge distance, x1.5 dodge recovery; the other outfits x1.</summary>
        [Test]
        public void TheOutfits_ScaleTheMovement_OnlyInTheSuit()
        {
            var suit = AssetDatabase.LoadAssetAtPath<GlorifiedBody.Player.OutfitProfile>(HeavyArmourAssets.OutfitPath);
            Assert.IsNotNull(suit, HeavyArmourAssets.OutfitPath + " (CreatePowerAssets.CreateAll)");
            Assert.AreEqual(HeavyArmourAssets.OutfitId, suit.outfitId);
            Assert.AreEqual(HeavyArmourAssets.OutfitId, suit.modelClass, "the outfit wears the suit's class");
            Assert.AreEqual(0.7f, suit.moveSpeedScale, 1e-5f, "walk and run x0.7 (round 376)");
            Assert.AreEqual(0.6f, suit.dodgeDistanceScale, 1e-5f, "dodge distance x0.6 (round 376)");
            Assert.AreEqual(1.5f, suit.dodgeRecoveryScale, 1e-5f, "dodge recovery x1.5 (round 376)");
            Assert.AreEqual(250f, suit.maxHp, 1e-3f, "more HP instead of a damage cut (round 377)");
            Assert.AreEqual(150f, suit.armourHp, 1e-3f, "the plates hold the 150 HP above the nude 100");
            Assert.IsTrue(suit.staggerProof, "no stagger in the suit (round 320)");
            Assert.AreEqual("nude", suit.armourGoneOutfit, "at zero plates she is nude (round 355)");
            foreach (string id in new[] { "nude", "guard" })
            {
                var o = AssetDatabase.LoadAssetAtPath<GlorifiedBody.Player.OutfitProfile>($"Assets/_Game/Resources/Outfits/outfit_{id}.asset");
                Assert.IsNotNull(o, id);
                Assert.AreEqual(1f, o.moveSpeedScale, 1e-5f, id + ": her own speeds");
                Assert.AreEqual(1f, o.dodgeDistanceScale, 1e-5f, id + ": her own dodge");
                Assert.AreEqual(1f, o.dodgeRecoveryScale, 1e-5f, id + ": her own recovery");
                Assert.AreEqual(0f, o.armourHp, 1e-5f, id + ": no plates");
                Assert.IsFalse(o.staggerProof, id + ": she flinches");
            }
        }

        /// <summary>Round 376: the suit's clips play at the pace of its own speeds (x0.7), so the run cycle is longer than at Lucy's speeds.</summary>
        [Test]
        public void TheSuitsPace_FollowsItsSlowerSpeeds()
        {
            (float walk, float run, _) = HeavyArmourAssets.SuitSpeeds();
            Assert.AreEqual(1.12f, walk, 1e-3f, "the suit's walk, m/s");
            Assert.AreEqual(2.52f, run, 1e-3f, "the suit's run, m/s");
            var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(HeavyArmourAssets.SuitControllerPath);
            (float runPace, float runLength) = HeavyArmourMeasure.Child(HeavyArmourMeasure.Locomotion(controller), 1f);
            Assert.Greater(runLength / runPace, 0.95f, $"the run cycle at the suit's speed (0.76 s at Lucy's speed): {runLength / runPace:0.00} s");
        }
    }
}
