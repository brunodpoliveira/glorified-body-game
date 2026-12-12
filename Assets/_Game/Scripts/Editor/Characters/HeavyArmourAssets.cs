#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Automation;
using GlorifiedBody.Characters;
using GlorifiedBody.Editor.Automation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GlorifiedBody.Editor.Characters
{
    /// <summary>
    /// The import settings of Lucy's heavy armour (T63, rounds 368 and 369), Assets/_Game/Characters/HeavyArmour/ (tools/heavy_armour.sh
    /// writes the folder). NOT the Models folder of CreateCharacterAssets (that folder wants clips and a clips.json): the suit has
    /// no clips of its own. With the rig it imports as a Humanoid of its own; without it, as a static model. The maps: 1024,
    /// point sampling (the character look), compressed (round 305).
    /// </summary>
    public sealed class HeavyArmourImport : AssetPostprocessor
    {
        private bool Ours => assetPath.StartsWith(HeavyArmourAssets.Folder + "/");

        private void OnPreprocessModel()
        {
            if (!Ours) return;
            var importer = (ModelImporter)assetImporter;
            // Round 369 ("rig it next, with lucy's animations"): with the rig (heavy_armour.rig.json next to the FBX) a
            // Humanoid of its own, as Lucy's import (CharacterImportSettings), so her clips retarget to the suit. No clips
            // of its own. Without the rig: a static model.
            bool rigged = HeavyArmourAssets.Rigged;
            importer.animationType = rigged ? ModelImporterAnimationType.Human : ModelImporterAnimationType.None;
            if (rigged) importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.bakeAxisConversion = !rigged; // static: every node with no rotation; rigged: the axes of Lucy's import
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.isReadable = true; // a later script reads the slabs (a detach, a hit test)
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk; // the bake's tangent space
        }

        private void OnPreprocessTexture()
        {
            if (!Ours) return;
            var importer = (TextureImporter)assetImporter;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            bool normal = name.EndsWith("_normal");
            bool data = normal || name.EndsWith("_ms");
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.maxTextureSize = HeavyArmourAssets.TextureSize;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.sRGBTexture = !data;
            importer.alphaSource = TextureImporterAlphaSource.FromInput; // the smoothness lives in the alpha of _ms
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Clamp;
        }
    }

    /// <summary>
    /// Lucy's heavy armour into game assets (T63, round 368: "add the power pack to its back first, then import it into the
    /// unity project"; round 369: "rig it next, with lucy's animations"). From Assets/_Game/Characters/HeavyArmour/
    /// (heavy_armour.fbx, the map sets heavy_armour and heavy_armour_plates, heavy_armour.parts.json, heavy_armour.slabs.json,
    /// heavy_armour.rig.json) it makes two URP Lit materials and the prefab Assets/_Game/Characters/Prefabs/heavy_armour.prefab:
    /// heavy_armour > Model (the FBX, 2.7 m, 1:1, an Animator with its own Humanoid avatar and lucy_bare.controller) > the
    /// skinned base (rigid pieces: every vertex on one bone) and the 21 slabs slab_01 ... slab_21 and the power pack, each a
    /// child of the bone of the part under it with its origin at its centre, so a later script can detach one (round 355:
    /// each slab falls off on its own). No catalog row, no outfit, no scene: no gameplay hook yet.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Characters.HeavyArmourAssets.BuildAndShots. CreateCharacterAssets.BuildAll
    /// calls Build at its end (it makes a new lucy_bare.controller).
    /// </summary>
    public static class HeavyArmourAssets
    {
        public const string Folder = "Assets/_Game/Characters/HeavyArmour";
        public const string FbxPath = Folder + "/heavy_armour.fbx";
        public const string SlabsJsonPath = Folder + "/heavy_armour.slabs.json";
        public const string PrefabPath = CreateCharacterAssets.PrefabsFolder + "/heavy_armour.prefab";
        public const string RigJsonPath = Folder + "/heavy_armour.rig.json";
        public const string ControllerPath = CreateCharacterAssets.AnimFolder + "/lucy_bare.controller";
        /// <summary>The suit's own copy of Lucy's controller (round 374): her clips and states, the pace of the suit's legs.</summary>
        public const string SuitControllerPath = Folder + "/heavy_armour.controller";
        /// <summary>
        /// Round 374, fault 1: the share of Lucy's forward-back and nod muscle range that the suit's spine, chest, upper chest,
        /// neck and head keep. Lucy's run bent the suit's upper chest 30 degrees over its belly (her own body: 26), and the
        /// head stayed up, so it sank into the collar. PROPOSED.
        /// </summary>
        public const float LeanScale = 0.4f;
        private static readonly string[] LeanBones = { "Spine", "Chest", "UpperChest", "Neck", "Head" };
        /// <summary>
        /// Round 374, fault 1, the second half: the muscle limits bend the spine less, but the whole body of Lucy's run still
        /// pitches forward (the body rotation of her clip, RootQ). The suit's controller plays copies of her walk and run
        /// (Folder/heavy_armour_&lt;clip&gt;.anim) with that pitch at BodyLeanScale. Her own clips do not change. PROPOSED.
        /// </summary>
        public const float BodyLeanScale = 0.5f;
        public const int TextureSize = 1024;
        public const float Height = 2.7f;

        /// <summary>True when tools/heavy_armour.sh brought the rig (round 369): the FBX imports as a Humanoid.</summary>
        public static bool Rigged => File.Exists(RigJsonPath);

        [Serializable] public sealed class SlabRecord { public string name, source; public int order, tris; public bool mirrored, flipped; }
        [Serializable] public sealed class PartRecord { public string name; public int tris; }
        [Serializable] public sealed class SlabFile { public PartRecord @base, pack; public SlabRecord[] slabs; }

        /// <summary>The slab list of tools/heavy_armour_blender.py: the names in the fall-off order (PROPOSED).</summary>
        public static SlabFile ReadSlabs()
        {
            if (!File.Exists(SlabsJsonPath)) return null;
            string text = File.ReadAllText(SlabsJsonPath).Replace("\"base\":", "\"@base\":");
            return JsonUtility.FromJson<SlabFile>(text);
        }

        [MenuItem("GlorifiedBody/Build Heavy Armour (T63)", priority = 41)]
        public static void Build()
        {
            AssetDatabase.ImportAsset(Folder, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (model == null) throw new Exception("[HeavyArmour] no model at " + FbxPath + " (run tools/heavy_armour.sh)");
            Dictionary<string, string> stems = ReadStems();
            var materials = new Dictionary<string, Material>();

            var root = new GameObject("heavy_armour");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.name = "Model";
            instance.transform.SetParent(root.transform, false);
            string avatarNote = "static, no rig";
            if (Rigged)
            {
                // A new FBX under the old name keeps the old reference pose in its .meta (2026-11-17): map it again.
                CharacterImportSettings.RefreshStaleAvatar(FbxPath);
                MapLikeLucy();
                Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault();
                if (avatar == null || !avatar.isValid || !avatar.isHuman)
                    throw new Exception("[HeavyArmour] the FBX has no valid Humanoid avatar: " + FbxPath);
                RuntimeAnimatorController controller = SuitController();
                Animator animator = instance.GetComponent<Animator>();
                if (animator == null) animator = instance.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller; // a copy of Lucy's: her idle, walk, run and the Invector placeholders
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                avatarNote = $"Humanoid avatar {avatar.name}, controller {controller.name}";
            }
            int parts = 0;
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
            {
                if (renderer is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
                string stem = stems.TryGetValue(CreateCharacterAssets.PartName(renderer.name), out string s) ? s : "heavy_armour_plates";
                if (!materials.TryGetValue(stem, out Material material)) materials[stem] = material = BuildMaterial(stem);
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                parts++;
            }
            // Lucy's outfit: the Player layer, as every Lucy prefab (CreateCharacterAssets.BuildPrefab).
            int layer = LayerMask.NameToLayer("Player");
            if (layer >= 0) foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HeavyArmour] {PrefabPath}: {parts} meshes, materials {string.Join(", ", materials.Keys)}, {avatarNote}");
            if (Rigged)
            {
                LeanClips();
                TunePace();
                CatalogRow();
            }
        }

        public const string OutfitId = "heavy_armour";
        public const string OutfitPath = "Assets/_Game/Resources/Outfits/outfit_heavy_armour.asset";

        /// <summary>
        /// Round 376: the outfit outfit_heavy_armour (CreatePowerAssets) wears the class heavy_armour, so the suit has a row in
        /// the catalog (LucyModel.Wear finds the prefab there). CreateCharacterAssets.BuildAll clears the catalog and then calls
        /// Build, so the row comes back after every BuildAll. No scene and no locker gives the outfit yet.
        /// </summary>
        private static void CatalogRow()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CreateCharacterAssets.CatalogPath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (catalog == null || prefab == null) throw new Exception("[HeavyArmour] no catalog or no prefab for the catalog row");
            catalog.entries.RemoveAll(e => e != null && e.id == OutfitId);
            catalog.entries.Add(new CharacterEntry
            {
                id = OutfitId, displayName = "Lucy (heavy armour)", prefab = prefab, height = 2.71f, outfitId = OutfitId, role = CharacterRole.Player
            });
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HeavyArmour] the catalog row {OutfitId}: {PrefabPath}");
        }

        /// <summary>The suit's speeds: Lucy's TankController speeds at the outfit's moveSpeedScale (round 376: x0.7).</summary>
        public static (float walk, float run, float back) SuitSpeeds()
        {
            (float walk, float run, float back) = HeavyArmourMeasure.LucySpeeds();
            var outfit = AssetDatabase.LoadAssetAtPath<GlorifiedBody.Player.OutfitProfile>(OutfitPath);
            float k = outfit != null ? outfit.moveSpeedScale : 1f;
            return (walk * k, run * k, back * k);
        }

        /// <summary>The outfit (CreatePowerAssets), then the suit's prefab, pace and catalog row. Batch: tools/unity.sh exec GlorifiedBody.Editor.Characters.HeavyArmourAssets.BuildOutfit</summary>
        public static void BuildOutfit()
        {
            GlorifiedBody.Editor.CreatePowerAssets.CreateAll();
            Build();
        }

        /// <summary>The walk and the run of the suit's controller: copies of Lucy's with the forward pitch of the body at BodyLeanScale.</summary>
        private static void LeanClips()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(SuitControllerPath);
            BlendTree tree = HeavyArmourMeasure.Locomotion(controller);
            var copies = new Dictionary<Motion, AnimationClip>();
            ChildMotion[] children = tree.children;
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].threshold < 0.25f || !(children[i].motion is AnimationClip clip)) continue;
                if (!copies.TryGetValue(clip, out AnimationClip copy)) copies[clip] = copy = LeanedClip(clip);
                children[i].motion = copy;
            }
            tree.children = children;
            foreach (AnimatorState state in controller.layers[0].stateMachine.states.Select(x => x.state))
                if (state.name == "WalkBack" && state.motion != null && copies.TryGetValue(state.motion, out AnimationClip back)) state.motion = back;
            EditorUtility.SetDirty(tree);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }

        private static AnimationClip LeanedClip(AnimationClip source)
        {
            string path = $"{Folder}/heavy_armour_{source.name}.anim";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AnimationClip copy = Object.Instantiate(source);
            copy.name = "heavy_armour_" + source.name;
            var bindings = new[] { "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" }.Select(n => EditorCurveBinding.FloatCurve("", typeof(Animator), n)).ToArray();
            AnimationCurve[] curves = bindings.Select(b => AnimationUtility.GetEditorCurve(copy, b)).ToArray();
            if (curves.Any(c => c == null))
            {
                Debug.LogWarning($"[HeavyArmour] {source.name}: no RootQ curves, the copy keeps the body pitch");
            }
            else
            {
                var times = new SortedSet<float>(curves.SelectMany(c => c.keys.Select(k => k.time)));
                var lean = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
                float before = 0f, after = 0f;
                foreach (float t in times)
                {
                    var q = new Quaternion(curves[0].Evaluate(t), curves[1].Evaluate(t), curves[2].Evaluate(t), curves[3].Evaluate(t));
                    q.Normalize();
                    Vector3 e = q.eulerAngles;
                    float pitch = Mathf.DeltaAngle(0f, e.x);
                    Quaternion r = Quaternion.Euler(pitch * BodyLeanScale, e.y, e.z);
                    before = Mathf.Max(before, Mathf.Abs(pitch));
                    after = Mathf.Max(after, Mathf.Abs(pitch * BodyLeanScale));
                    lean[0].AddKey(t, r.x);
                    lean[1].AddKey(t, r.y);
                    lean[2].AddKey(t, r.z);
                    lean[3].AddKey(t, r.w);
                }
                for (int i = 0; i < 4; i++)
                {
                    for (int k = 0; k < lean[i].length; k++) lean[i].SmoothTangents(k, 0f);
                    AnimationUtility.SetEditorCurve(copy, bindings[i], lean[i]);
                }
                Debug.Log($"[HeavyArmour] {copy.name}: the body pitch of Lucy's {source.name} at x{BodyLeanScale} (the largest {before:F1} -> {after:F1} deg, {times.Count} keys)");
            }
            AssetDatabase.CreateAsset(copy, path);
            return copy;
        }

        /// <summary>A fresh copy of Lucy's controller (her file does not change): the suit's own pace goes into the copy.</summary>
        private static AnimatorController SuitController()
        {
            if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath) == null)
                throw new Exception("[HeavyArmour] no Lucy controller at " + ControllerPath);
            if (File.Exists(SuitControllerPath)) AssetDatabase.DeleteAsset(SuitControllerPath);
            if (!AssetDatabase.CopyAsset(ControllerPath, SuitControllerPath)) throw new Exception("[HeavyArmour] the copy of " + ControllerPath + " failed");
            return AssetDatabase.LoadAssetAtPath<AnimatorController>(SuitControllerPath);
        }

        /// <summary>
        /// Round 374, fault 2: Lucy's controller plays her walk and run at her pace (ApplyPace, 1.70 m), and on the 2.71 m suit
        /// the planted foot slid (the run 15 cm a cycle). The pace of the suit: Lucy's TankController speed over the speed of
        /// the suit's planted foot at x1, measured on the saved prefab (HeavyArmourMeasure.Feet), in the suit's controller copy.
        /// </summary>
        private static void TunePace()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(SuitControllerPath);
            BlendTree tree = HeavyArmourMeasure.Locomotion(controller);
            // Round 376: the suit moves at its outfit's speeds (x0.7), so the clips play at the pace of those speeds.
            (float walk, float run, float back) = SuitSpeeds();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            float walkFoot = 0f, runFoot = 0f;
            // Two rounds: the planted frames change a little with the pace, so the second round measures at the new pace.
            for (int round = 0; round < 2; round++)
            {
                GameObject figure = Object.Instantiate(prefab);
                try
                {
                    Animator animator = figure.GetComponentInChildren<Animator>();
                    (float walkPace, float walkLength) = HeavyArmourMeasure.Child(tree, 0.5f);
                    (float runPace, float runLength) = HeavyArmourMeasure.Child(tree, 1f);
                    walkFoot = HeavyArmourMeasure.Feet(figure, animator, 0.5f, walk, walkLength / walkPace).footSpeed / walkPace;
                    runFoot = HeavyArmourMeasure.Feet(figure, animator, 1f, run, runLength / runPace).footSpeed / runPace;
                }
                finally
                {
                    Object.DestroyImmediate(figure);
                }
                if (walkFoot < 0.05f || runFoot < 0.05f) throw new Exception($"[HeavyArmour] no planted foot speed (walk {walkFoot}, run {runFoot})");
                ChildMotion[] children = tree.children;
                for (int i = 0; i < children.Length; i++)
                {
                    if (Mathf.Approximately(children[i].threshold, 0.5f)) children[i].timeScale = walk / walkFoot;
                    else if (Mathf.Approximately(children[i].threshold, 1f)) children[i].timeScale = run / runFoot;
                }
                tree.children = children;
                EditorUtility.SetDirty(tree);
                Debug.Log($"[HeavyArmour] pace round {round + 1}: walk x{walk / walkFoot:F3}, run x{run / runFoot:F3}");
            }
            // Then the pace with the least slide near it (each stance's travel counts, HeavyArmourMeasure.Feet): the mean speed
            // of the planted foot does not cancel a left stance that is a little longer than the right one.
            foreach (float threshold in new[] { 0.5f, 1f })
            {
                float speed = threshold < 0.75f ? walk : run;
                (float pace0, float length) = HeavyArmourMeasure.Child(tree, threshold);
                float best = pace0, bestSlide = float.MaxValue;
                for (float k = 0.94f; k <= 1.0601f; k += 0.01f)
                {
                    SetPace(tree, threshold, pace0 * k);
                    GameObject figure = Object.Instantiate(prefab);
                    try
                    {
                        float slide = HeavyArmourMeasure.Feet(figure, figure.GetComponentInChildren<Animator>(), threshold, speed, length / (pace0 * k)).slide;
                        if (slide < bestSlide) { bestSlide = slide; best = pace0 * k; }
                    }
                    finally
                    {
                        Object.DestroyImmediate(figure);
                    }
                }
                SetPace(tree, threshold, best);
                if (threshold < 0.75f) walkFoot = walk / best;
                else runFoot = run / best;
                Debug.Log($"[HeavyArmour] the least slide at Speed {threshold}: x{best:F3}, {bestSlide * 100f:F1} cm a cycle");
            }
            AnimatorState walkBack = controller.layers[0].stateMachine.states.Select(x => x.state).FirstOrDefault(x => x.name == "WalkBack");
            if (walkBack != null) walkBack.speed = -back / walkFoot;
            EditorUtility.SetDirty(tree);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HeavyArmour] the suit's pace: walk x{walk / walkFoot:F2} (planted foot x1 {walkFoot:F2} m/s, body {walk} m/s), run x{run / runFoot:F2} ({runFoot:F2} m/s, {run} m/s), back x{back / walkFoot:F2}");
        }

        private static void SetPace(BlendTree tree, float threshold, float pace)
        {
            ChildMotion[] children = tree.children;
            for (int i = 0; i < children.Length; i++)
                if (Mathf.Approximately(children[i].threshold, threshold)) children[i].timeScale = pace;
            tree.children = children;
        }

        /// <summary>
        /// The Humanoid map of the suit is Lucy's map (the same 23 bone names): Unity's own mapping read the slabs under the
        /// bones as bones (the visor under the head became the right eye) and left out the chest, the upper chest and the
        /// toes (19 bones, 2026-11-21). Lucy's 22 human bones with her muscle limits; the reference pose stays the one of the
        /// suit's own import (Unity's T-pose of its arms). Then the FBX imports again.
        /// </summary>
        private static void MapLikeLucy()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            var lucy = (ModelImporter)AssetImporter.GetAtPath(CreateCharacterAssets.ModelsFolder + "/lucy_bare.fbx");
            if (lucy == null) throw new Exception("[HeavyArmour] no lucy_bare.fbx to copy the Humanoid map from");
            HumanBone[] want = lucy.humanDescription.human;
            HumanDescription description = importer.humanDescription;
            var nodes = new HashSet<string>(AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath).GetComponentsInChildren<Transform>(true).Select(t => t.name));
            HumanBone[] map = want.Where(h => nodes.Contains(h.boneName)).ToArray();
            if (map.Length != want.Length)
                throw new Exception($"[HeavyArmour] the suit lacks {want.Length - map.Length} of Lucy's human bones");
            for (int i = 0; i < map.Length; i++) map[i] = Leaned(map[i], map, description.skeleton);
            bool same = description.human != null && description.human.Length == map.Length &&
                        map.All(w => description.human.Any(h => h.humanName == w.humanName && h.boneName == w.boneName && SameLimit(h.limit, w.limit)));
            if (same) return;
            description.human = map;
            importer.humanDescription = description;
            importer.SaveAndReimport();
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault();
            Debug.Log($"[HeavyArmour] the Humanoid map is Lucy's: {map.Length} bones, the spine, neck and head forward-back range x{LeanScale}, valid={(avatar != null && avatar.isValid)}, human={(avatar != null && avatar.isHuman)}");
        }

        private static bool SameLimit(HumanLimit a, HumanLimit b) =>
            a.useDefaultValues == b.useDefaultValues && (a.useDefaultValues || (Vector3.Distance(a.min, b.min) < 0.01f && Vector3.Distance(a.max, b.max) < 0.01f));

        /// <summary>
        /// The bone's limit with the forward-back (spine, chest, upper chest) or nod (neck, head) range at LeanScale of
        /// Lucy's range (her limit when she has one, else Unity's default). The other two axes keep her range.
        /// </summary>
        private static HumanBone Leaned(HumanBone h, HumanBone[] map, SkeletonBone[] skeleton)
        {
            if (!LeanBones.Contains(h.humanName)) return h;
            int bone = Array.IndexOf(HumanTrait.BoneName, h.humanName);
            Vector3 min = Vector3.zero, max = Vector3.zero;
            for (int d = 0; d < 3; d++)
            {
                int m = HumanTrait.MuscleFromBone(bone, d);
                if (m < 0) continue;
                float lo = h.limit.useDefaultValues ? HumanTrait.GetMuscleDefaultMin(m) : h.limit.min[d];
                float hi = h.limit.useDefaultValues ? HumanTrait.GetMuscleDefaultMax(m) : h.limit.max[d];
                string name = HumanTrait.MuscleName[m];
                if (name.Contains("Front-Back") || name.Contains("Nod Down-Up")) { lo *= LeanScale; hi *= LeanScale; }
                min[d] = lo;
                max[d] = hi;
            }
            // The bone length: the offset of the next bone of the chain in the suit's skeleton (the head: the neck's length).
            string next = h.humanName switch { "Spine" => "Chest", "Chest" => "UpperChest", "UpperChest" => "Neck", _ => "Head" };
            string nextBone = map.FirstOrDefault(x => x.humanName == next).boneName;
            float length = skeleton?.FirstOrDefault(sb => sb.name == nextBone).position.magnitude ?? 0f;
            h.limit = new HumanLimit { useDefaultValues = false, min = min, max = max, center = Vector3.zero, axisLength = length };
            return h;
        }

        /// <summary>One batch session for tools/heavy_armour.sh: Build, Shots and, with the rig, AnimShots.</summary>
        public static void BuildAndShots()
        {
            Build();
            Shots();
            if (Rigged)
            {
                AnimShots();
                HeavyArmourMeasure.Report();
            }
        }

        [Serializable] private sealed class Stem { public string node, stem; }
        [Serializable] private sealed class StemFile { public Stem[] parts; }

        private static Dictionary<string, string> ReadStems()
        {
            var stems = new Dictionary<string, string>();
            string path = Folder + "/heavy_armour.parts.json";
            if (!File.Exists(path)) return stems;
            StemFile file = JsonUtility.FromJson<StemFile>(File.ReadAllText(path));
            if (file?.parts != null) foreach (Stem p in file.parts) stems[p.node] = p.stem;
            return stems;
        }

        /// <summary>A URP Lit material of one map set (the T49 rule of CreateCharacterAssets: the gloss from the _ms map).</summary>
        private static Material BuildMaterial(string stem)
        {
            string path = $"{Folder}/{stem}.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{stem}_basecolor.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{stem}_normal.png");
            var ms = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{stem}_ms.png");
            if (baseMap == null) throw new Exception($"[HeavyArmour] no {stem}_basecolor.png in {Folder}");
            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", normal);
            material.SetFloat("_BumpScale", 1f);
            material.SetTexture("_MetallicGlossMap", ms);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_SpecularHighlights", 1f);
            material.SetFloat("_EnvironmentReflections", 1f);
            SetKeyword(material, "_NORMALMAP", normal != null);
            SetKeyword(material, "_METALLICSPECGLOSSMAP", ms != null);
            SetKeyword(material, "_SPECULARHIGHLIGHTS_OFF", false);
            SetKeyword(material, "_ENVIRONMENTREFLECTIONS_OFF", false);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SetKeyword(Material material, string keyword, bool on)
        {
            if (on) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }

        /// <summary>
        /// The proof shots: front, back, side and three-quarter at 768 x 1024, and a line-up beside Lucy (lucy_bare, 1.70 m),
        /// under a sun and a flat ambient on a grey floor. Nothing is saved: an unsaved scene.
        /// Output: -gbShots, default ~/MEGA/glorified/renders/tests/T63_heavy_armour/unity_import/shots/.
        /// </summary>
        [MenuItem("GlorifiedBody/Checks/Heavy Armour Shots", priority = 64)]
        public static void Shots()
        {
            string outDir = AutomationArgs.Get("-gbShots", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "MEGA/glorified/renders/tests/T63_heavy_armour/unity_import/shots"));
            Directory.CreateDirectory(outDir);
            (Camera cam, Light sun) = Stage();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) throw new Exception("[HeavyArmour] no prefab, run Build first");
            var suit = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Bounds b = BoundsOf(suit);
            Debug.Log($"[HeavyArmour] bounds centre {b.center} size {b.size}");
            int shots = 0;
            var views = new (string name, Vector3 dir, float sunYaw)[]
            {
                ("front", new Vector3(0f, 0.08f, 1f), 160f),
                ("back", new Vector3(0f, 0.08f, -1f), -20f),
                ("side", new Vector3(1f, 0.08f, 0f), 110f),
                ("three_quarter", new Vector3(0.8f, 0.25f, 1f), 150f),
            };
            float dist = b.extents.y / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.15f;
            foreach ((string name, Vector3 dir, float sunYaw) in views)
            {
                sun.transform.rotation = Quaternion.Euler(45f, sunYaw, 0f);
                cam.transform.position = b.center + dir.normalized * dist;
                cam.transform.LookAt(b.center);
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = dist * 3f;
                if (ShotRenderer.Render(cam, Path.Combine(outDir, $"heavy_armour_{name}.png"), 768, 1024, useTargetTexture: true)) shots++;
            }
            // The line-up: Lucy at 1.70 m beside the suit, from the front.
            var lucyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CreateCharacterAssets.PrefabsFolder + "/lucy_bare.prefab");
            if (lucyPrefab != null)
            {
                var lucy = (GameObject)PrefabUtility.InstantiatePrefab(lucyPrefab);
                lucy.transform.position = new Vector3(-1.3f, 0f, 0f);
                lucy.transform.rotation = Quaternion.identity;
                var both = new Bounds(b.center, b.size);
                both.Encapsulate(BoundsOf(lucy));
                sun.transform.rotation = Quaternion.Euler(45f, 160f, 0f);
                float d = both.extents.x / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.25f;
                d = Mathf.Max(d, dist);
                cam.transform.position = both.center + new Vector3(0f, 0.08f, 1f).normalized * d;
                cam.transform.LookAt(both.center);
                cam.farClipPlane = d * 3f;
                if (ShotRenderer.Render(cam, Path.Combine(outDir, "heavy_armour_lineup_lucy.png"), 1280, 1024, useTargetTexture: true)) shots++;
            }
            Debug.Log($"[HeavyArmour] {shots} shots in {outDir}");
        }

        /// <summary>
        /// Round 369 proof: the rigged suit plays Lucy's controller (lucy_bare.controller: Speed 0 idle, 0.5 walk, 1 run) in an
        /// edit-mode Animator, 1.5 s to settle, then six frames 0.2 s apart, each from the front and the side
        /// (shots/anim/<state>_<n>_<view>.png, 384 x 512). For every frame it logs the lowest foot (the floor is 0), the
        /// longest edge of the skinned base against its rest length (rigid pieces: 1.000) and the widest gap between two
        /// pieces that met at rest, by joint (the hands, the elbows, the knees). Run: tools/unity.sh exec
        /// GlorifiedBody.Editor.Characters.HeavyArmourAssets.AnimShots
        /// </summary>
        [MenuItem("GlorifiedBody/Checks/Heavy Armour Lucy Clips", priority = 65)]
        public static void AnimShots()
        {
            string outDir = AutomationArgs.Get("-gbShots", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "MEGA/glorified/renders/tests/T63_heavy_armour/unity_import/shots/anim"));
            Directory.CreateDirectory(outDir);
            (Camera cam, Light sun) = Stage();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var suit = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Animator animator = suit.GetComponentInChildren<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null) throw new Exception("[HeavyArmour] no Animator with a controller: run Build with the rig");
            SkinnedMeshRenderer skin = suit.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name == "heavy_armour_base");
            var rest = new Mesh();
            skin.BakeMesh(rest, true);
            Vector3[] restV = rest.vertices;
            int[] tris = skin.sharedMesh.triangles;
            BoneWeight[] weights = skin.sharedMesh.boneWeights;
            string BoneOf(int i) => skin.bones[weights[i].boneIndex0].name.Replace("mixamorig:", "");
            // The seams: vertices that share a place at rest but follow two bones (the cut between two pieces).
            var seams = new Dictionary<string, List<(int a, int b)>>();
            var byPlace = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < restV.Length; i++)
            {
                var key = Vector3Int.RoundToInt(restV[i] * 2000f);
                if (!byPlace.TryGetValue(key, out List<int> list)) byPlace[key] = list = new List<int>();
                list.Add(i);
            }
            foreach (List<int> list in byPlace.Values)
                for (int x = 0; x < list.Count; x++)
                    for (int y = x + 1; y < list.Count; y++)
                    {
                        string p = BoneOf(list[x]), q = BoneOf(list[y]);
                        if (p == q) continue;
                        string joint = string.CompareOrdinal(p, q) < 0 ? p + "|" + q : q + "|" + p;
                        if (!seams.TryGetValue(joint, out var pairs)) seams[joint] = pairs = new List<(int, int)>();
                        pairs.Add((list[x], list[y]));
                    }
            Debug.Log($"[HeavyArmour] seams: {string.Join(", ", seams.Select(s => $"{s.Key} {s.Value.Count}"))}");

            animator.Rebind();
            animator.Update(0f);
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 hipsRest = hips.localPosition;
            Quaternion thighRest = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg).localRotation;
            float worstStretch = 0f;
            var worstGap = new Dictionary<string, float>();
            var posed = new Mesh();
            // In a batch edit-mode render the skinned renderer keeps its last skinned pose (no player loop skins it), while
            // the slabs follow their bones at once: the first strip showed the slabs flying off a body at rest. The renderer
            // skins again at each render.
            skin.forceMatrixRecalculationPerRender = true;
            int shots = 0;
            const float dt = 1f / 30f;
            foreach ((string state, float speed) in new[] { ("idle", 0f), ("walk", 0.5f), ("run", 1f) })
            {
                animator.SetFloat("Speed", speed);
                for (float t = 0f; t < 1.5f; t += dt) animator.Update(dt);
                for (int n = 0; n < 6; n++)
                {
                    if (n > 0) for (float t = 0f; t < 0.2f - 1e-4f; t += dt) animator.Update(dt);
                    skin.BakeMesh(posed, true);
                    Vector3[] v = posed.vertices;
                    float stretch = 1f;
                    for (int i = 0; i < tris.Length; i += 3)
                        for (int e = 0; e < 3; e++)
                        {
                            int a = tris[i + e], b = tris[i + (e + 1) % 3];
                            float r0 = (restV[a] - restV[b]).magnitude;
                            if (r0 > 1e-4f) stretch = Mathf.Max(stretch, (v[a] - v[b]).magnitude / r0);
                        }
                    worstStretch = Mathf.Max(worstStretch, stretch);
                    foreach (var s in seams)
                    {
                        float gap = s.Value.Max(p => (v[p.a] - v[p.b]).magnitude);
                        worstGap[s.Key] = Mathf.Max(worstGap.TryGetValue(s.Key, out float g) ? g : 0f, gap);
                    }
                    float foot = Mathf.Min(animator.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, animator.GetBoneTransform(HumanBodyBones.RightFoot).position.y);
                    float lowest = v.Min(p => (skin.transform.position + skin.transform.rotation * p).y); // the floor is 0
                    if (n == 0) Debug.Log($"[HeavyArmour] {state}: baked vertices {v.Length}, at the renderer origin {v.Count(p => p.sqrMagnitude < 1e-6f)}, skin {skin.transform.position} {skin.transform.rotation.eulerAngles} scale {skin.transform.lossyScale}");
                    Debug.Log($"[HeavyArmour] {state} frame {n}: hips moved {(hips.localPosition - hipsRest).magnitude:F3} m, left thigh turned {Quaternion.Angle(thighRest, animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg).localRotation):F1} deg, ankle bone y {foot:F3}, lowest vertex y {lowest:F3}, longest edge x{stretch:F4}");
                    float dist = 1.6f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    var centre = new Vector3(0f, 1.4f, 0f);
                    foreach ((string view, Vector3 dir, float yaw) in new[] { ("front", Vector3.forward, 160f), ("side", Vector3.right, 110f) })
                    {
                        sun.transform.rotation = Quaternion.Euler(45f, yaw, 0f);
                        cam.transform.position = centre + dir * dist + Vector3.up * 0.1f;
                        cam.transform.LookAt(centre);
                        cam.nearClipPlane = 0.1f;
                        cam.farClipPlane = dist * 3f;
                        if (ShotRenderer.Render(cam, Path.Combine(outDir, $"{state}_{n}_{view}.png"), 384, 512, useTargetTexture: true)) shots++;
                    }
                }
            }
            Debug.Log($"[HeavyArmour] longest edge over all frames x{worstStretch:F4} (1 = no stretch)");
            foreach (var g in worstGap.OrderByDescending(g => g.Value))
                Debug.Log($"[HeavyArmour] widest gap {g.Key}: {g.Value * 100f:F1} cm");
            Debug.Log($"[HeavyArmour] {shots} clip shots in {outDir}");
        }

        /// <summary>An unsaved scene: a grey floor, a flat ambient, a sun with hard shadows, a 30 degree camera.</summary>
        private static (Camera, Light) Stage()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ambient = new Color(0.42f, 0.42f, 0.45f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(ambient.linear);
            RenderSettings.ambientProbe = sh;
            RenderSettings.skybox = null;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Hard;
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.09f, 0.1f);
            cam.fieldOfView = 30f;
            var grey = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            grey.SetColor("_BaseColor", new Color(0.32f, 0.32f, 0.33f));
            grey.SetFloat("_Smoothness", 0.1f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            floor.transform.localScale = Vector3.one * 20f;
            floor.GetComponent<Renderer>().sharedMaterial = grey;
            return (cam, sun);
        }

        private static Bounds BoundsOf(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
#endif
