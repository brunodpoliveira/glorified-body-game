using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Experimental.Rendering;
using GlorifiedBody.Characters;
using GlorifiedBody.Editor.Characters;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// The import of every character FBX follows the measured travel of its clips (tools/characters_clips.py):
    /// a clip that travels gives its travel to the root motion, a clip that stays keeps its root in the pose,
    /// and no prefab applies root motion. The slide-back of 2026-10-21 came from a walk clip baked with its
    /// travel. A new class without its measurement file fails here before anyone sees it slide.
    /// </summary>
    public class CharacterImportTests
    {
        private static string[] CharacterFbxPaths()
        {
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { CharacterImportSettings.Folder.TrimEnd('/') });
            var paths = new System.Collections.Generic.List<string>();
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) paths.Add(path);
            }
            return paths.ToArray();
        }

        [Test]
        public void EveryCharacterFbx_HasItsClipMeasurement_AndTheImportFollowsIt()
        {
            string[] paths = CharacterFbxPaths();
            Assert.Greater(paths.Length, 0, "character FBX files under " + CharacterImportSettings.Folder);
            foreach (string path in paths)
            {
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                Assert.IsNotNull(importer, path + " imports as a model");
                ClipTravelFile measured = CharacterImportSettings.ReadClipTravel(path);
                Assert.IsNotNull(measured, $"{path}: {CharacterImportSettings.ClipsJsonPath(path)} exists (tools/characters.sh writes it)");
                ModelImporterClipAnimation[] clips = importer.clipAnimations;
                Assert.Greater(clips.Length, 0, path + " has clips");
                foreach (ModelImporterClipAnimation clip in clips)
                {
                    ClipTravel info = measured.Find(clip.name);
                    Assert.IsNotNull(info, $"{path}: the clip '{clip.name}' is measured");
                    string expected = info.travels ? "to the root motion (not baked)" : "baked into the pose";
                    Assert.AreEqual(!info.travels, clip.lockRootPositionXZ, $"{path} '{clip.name}': travel {info.travel:0.00} per cycle, root XZ {expected}");
                    Assert.AreEqual(!info.travels, clip.keepOriginalPositionXZ, $"{path} '{clip.name}': the XZ reference ({(info.travels ? "centre of mass" : "original")})");
                    Assert.IsTrue(clip.loopTime, $"{path} '{clip.name}': a loop");
                }
                foreach (ClipTravel info in measured.clips)
                {
                    bool present = false;
                    foreach (ModelImporterClipAnimation clip in clips)
                    {
                        if (string.Equals(clip.name, info.name, StringComparison.OrdinalIgnoreCase)) present = true;
                    }
                    Assert.IsTrue(present, $"{path}: the measured clip '{info.name}' is in the import");
                }
            }
        }

        [Test]
        public void TheMeasurement_FlagsTheWalkAndTheRun_NotTheIdle()
        {
            // The T19 guard: the source travels 1.53 m per walk cycle and 2.94 m per run cycle, the idle stays
            // (2026-10-21). Lucy was the case here until T49 (2026-11-16): her clips play in place now.
            ClipTravelFile measured = CharacterImportSettings.ReadClipTravel(CharacterImportSettings.Folder + "guard.fbx");
            Assert.IsNotNull(measured, "guard.clips.json");
            Assert.IsNotNull(measured.Find("idle"), "idle measured");
            Assert.IsNotNull(measured.Find("walk"), "walk measured");
            Assert.IsNotNull(measured.Find("run"), "run measured");
            Assert.IsFalse(measured.Find("idle").travels, "the idle stays");
            Assert.IsTrue(measured.Find("walk").travels, "the walk travels");
            Assert.IsTrue(measured.Find("run").travels, "the run travels");
            Assert.Greater(measured.Find("run").travel, measured.Find("walk").travel, "the run travels farther than the walk");
            Assert.Greater(measured.Find("walk").travel, 1f, "the walk travels over 1 m per cycle at 1 m scale");
        }

        /// <summary>
        /// The T49 Lucy (rounds 175, 178): the body (13,958 triangles) and the T27 Crown (2,800, its own material), 23
        /// bones, idle, walk and run in place, the 2048 map sets, the skin matte everywhere (round 24) and the gold veins
        /// metal.
        /// </summary>
        [Test]
        public void LucyBare_IsTheT49Model_InPlace_WithItsMaps_AndMatteSkin()
        {
            CheckT49Class("lucy_bare", travels: false, new[] { ("lucy_t49_base", 13958), ("crown_t27", 2800) },
                maxClothSmoothness: 0.3f, wantsMetal: true);
            Material crown = AssetDatabase.LoadAssetAtPath<Material>(CreateCharacterAssets.MaterialsFolder + "/lucy_bare_crown_t27.mat");
            Assert.IsNotNull(crown, "the Crown has its own material (round 178)");
            Assert.IsNotNull(crown.GetTexture("_BumpMap"), "the Crown's normal map (the T27 wear maps)");
            Assert.IsNotNull(crown.GetTexture("_MetallicGlossMap"), "the Crown's metallic-smoothness map");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CreateCharacterAssets.PrefabsFolder + "/lucy_bare.prefab");
            Renderer crownRenderer = null;
            foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true)) if (r.name == "crown_t27") crownRenderer = r;
            Assert.IsNotNull(crownRenderer, "the Crown's renderer in the prefab");
            Assert.AreEqual(crown, crownRenderer.sharedMaterial, "the Crown wears its own material");
        }

        /// <summary>The T49 guard, patient and nurse (round 178, the T26 full mesh + the T27 bake; the guard baked again in
        /// round 184 with the round shoulder patches): about 9,000 triangles, the walk and the run travel, the 2048 map set
        /// with the cloth capped at about 0.25 (ART_LESSONS §3 item 8). The guard wears the T55 gloves (8,286 with the old
        /// gloves cut out, a glove 2,000).</summary>
        [TestCase("guard", "guard_t49", 8286, 2000)]
        [TestCase("patient", "patient_t49", 8999, 0)]
        public void TheRound178Classes_AreT49Models_WithTheirMaps(string id, string mesh, int triangles, int glove)
        {
            CheckT49Class(id, travels: true, WithGloves(glove, (mesh, triangles)), maxClothSmoothness: 0.3f, wantsMetal: false, fingers: glove > 0);
        }

        /// <summary>The nurse (round 178; the T53 maps, round 215): the body (9,000) and the gear patch decal chest_patch (128).</summary>
        [Test]
        public void TheNurse_IsTheT49Model_WithItsChestPatch()
        {
            CheckT49Class("nurse", travels: true, new[] { ("nurse_t49", 9000), ("chest_patch", 128) }, maxClothSmoothness: 0.3f, wantsMetal: false);
        }

        /// <summary>
        /// The T49 Lucy guard (round 179): the body baked to 9,000 with the plain head cut off (8,349 triangles) and the
        /// T27 Crown (2,800, its own material), 23 bones, the clips in place like Lucy bare, the 2048 map sets.
        /// </summary>
        [Test]
        public void LucyGuard_IsTheT49Model_WithTheCrown_AndItsMaps()
        {
            CheckT49Class("lucy_guard", travels: false, new[] { ("lucy_guard_t49", 8349), ("crown_t27", 2800) },
                maxClothSmoothness: 0.3f, wantsMetal: false);
            Material crown = AssetDatabase.LoadAssetAtPath<Material>(CreateCharacterAssets.MaterialsFolder + "/lucy_guard_crown_t27.mat");
            Assert.IsNotNull(crown, "the Crown has its own material");
            Assert.IsNotNull(crown.GetTexture("_BumpMap"), "the Crown's normal map (the T27 wear maps)");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CreateCharacterAssets.PrefabsFolder + "/lucy_guard.prefab");
            SkinnedMeshRenderer crownRenderer = null;
            foreach (SkinnedMeshRenderer r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name == "crown_t27") crownRenderer = r;
            Assert.IsNotNull(crownRenderer, "the Crown's renderer in the prefab");
            Assert.AreEqual(crown, crownRenderer.sharedMaterial, "the Crown wears its own material");
            // The Crown is skinned 100 % to the head (round 178, CANON 2).
            Mesh mesh = crownRenderer.sharedMesh;
            string head = null;
            foreach (BoneWeight w in mesh.boneWeights)
            {
                Assert.GreaterOrEqual(w.weight0, 0.999f, "the Crown: one bone a vertex");
                string bone = crownRenderer.bones[w.boneIndex0].name;
                if (head == null) head = bone;
                Assert.AreEqual(head, bone, "the Crown: every vertex on the same bone");
            }
            Assert.AreEqual("mixamorig:Head", head, "the Crown rides the head bone");
        }

        /// <summary>The T49 lodge staff and toll guard (round 179): 8,999 triangles, the walk and the run travel, the map set.
        /// The toll guard wears the T55 gloves (8,206 with the old gloves cut out, a glove 2,000).</summary>
        [TestCase("lodge_staff", "lodge_staff_t49", 8999, 0)]
        [TestCase("toll_guard", "toll_guard_t49", 8206, 2000)]
        public void TheRound179Figures_AreT49Models_WithTheirMaps(string id, string mesh, int triangles, int glove)
        {
            CheckT49Class(id, travels: true, WithGloves(glove, (mesh, triangles)), maxClothSmoothness: 0.3f, wantsMetal: false, fingers: glove > 0);
        }

        /// <summary>The T49 fireman (round 181): the walk and the run travel, the cloth matte. The T55 gloves: the body 8,507
        /// with the old gloves cut out, a glove 2,000.</summary>
        [TestCase("fireman", "fireman_t49", 8507, 2000)]
        public void TheRound181Classes_AreT49Models_WithTheirMaps(string id, string mesh, int triangles, int glove)
        {
            CheckT49Class(id, travels: true, WithGloves(glove, (mesh, triangles)), maxClothSmoothness: 0.3f, wantsMetal: false, fingers: glove > 0);
        }

        /// <summary>
        /// The T53 soldier (round 215): the body guard_game (8,866: Bruno's hand edit cut the faces under the mask) and
        /// the S10 gas mask parts: the eyepiece rims and lenses, the filter, the valve and the speech disc. The T55 gloves
        /// (round of 2026-11-18): the body 8,129 with the old gloves cut out, a glove 2,000.
        /// </summary>
        [Test]
        public void TheSoldier_IsTheT53Model_WithTheGasMask()
        {
            CheckT49Class("soldier", travels: true, WithGloves(2000,
                ("guard_game", 8129), ("eyepiece_lens_left", 6), ("eyepiece_lens_right", 6), ("eyepiece_rim_left", 64),
                ("eyepiece_rim_right", 64), ("mask_filter", 208), ("mask_speech_disc", 144), ("mask_valve", 336)),
                maxClothSmoothness: 0.3f, wantsMetal: false, fingers: true);
        }

        /// <summary>
        /// The T49 lab worker (round 181): 8,999 triangles. The suit keeps its baked gloss with metal 0 (DEMO_PLAN §3.2
        /// "glossy light blue", round 181 CANON 1): no cloth cap for this class, the gloss must stay. The T55 gloves: the
        /// body 8,294 with the old gloves cut out, a glove 1,880 (its base cut off). The left glove imports 1,877: the seam
        /// snap (--snap-cuff) put the corners of 3 triangles on one point, and the import drops the 3 triangles with no area.
        /// </summary>
        [Test]
        public void TheLabWorker_IsTheT49Model_AndKeepsItsGlossySuit()
        {
            CheckT49Class("labworker", travels: true, WithGloves(1877, 1880, ("labworker_t49", 8294)), maxClothSmoothness: 1f, wantsMetal: false, minClothSmoothness: 0.6f, fingers: true);
        }

        /// <summary>
        /// Round 179 ("Speed up the clips"): in every T49 class controller the walk and the run play at the game speed
        /// over the speed of the clip's planted foot at x1. Round 185 ("From the bot reading"): that speed is the bot
        /// lucy's reading in play (pace_from_bot.json), for every T49 class. It stays within 15 % of the source measure
        /// (clips.json ground x the class height), so a bad reading shows. Lucy: the TankController speeds. The figures:
        /// the Invector AI speeds (ClassPace).
        /// </summary>
        [TestCase("lucy_bare", 1.70f, true)]
        [TestCase("lucy_guard", 1.70f, true)]
        [TestCase("guard", 1.80f, false)]
        [TestCase("patient", 1.68f, false)]
        [TestCase("nurse", 1.68f, false)]
        [TestCase("lodge_staff", 1.75f, false)]
        [TestCase("toll_guard", 1.82f, false)]
        [TestCase("labworker", 1.78f, false)]
        [TestCase("soldier", 1.80f, false)]
        [TestCase("fireman", 1.80f, false)]
        [TestCase("power_armour", 2.90f, false)]
        public void T49Clips_PlayAtTheGameSpeed(string id, float height, bool lucy)
        {
            ClipTravelFile measured = CharacterImportSettings.ReadClipTravel($"{CreateCharacterAssets.ModelsFolder}/{id}.fbx");
            Assert.IsNotNull(measured, id + ".clips.json");
            float walkGround = measured.Find("walk").ground, runGround = measured.Find("run").ground;
            Assert.Greater(walkGround, 0.3f, id + ": the walk's ground speed is measured (tools/characters_clips.py)");
            Assert.Greater(runGround, walkGround, id + ": the run's feet move faster than the walk's");
            float walkSpeed = lucy ? 1.6f : ClassPace.FigureWalkSpeed, runSpeed = lucy ? 3.6f : ClassPace.FigureRunSpeed;
            var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>($"Assets/_Game/Characters/Anim/{id}.controller");
            Assert.IsNotNull(controller, id + ".controller");
            float walkPace = CreateCharacterAssets.PaceOf(controller, 0.5f), runPace = CreateCharacterAssets.PaceOf(controller, 1f);
            CreateCharacterAssets.PlaySpeed inPlay = CreateCharacterAssets.ReadPaceFromBot()?.Find(id);
            Assert.IsNotNull(inPlay, id + ": a bot reading in " + CreateCharacterAssets.PacePath + " (tools/characters_pace.py)");
            Debug.Log($"[CharacterImportTests] {id} pace: walk x{walkPace:0.00} (feet in play {inPlay.walk:0.00} m/s at x1, source {walkGround * height:0.00}, game {walkSpeed:0.00}), run x{runPace:0.00} (feet in play {inPlay.run:0.00} m/s at x1, source {runGround * height:0.00}, game {runSpeed:0.00})");
            Assert.AreEqual(walkGround * height, inPlay.walk, walkGround * height * 0.15f, id + ": the walk's bot reading is near the source measure");
            Assert.AreEqual(runGround * height, inPlay.run, runGround * height * 0.15f, id + ": the run's bot reading is near the source measure");
            Assert.AreEqual(walkSpeed, inPlay.walk * walkPace, 0.02f, id + ": the walk's feet move at the game walk speed");
            Assert.AreEqual(runSpeed, inPlay.run * runPace, 0.02f, id + ": the run's feet move at the game run speed");
        }

        /// <summary>
        /// The T49 power armour (round 183, rigged again in round 185): 8,974 triangles (the voxel remesh before the bake), 2.90 m in the game, the walk
        /// and the run travel. The white plates keep their baked gloss (hard parts, metal 0), the black rubber joints are
        /// matte: no cloth cap for this class, and the gloss must stay. The T55 gloves: the body 8,774 with the old gloves cut
        /// out, a glove 1,989 (11 faces between two fingers cut).
        /// </summary>
        [Test]
        public void ThePowerArmour_IsTheT49Model_AndKeepsItsGlossyPlates()
        {
            CheckT49Class("power_armour", travels: true, WithGloves(1989, ("power_armour_t49", 8774), ("waist_gear", 128)), maxClothSmoothness: 1f, wantsMetal: false, minClothSmoothness: 0.6f, fingers: true);
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CreateCharacterAssets.CatalogPath);
            Assert.AreEqual(2.90f, catalog.Find("power_armour").height, 1e-3f, "DEMO_PLAN §3.2: 2.90 m");
        }

        /// <summary>
        /// The enemy prefabs of the T49 classes (Resources/Enemies, InvectorEnemyFactory) carry the current model: every
        /// skinned mesh is a mesh of the class FBX on disk. A model swap under the same file name leaves the old mesh
        /// reference in a prefab that was not built again, and the figure has no body in the game.
        /// </summary>
        [TestCase("guard_pistol", "guard")]
        [TestCase("guard_shield", "guard")]
        [TestCase("patient", "patient")]
        [TestCase("nurse", "nurse")]
        [TestCase("lodge_staff", "lodge_staff")]
        [TestCase("toll_guard_pistol", "toll_guard")]
        [TestCase("labworker", "labworker")]
        [TestCase("labworker_pistol", "labworker")]
        [TestCase("labworker_knife", "labworker")]
        [TestCase("soldier_pistol", "soldier")]
        [TestCase("soldier_rifle", "soldier")]
        [TestCase("soldier_gas", "soldier")]
        [TestCase("soldier_shield", "soldier")]
        [TestCase("soldier_shotgun", "soldier")]
        [TestCase("soldier_grenades", "soldier")]
        [TestCase("power_armour", "power_armour")]
        [TestCase("power_armour_guns", "power_armour")]
        public void T49EnemyPrefabs_WearTheCurrentModel(string kind, string classId)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Resources/Enemies/{kind}.prefab");
            Assert.IsNotNull(prefab, kind + ".prefab (InvectorEnemyFactory.BuildEnemyPrefabs)");
            string fbx = $"{CreateCharacterAssets.ModelsFolder}/{classId}.fbx";
            var meshes = new System.Collections.Generic.HashSet<Mesh>();
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(fbx)) if (o is Mesh m) meshes.Add(m);
            SkinnedMeshRenderer[] skins = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.Greater(skins.Length, 0, kind + ": a skinned mesh");
            foreach (SkinnedMeshRenderer skin in skins)
            {
                Assert.IsNotNull(skin.sharedMesh, $"{kind}/{skin.name}: a mesh");
                Assert.IsTrue(meshes.Contains(skin.sharedMesh), $"{kind}/{skin.name}: the mesh {skin.sharedMesh.name} comes from {fbx}");
            }
        }

        /// <summary>
        /// The T53 parts (round 215): every renderer of a class prefab wears the material of its map set in
        /// <class>.parts.json. The decals (the nurse's chest_patch, the armour's waist_gear) clip their alpha (only the
        /// patch shape shows). The soldier's mask parts sit 100 % on the head; the filter, the valve and the speech disc
        /// share one material with its normal map.
        /// </summary>
        [TestCase("lucy_bare")]
        [TestCase("lucy_guard")]
        [TestCase("guard")]
        [TestCase("patient")]
        [TestCase("nurse")]
        [TestCase("labworker")]
        [TestCase("soldier")]
        [TestCase("fireman")]
        [TestCase("power_armour")]
        [TestCase("lodge_staff")]
        [TestCase("toll_guard")]
        public void T53Parts_WearTheMaterialOfTheirMapSet(string id)
        {
            var stems = CreateCharacterAssets.ReadPartStems(id);
            Assert.Greater(stems.Count, 0, id + ".parts.json (tools/characters.sh)");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CreateCharacterAssets.PrefabsFolder}/{id}.prefab");
            Assert.IsNotNull(prefab, id + ".prefab");
            SkinnedMeshRenderer[] skins = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.AreEqual(stems.Count, skins.Length, id + ": one renderer for each mesh node of parts.json");
            foreach (SkinnedMeshRenderer skin in skins)
            {
                Assert.IsTrue(stems.TryGetValue(CreateCharacterAssets.PartName(skin.name), out string stem), $"{id}/{skin.name} is in parts.json");
                Material want = AssetDatabase.LoadAssetAtPath<Material>($"{CreateCharacterAssets.MaterialsFolder}/{stem}.mat");
                Assert.IsNotNull(want, stem + ".mat");
                Assert.AreEqual(want, skin.sharedMaterial, $"{id}/{skin.name} wears {stem}.mat");
                bool decal = stem == "nurse_chest_patch" || stem == "power_armour_waist_gear";
                Assert.AreEqual(decal, want.IsKeywordEnabled("_ALPHATEST_ON"), $"{stem}: the alpha clip {(decal ? "on (a decal)" : "off")}");
                Assert.AreEqual(decal ? 1f : 0f, want.GetFloat("_AlphaClip"), stem + ": _AlphaClip");
                Assert.IsNotNull(want.GetTexture("_BaseMap"), stem + ": the base colour");
                Assert.IsNotNull(want.GetTexture("_MetallicGlossMap"), stem + ": the metallic-smoothness map");
                if (decal)
                {
                    Assert.AreEqual(CharacterImportSettings.CutoutAlpha, want.GetFloat("_Cutoff"), 1e-4f, stem + ": the cutoff");
                    Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.AlphaTest, want.renderQueue, stem + ": the alpha-test queue");
                    var tex = (Texture2D)want.GetTexture("_BaseMap");
                    var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex));
                    Assert.AreEqual(TextureImporterAlphaSource.FromInput, importer.alphaSource, stem + ": the alpha from the file");
                    Assert.IsTrue(importer.DoesSourceTextureHaveAlpha(), stem + ": the file has an alpha channel");
                }
            }
            if (id == "soldier")
            {
                Material fittings = AssetDatabase.LoadAssetAtPath<Material>(CreateCharacterAssets.MaterialsFolder + "/soldier_mask_fittings.mat");
                Assert.IsNotNull(fittings, "soldier_mask_fittings.mat");
                Assert.IsNotNull(fittings.GetTexture("_BumpMap"), "the mask fittings' normal map");
                Assert.AreEqual(1024, fittings.GetTexture("_BaseMap").width, "the mask fittings' atlas at 1024");
                foreach (SkinnedMeshRenderer skin in skins)
                {
                    if (!skin.name.StartsWith("mask_") && !skin.name.StartsWith("eyepiece_")) continue;
                    foreach (BoneWeight w in skin.sharedMesh.boneWeights)
                    {
                        Assert.GreaterOrEqual(w.weight0, 0.999f, skin.name + ": one bone a vertex");
                        Assert.AreEqual("mixamorig:Head", skin.bones[w.boneIndex0].name, skin.name + ": every vertex on the head");
                    }
                }
            }
        }

        /// <summary>The 30 finger bones of a T55 hand (tools/characters_hands.py): three a finger, mixamo names.</summary>
        private static readonly string[] FingerBones = BuildFingerBones();

        private static string[] BuildFingerBones()
        {
            var names = new System.Collections.Generic.List<string>();
            foreach (string side in new[] { "Left", "Right" })
                foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring", "Pinky" })
                    for (int j = 1; j <= 3; j++) names.Add($"mixamorig:{side}Hand{finger}{j}");
            return names.ToArray();
        }

        /// <summary>The mesh list of a class with the T55 gloves (Bruno, 2026-11-17: "New hands first"): glove_L and glove_R,
        /// each with `glove` triangles. 0: no gloves, the list as given.</summary>
        private static (string mesh, int triangles)[] WithGloves(int glove, params (string mesh, int triangles)[] meshes)
        {
            return WithGloves(glove, glove, meshes);
        }

        /// <summary>The mesh list with the T55 gloves, the left and the right glove with their own triangle counts.</summary>
        private static (string mesh, int triangles)[] WithGloves(int left, int right, params (string mesh, int triangles)[] meshes)
        {
            if (left <= 0 && right <= 0) return meshes;
            var all = new System.Collections.Generic.List<(string, int)>(meshes) { ("glove_L", left), ("glove_R", right) };
            return all.ToArray();
        }

        private static void CheckT49Class(string id, bool travels, (string mesh, int triangles)[] meshes, float maxClothSmoothness, bool wantsMetal, float minClothSmoothness = 0f, bool fingers = false)
        {
            string fbx = CharacterImportSettings.Folder + id + ".fbx";
            ClipTravelFile measured = CharacterImportSettings.ReadClipTravel(fbx);
            Assert.IsNotNull(measured, id + ".clips.json");
            Assert.IsFalse(measured.Find("idle").travels, id + ": the idle stays");
            foreach (string clip in new[] { "walk", "run" })
            {
                Assert.IsNotNull(measured.Find(clip), $"{id}: {clip} measured");
                Assert.AreEqual(travels, measured.Find(clip).travels, $"{id}: the {clip} {(travels ? "travels" : "plays in place")} (travel {measured.Find(clip).travel:0.00})");
            }

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            Assert.IsNotNull(model, fbx);
            SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.AreEqual(meshes.Length, skins.Length, $"{id}: {meshes.Length} skinned mesh(es)");
            foreach ((string name, int count) in meshes)
            {
                SkinnedMeshRenderer skin = System.Array.Find(skins, k => k.name == name);
                Assert.IsNotNull(skin, $"{id}: the mesh {name}");
                int tris = skin.sharedMesh.triangles.Length / 3;
                Debug.Log($"[CharacterImportTests] {id}/{name}: {tris} triangles, {skin.bones.Length} bones");
                Assert.AreEqual(count, tris, $"{id}/{name}: triangles");
                if (!fingers)
                {
                    Assert.AreEqual(23, skin.bones.Length, $"{id}/{name}: 23 mixamo bones");
                    continue;
                }
                // The T55 rig (2026-11-18): the 23 mixamo bones and 15 finger bones a hand.
                Assert.AreEqual(23 + FingerBones.Length, skin.bones.Length, $"{id}/{name}: 23 mixamo bones and {FingerBones.Length} finger bones");
                var boneNames = new System.Collections.Generic.HashSet<string>();
                foreach (Transform bone in skin.bones) boneNames.Add(bone.name);
                foreach (string finger in FingerBones) Assert.IsTrue(boneNames.Contains(finger), $"{id}/{name}: the finger bone {finger}");
            }
            Avatar avatar = AssetDatabase.LoadAssetAtPath<Avatar>(fbx);
            Assert.IsTrue(avatar != null && avatar.isValid && avatar.isHuman, id + ": a valid Humanoid avatar");

            Material material = AssetDatabase.LoadAssetAtPath<Material>(CreateCharacterAssets.MaterialsFolder + "/" + id + ".mat");
            Assert.IsNotNull(material, id + ".mat (CreateCharacterAssets.BuildAll)");
            Texture baseMap = material.GetTexture("_BaseMap"), normal = material.GetTexture("_BumpMap"), ms = material.GetTexture("_MetallicGlossMap");
            Assert.IsNotNull(baseMap, id + ": the base colour");
            Assert.IsNotNull(normal, id + ": the normal map");
            Assert.IsNotNull(ms, id + ": the metallic-smoothness map");
            Assert.AreEqual(2048, baseMap.width, id + ": the maps at 2048");
            Assert.AreEqual(2048, normal.width, id + ": the normal map at 2048");
            Assert.IsTrue(material.IsKeywordEnabled("_NORMALMAP"), "_NORMALMAP");
            Assert.IsTrue(material.IsKeywordEnabled("_METALLICSPECGLOSSMAP"), "_METALLICSPECGLOSSMAP");
            var normalImporter = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal));
            Assert.AreEqual(TextureImporterType.NormalMap, normalImporter.textureType, id + ": the normal map imports as a normal map");
            var msImporter = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(ms));
            Assert.IsFalse(msImporter.sRGBTexture, id + ": the metallic-smoothness map is linear");
            // The smoothness is in the alpha: the import must keep it (with no alpha source the cloth shines, 2026-11-17).
            Assert.AreEqual(TextureImporterAlphaSource.FromInput, msImporter.alphaSource, id + ": the ms map keeps its alpha (the smoothness)");
            Assert.IsTrue(GraphicsFormatUtility.HasAlphaChannel(ms.graphicsFormat), $"{id}: the imported ms map has an alpha channel ({ms.graphicsFormat})");

            // The gloss rule (round 24, ART_LESSONS §3 item 8): read the file, the smoothness as the material shows it
            // (alpha x _Smoothness). The median of what is not metal (the skin, the cloth) is matte; the gloss stays on
            // the hard parts and the metal.
            var pixels = new Texture2D(2, 2);
            Assert.IsTrue(pixels.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(ms))), id + ": the ms map reads");
            Color32[] data = pixels.GetPixels32();
            var soft = new System.Collections.Generic.List<float>();
            var hard = new System.Collections.Generic.List<float>();
            int glossy = 0;
            for (int i = 0; i < data.Length; i += 7)
            {
                float smooth = data[i].a / 255f * material.GetFloat("_Smoothness");
                if (data[i].r < 128) { soft.Add(smooth); if (smooth > 0.5f) glossy++; } else hard.Add(smooth);
            }
            UnityEngine.Object.DestroyImmediate(pixels);
            soft.Sort(); hard.Sort();
            float softMedian = soft[soft.Count / 2];
            float softP90 = soft[soft.Count * 9 / 10];
            float hardShare = hard.Count / (float)(soft.Count + hard.Count);
            float hardMedian = hard.Count > 0 ? hard[hard.Count / 2] : 0f;
            Debug.Log($"[CharacterImportTests] {id} gloss: not metal smoothness median {softMedian:0.00}, p90 {softP90:0.00}, glossy (> 0.5) {glossy * 100f / soft.Count:0.0} %; metal {hardShare * 100f:0.0} %, smoothness median {hardMedian:0.00}");
            Assert.LessOrEqual(softMedian, maxClothSmoothness, id + ": the skin and the cloth are matte (about 0.25)");
            Assert.GreaterOrEqual(softMedian, minClothSmoothness, id + ": the baked gloss stays (no cap)");
            if (wantsMetal)
            {
                Assert.LessOrEqual(softP90, 0.3f, id + ": the whole skin is matte, the neck band too (round 178)");
                Assert.Greater(hardShare, 0.01f, id + ": the gold veins are metal");
                Assert.Greater(hardMedian, 0.5f, id + ": the gold is glossier than the skin");
            }
        }

        [Test]
        public void NoCharacterPrefab_AppliesRootMotion()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CreateCharacterAssets.CatalogPath);
            Assert.IsNotNull(catalog, "the catalog (CreateCharacterAssets.BuildAll)");
            Assert.Greater(catalog.entries.Count, 0, "classes in the catalog");
            foreach (CharacterEntry entry in catalog.entries)
            {
                Assert.IsNotNull(entry.prefab, entry.id + " has a prefab");
                Animator animator = entry.prefab.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(animator, entry.id + " has an Animator");
                Assert.IsFalse(animator.applyRootMotion, entry.id + ": the Animator applies no root motion (the controller moves the root)");
            }
        }

        /// <summary>
        /// Every Humanoid avatar keeps the reference pose of its own FBX (2026-11-17). A new model under the old node
        /// names kept the old pose: the guard's shoulder bones turned 179 degrees in every clip and its neck showed long
        /// and thin. CreateCharacterAssets.BuildAll maps a stale avatar again.
        /// </summary>
        [Test]
        public void EveryCharacterAvatar_KeepsTheReferencePoseOfItsFbx()
        {
            int checkedCount = 0;
            foreach (string path in CharacterFbxPaths())
            {
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null || importer.animationType != ModelImporterAnimationType.Human) continue;
                Assert.IsFalse(CharacterImportSettings.AvatarIsStale(path, out string reason), $"{path}: {reason} (run CreateCharacterAssets.BuildAll)");
                checkedCount++;
            }
            Assert.Greater(checkedCount, 0, "Humanoid character FBX files");
        }

        /// <summary>
        /// The effect of a stale reference pose, measured: the class's own idle at 0.5 s, played through its avatar,
        /// turns the shoulder bones only a little from the FBX rest (3.7 to 6.6 degrees on the fresh avatars). With the
        /// stale avatars of 2026-11-17 the guard's turned 178.9 degrees (its shoulders 5 cm low) and the power armour's 86.
        /// </summary>
        [Test]
        public void EveryOwnIdle_KeepsTheShoulderBonesNearTheirRest()
        {
            int checkedCount = 0;
            var report = new System.Text.StringBuilder();
            foreach (string path in CharacterFbxPaths())
            {
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null || importer.animationType != ModelImporterAnimationType.Human) continue;
                AnimationClip idle = null;
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset is AnimationClip clip && clip.name == "idle") idle = clip;
                if (idle == null) continue;
                GameObject figure = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                try
                {
                    Animator animator = figure.GetComponentInChildren<Animator>();
                    Assert.IsNotNull(animator, path + " has an Animator");
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.applyRootMotion = false;
                    Transform left = animator.GetBoneTransform(HumanBodyBones.LeftShoulder), right = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
                    Assert.IsNotNull(left, path + " maps the shoulders");
                    Quaternion leftRest = left.localRotation, rightRest = right.localRotation;
                    var graph = UnityEngine.Playables.PlayableGraph.Create("idle check");
                    try
                    {
                        graph.SetTimeUpdateMode(UnityEngine.Playables.DirectorUpdateMode.Manual);
                        var output = UnityEngine.Animations.AnimationPlayableOutput.Create(graph, "pose", animator);
                        var play = UnityEngine.Animations.AnimationClipPlayable.Create(graph, idle);
                        play.SetApplyFootIK(false);
                        play.SetTime(0.5);
                        output.SetSourcePlayable(play);
                        graph.Evaluate(0f);
                        float turn = Mathf.Max(Quaternion.Angle(leftRest, left.localRotation), Quaternion.Angle(rightRest, right.localRotation));
                        report.Append($"{System.IO.Path.GetFileNameWithoutExtension(path)} {turn:0.0}; ");
                        Assert.Less(turn, 20f, $"{path}: the shoulder bones turn {turn:0.0} degrees from rest in the idle (a stale avatar?)");
                    }
                    finally { graph.Destroy(); }
                    checkedCount++;
                }
                finally { UnityEngine.Object.DestroyImmediate(figure); }
            }
            Debug.Log("[CharacterImportTests] the shoulder bones in the own idle, degrees from rest: " + report);
            Assert.Greater(checkedCount, 0, "classes with an idle clip");
        }

        /// <summary>The check sees a reference bone moved by 5 % (an old model's proportions) and passes the pose as it is.</summary>
        [Test]
        public void TheReferencePoseCheck_SeesAMovedBone()
        {
            string path = CharacterImportSettings.Folder + "soldier.fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(importer, path);
            HumanDescription description = importer.humanDescription;
            Assert.IsFalse(CharacterImportSettings.ReferencePoseDiffers(model, description, out string reason), "the soldier as imported: " + reason);
            SkeletonBone[] moved = (SkeletonBone[])description.skeleton.Clone();
            int neck = Array.FindIndex(moved, b => b.name == "mixamorig:Neck");
            Assert.GreaterOrEqual(neck, 0, "the soldier's reference pose has the neck");
            moved[neck].position *= 1.05f;
            description.skeleton = moved;
            Assert.IsTrue(CharacterImportSettings.ReferencePoseDiffers(model, description, out reason), "a neck 5 % longer is seen");
            StringAssert.Contains("mixamorig:Neck", reason);
        }
    }
}
