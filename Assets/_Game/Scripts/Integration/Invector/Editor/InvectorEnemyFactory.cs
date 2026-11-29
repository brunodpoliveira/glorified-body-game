#if UNITY_EDITOR
using System.Collections.Generic;
using Invector.vCharacterController.AI;
using Invector.vCharacterController.AI.FSMBehaviour;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using GlorifiedBody.Characters;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Editor.Characters;
using GlorifiedBody.Enemy;

namespace GlorifiedBody.Integration.Invector.Build
{
    /// <summary>
    /// Builds the FSM soldiers from editor code (rule 6: Invector types stay in this namespace).
    ///
    /// The FSM asset (FSM_GB_Soldier) opens in Invector's FSM window: Idle (find the target) -> Engage (Move Or
    /// Shoot, our SoldierBrain) when the soldier is alerted (it saw Lucy, took a hit, heard an alert), back to Idle
    /// when it is not. The builder writes it again on every run.
    ///
    /// A soldier is the Invector AI body made the way Invector's "Create AI" window does it (vControlAI, its
    /// primary components, the FSM controller, the animator controller of the vendor shooter AI), on the T19
    /// model of its class. The model's own scale (1.8 for a 1.8 m figure) stays on the root, so the capsule and
    /// the agent take local sizes. Our side: Health (the real one, the corpse stays), LockOnTargetable (heavy for
    /// the power armour), DummyShooter (the telegraph gun), SoldierBrain, InvectorEnemyBody. Numbers PROPOSED.
    /// </summary>
    public static class InvectorEnemyFactory
    {
        public const string Folder = "Assets/_Game/AI";
        public const string FsmPath = Folder + "/FSM_GB_Soldier.asset";
        public const string AnimatorPath = "Assets/Invector-3rdPersonController/Shooter/Animator/Invector@ShooterMelee.controller";

        public sealed class Spec
        {
            public string classId = "soldier";
            public float health = 80f;
            public bool heavy;
            public float range = 10f;
            public float detectDistance = 12f;
            public DummyShooter.Weapon weapon = DummyShooter.Weapon.Pistol;
            public bool shield;
            public bool canMelee = true;
            /// <summary>Design §11.5: who runs. Guards at a fear of 3, soldiers and heavies never.</summary>
            public EnemyMorale.Rank rank = EnemyMorale.Rank.Soldier;
            /// <summary>An unarmed civilian (CivilianBrain): no gun, it runs, cowers and begs.</summary>
            public bool civilian;
            /// <summary>A civilian that stays where the room puts it (PatientBrain): the patient in her bed.</summary>
            public bool stayPut;
            /// <summary>A shaky shooter: the lock lands up to this far off her chest (DummyShooter.AimSpread), metres.</summary>
            public float aimSpread;
            /// <summary>The pistol in both hands, and the gun's tremble in degrees (EnemyGun.SetHold).</summary>
            public bool twoHanded;
            public float shakeDegrees;
        }

        /// <summary>The HP of a men in black agent: between the soldier (80) and the power armour (250), PROPOSED.</summary>
        public const float AgentHealth = 150f;

        public static Spec SpecFor(string classId)
        {
            switch (classId)
            {
                case "guard":
                case "toll_guard": return new Spec { classId = classId, health = 60f, rank = EnemyMorale.Rank.Guard }; // round 179: the navy guard of R3
                case "power_armour": return new Spec { classId = classId, health = 250f, heavy = true, range = 9f, rank = EnemyMorale.Rank.Heavy };
                // The men in black (DEMO_PLAN §14, rounds 405, 431, 443, 445, 455): one power each, no gun (Weapon.Power, AgentPower), the
                // draw from the box of roses (AgentDraw), the coat as a cloth (CoatCloth). Trained assets: they never run (rank Heavy for the
                // morale), but a power still lifts and throws them (not a heavy body). Her powers reach 12 m: so does his. PROPOSED.
                case "agent_warspite":
                case "agent_erebus":
                case "agent_orzabal":
                    return new Spec { classId = classId, health = AgentHealth, range = 12f, detectDistance = 14f, weapon = DummyShooter.Weapon.Power, canMelee = false, rank = EnemyMorale.Rank.Heavy };
                // The unarmed civilians (design §3.3): the lab workers and the nurses. PROPOSED health.
                case "labworker":
                case "lodge_staff": // round 179: the night manager of G19
                case "nurse": return new Spec { classId = classId, health = 30f, canMelee = false, civilian = true, rank = EnemyMorale.Rank.UnarmedCivilian };
                // The firemen (RULINGS round 526): unarmed civilians of the city with a FiremanBrain, not a CivilianBrain. FiremanDirector
                // brings them at runtime. PROPOSED health.
                case "fireman": return new Spec { classId = classId, health = 30f, canMelee = false, civilian = true, rank = EnemyMorale.Rank.UnarmedCivilian };
                default: return new Spec { classId = classId };
            }
        }

        // ── The enemy prefabs of the room kit (2026-10-26) ────────────

        /// <summary>The folder of the enemy prefabs: Resources, so EnemySpawn loads them; git-ignored (vendor data).</summary>
        public const string PrefabFolder = "Assets/_Game/Resources/Enemies";

        /// <summary>The kinds a room can place (EnemySpawn.kind): a class and its weapon.</summary>
        public static readonly string[] Kinds =
        {
            "soldier_pistol", "soldier_rifle", "soldier_gas", "soldier_shield", "guard_pistol", "guard_shield", "power_armour", "labworker", "nurse",
            "labworker_pistol", "labworker_knife", "patient",
            "soldier_shotgun", "soldier_grenades", "power_armour_guns", // the Dining Hall (rounds 121 and 122)
            "toll_guard_pistol", "lodge_staff", // round 179: the R3 guard and the G19 night manager (T49 models)
            "soldier_laser", // the Guard laser rifle of act 2 (T66, round 453) in the hands of the T70 Guard soldier (round 468); in no demo room
            "agent_warspite", "agent_erebus", "agent_orzabal", // the men in black of the later acts (T68, 2026-11-26): AGENT TEST only
            "fireman", // round 526: FiremanDirector spawns them after a fire
        };

        /// <summary>The spec of a kind: the class's spec with the kind's weapon and shield.</summary>
        public static Spec SpecForKind(string kind)
        {
            switch (kind)
            {
                case "soldier_rifle": { Spec s = SpecFor("soldier"); s.weapon = DummyShooter.Weapon.Rifle; return s; }
                case "soldier_gas": { Spec s = SpecFor("soldier"); s.weapon = DummyShooter.Weapon.GasLauncher; return s; }
                case "soldier_shield": { Spec s = SpecFor("soldier"); s.shield = true; return s; } // Bruno, 2026-11-05: "shield dude also needs to have a soldier variant"
                // The Dining Hall (round 122): the shotgunner (close range: its cone reaches 6 m, PROPOSED), the grenadier
                // (frag grenades), and the power armour as the autofire archetype (no grenades, no rockets in that fight).
                case "soldier_shotgun": { Spec s = SpecFor("soldier"); s.weapon = DummyShooter.Weapon.Shotgun; s.range = 6f; return s; }
                case "soldier_grenades": { Spec s = SpecFor("soldier"); s.weapon = DummyShooter.Weapon.GrenadeLauncher; return s; }
                case "power_armour_guns": { Spec s = SpecFor("power_armour"); s.weapon = DummyShooter.Weapon.ArmourGuns; s.range = 12f; return s; }
                // The Guard laser rifle (T66) and its stream (LaserStream, rounds 407, 445, 446), held by the T70 Guard soldier (round 468:
                // the class guard_soldier, the soldier's numbers). The kind keeps its name: LASER TEST, the bots and the holds use it.
                case "soldier_laser": { Spec s = SpecFor("guard_soldier"); s.weapon = DummyShooter.Weapon.Laser; return s; }
                case "guard_pistol": return SpecFor("guard");
                case "toll_guard_pistol": return SpecFor("toll_guard");
                case "lodge_staff": return SpecFor("lodge_staff");
                case "guard_shield": { Spec s = SpecFor("guard"); s.shield = true; return s; }
                case "power_armour": { Spec s = SpecFor("power_armour"); s.weapon = DummyShooter.Weapon.ArmourLaunchers; return s; }
                case "labworker": return SpecFor("labworker");
                case "agent_warspite":
                case "agent_erebus":
                case "agent_orzabal": return SpecFor(kind);
                case "nurse": return SpecFor("nurse");
                case "fireman": return SpecFor("fireman");
                // The armed civilians (2026-10-27, the design sweep's rank 6): lab workers that fight, and retreat at a
                // fear of 3 (design §11.5). The pistol: both hands, a shaking gun, a spread lock. The knife: melee only,
                // it runs at her. PROPOSED numbers.
                case "labworker_pistol":
                    return new Spec { classId = "labworker", health = 35f, range = 9f, weapon = DummyShooter.Weapon.Pistol, canMelee = false,
                        rank = EnemyMorale.Rank.ArmedCivilian, aimSpread = 0.35f, twoHanded = true, shakeDegrees = 3f };
                // The patient in her bed (rank 10, 2026-10-30): a civilian that never leaves its place.
                case "patient":
                    return new Spec { classId = "patient", health = 30f, canMelee = false, civilian = true, stayPut = true, rank = EnemyMorale.Rank.UnarmedCivilian };
                case "labworker_knife":
                    return new Spec { classId = "labworker", health = 35f, range = 1.8f, weapon = DummyShooter.Weapon.Knife, canMelee = true,
                        rank = EnemyMorale.Rank.ArmedCivilian };
                default: return SpecFor("soldier");
            }
        }

        /// <summary>The CPR's kneel: the vendor's Pick_Down (Basic_Actions), held at its low point (CorpseCare).</summary>
        private static AnimationClip KneelClip()
        {
            const string path = "Assets/Invector-3rdPersonController/Basic Locomotion/3D Models/Animations/Basic_Actions.fbx";
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is AnimationClip clip && clip.name == "Pick_Down") return clip;
            Debug.LogWarning("[InvectorEnemyFactory] no Pick_Down in " + path + ": the CPR kneels as a crouch.");
            return null;
        }

        /// <summary>
        /// Builds every kind as a prefab in Resources/Enemies, in a scratch scene: the FSM and the shot effects first,
        /// then each figure as BuildSoldier makes it, saved and removed. A room's EnemySpawn markers load them at run time.
        /// Batch: tools/unity.sh exec GlorifiedBody.Integration.Invector.Build.InvectorEnemyFactory.BuildEnemyPrefabs
        /// </summary>
        [MenuItem("GlorifiedBody/Content/Build Enemy Prefabs (after a vendor import)", priority = 22)]
        public static void BuildEnemyPrefabs()
        {
            // Some kinds only: -gbKinds power_armour,power_armour_guns
            string some = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbKinds", "");
            BuildEnemyPrefabs(string.IsNullOrEmpty(some) ? Kinds : some.Split(','));
        }

        /// <summary>
        /// Only the kinds of the T49 classes (a class with the map set, tools/characters.sh --maps): after a T49 model
        /// swap, the enemy prefabs of those classes are built again, and the others stay as they are. A prefab keeps
        /// the mesh of the model it was built from, so an old prefab has no body after the swap.
        /// Batch: tools/unity.sh exec GlorifiedBody.Integration.Invector.Build.InvectorEnemyFactory.BuildT49EnemyPrefabs
        /// </summary>
        [MenuItem("GlorifiedBody/Content/Build Enemy Prefabs of the T49 Classes", priority = 23)]
        public static void BuildT49EnemyPrefabs()
        {
            var kinds = new List<string>();
            foreach (string kind in Kinds)
            {
                string classId = SpecForKind(kind).classId;
                if (System.IO.File.Exists($"{CreateCharacterAssets.ModelsFolder}/{classId}_normal.png")) kinds.Add(kind);
            }
            Debug.Log($"[InvectorEnemyFactory] the T49 kinds: {string.Join(", ", kinds)}");
            BuildEnemyPrefabs(kinds.ToArray());
        }

        /// <summary>The prefabs of these kinds only (AgentTestSetup.BuildAgentsAndRoom).</summary>
        public static void BuildEnemyPrefabs(string[] kinds)
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
            {
                System.IO.Directory.CreateDirectory(PrefabFolder);
                AssetDatabase.Refresh();
            }
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            EnsureShotEffects();
            vFSMBehaviour fsm = BuildSoldierFsm();
            CharacterCatalog catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CreateCharacterAssets.CatalogPath);
            int built = 0;
            foreach (string kind in kinds)
            {
                GameObject figure = BuildSoldier(kind, SpecForKind(kind), Vector3.zero, 0f, catalog, fsm);
                if (figure == null) continue;
                string path = $"{PrefabFolder}/{kind}.prefab";
                PrefabUtility.SaveAsPrefabAsset(figure, path, out bool ok);
                Object.DestroyImmediate(figure);
                if (ok) built++;
                else Debug.LogError($"[InvectorEnemyFactory] the prefab {path} did not save.");
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[InvectorEnemyFactory] built {built} of {kinds.Length} enemy prefabs in {PrefabFolder}.");
        }

        // ── The FSM ───────────────────────────────────────────────────

        public static vFSMBehaviour BuildSoldierFsm()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game", "AI");
            AssetDatabase.DeleteAsset(FsmPath);
            var graph = ScriptableObject.CreateInstance<vFSMBehaviour>();
            graph.states = new List<vFSMState>();
            AssetDatabase.CreateAsset(graph, FsmPath);

            vFSMState entry = Node(graph, "Entry", new Vector2(40, 40), Color.green);
            entry.resetCurrentDestination = false;
            entry.useDecisions = false;
            entry.useActions = false;
            entry.canEditName = entry.canRemove = entry.canTranstTo = entry.canEditColor = entry.canSetAsDefault = false;
            entry.description = "This State Run Just in Start\n to init first state";
            vFSMState any = Node(graph, "AnyState", new Vector2(40, 140), Color.cyan);
            any.resetCurrentDestination = false;
            any.useActions = false;
            any.canEditName = any.canRemove = any.canTranstTo = any.canEditColor = any.canSetAsDefault = false;
            any.description = "This State Run after current state";

            vFSMState idle = Node(graph, "Idle", new Vector2(300, 40), new Color(0.5f, 0.7f, 1f));
            idle.description = "Unaware: looks for Lucy (sight). A hit or an alert also wakes it (SoldierBrain).";
            idle.actions.Add(Action<vAIFindTargetAction>(graph, "Find Target", vFSMComponentExecutionType.OnStateUpdate));

            vFSMState engage = Node(graph, "Engage", new Vector2(560, 40), new Color(1f, 0.45f, 0.35f));
            engage.description = "Alerted: move or shoot, never both (SoldierBrain). It knows where she is.";
            engage.actions.Add(Action<GbEngageAction>(graph, "Move Or Shoot", vFSMComponentExecutionType.OnStateUpdate | vFSMComponentExecutionType.OnStateExit));

            entry.defaultTransition = idle;
            Transition(idle, Decision<GbAlertedDecision>(graph, "Is Alerted"), engage, whenTrue: true);
            Transition(engage, Decision<GbAlertedDecision>(graph, "Is Alerted"), idle, whenTrue: false);

            graph.states.AddRange(new[] { entry, any, idle, engage });
            foreach (vFSMState state in graph.states)
            {
                state.parentGraph = graph;
                EditorUtility.SetDirty(state);
            }
            EditorUtility.SetDirty(graph);
            AssetDatabase.SaveAssets();
            return graph;
        }

        private static vFSMState Node(vFSMBehaviour graph, string name, Vector2 at, Color colour)
        {
            var state = ScriptableObject.CreateInstance<vFSMState>();
            state.name = name;
            state.nodeRect = new Rect(at.x, at.y, 180, 30);
            state.nodeColor = colour;
            state.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(state, graph);
            return state;
        }

        private static T Action<T>(vFSMBehaviour graph, string name, vFSMComponentExecutionType when) where T : vStateAction
        {
            T action = ScriptableObject.CreateInstance<T>();
            action.name = name;
            action.executionType = when;
            action.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(action, graph);
            return action;
        }

        private static T Decision<T>(vFSMBehaviour graph, string name) where T : vStateDecision
        {
            T decision = ScriptableObject.CreateInstance<T>();
            decision.name = name;
            decision.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(decision, graph);
            return decision;
        }

        private static void Transition(vFSMState from, vStateDecision decision, vFSMState to, bool whenTrue)
        {
            var transition = new vStateTransition(decision) { parentState = from, trueState = to };
            transition.decisions[0].trueValue = whenTrue;
            from.transitions.Add(transition);
        }

        // ── A soldier ─────────────────────────────────────────────────

        /// <summary>A soldier of the class at the point. A present object of the same name is replaced.</summary>
        /// <summary>The fireman's extinguisher (the stock prop of G19) in his right hand, no collider. The place in the hand is PROPOSED.</summary>
        private static void Extinguisher(Animator animator)
        {
            Transform hand = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Shared/Props/fire_extinguisher/PF_Shared_fire_extinguisher.prefab");
            if (hand == null || prefab == null) { Debug.LogWarning("[InvectorEnemyFactory] fireman: no right hand or no extinguisher prefab"); return; }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.name = "Extinguisher";
            model.transform.SetParent(hand, false);
            // The hand bone carries the model scale and the bone scales (the root is 1.8): the prop keeps its own size in the world.
            float handScale = Mathf.Max(0.0001f, hand.lossyScale.x);
            model.transform.localScale = Vector3.one / handScale;
            model.transform.localPosition = new Vector3(0f, -0.08f, 0.03f) / handScale;
            model.transform.localRotation = Quaternion.identity;
            Debug.Log($"[InvectorEnemyFactory] fireman: the extinguisher, hand scale {handScale:0.####}.");
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>
        /// The CO2 launcher of fireman B (Bruno, 2026-11-28: "add the launcher model to fireman B's hand", then "use the gas launcher
        /// instead"): the stock W5a of the gas soldier, off under the root. FiremanBrain shows it when B fights, its grip at his right hand.
        /// </summary>
        private static void FiremanLauncher(GameObject root)
        {
            GameObject prefab = GlorifiedBody.Editor.Props.StockWeapons.Load("gas_launcher");
            if (prefab == null) { Debug.LogWarning("[InvectorEnemyFactory] fireman: no stock gas launcher"); return; }
            var gun = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            gun.name = "Launcher";
            gun.transform.SetParent(root.transform, false);
            // The root carries the model scale (as BuildGun's StrippedVendorModel): the gun keeps its own size, the soldier's.
            // Bruno, 2026-11-28: "that grenade launcher is HUGE".
            float rootScale = Mathf.Max(0.01f, root.transform.lossyScale.y);
            gun.transform.localScale = Vector3.one / rootScale;
            Debug.Log($"[InvectorEnemyFactory] fireman: the stock gas launcher, root scale {rootScale:0.###}.");
            foreach (Collider c in gun.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (Renderer r in gun.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gun.SetActive(false);
        }

        /// <summary>
        /// The fire axe of fireman A (Bruno, 2026-11-28: "give the axe to fireman A, w10a"): the stock W10a (PF_Weapon_fire_axe, the
        /// root at the grip, the handle along +z), off under the root at its own size. FiremanBrain shows it for fireman A; AxeHold
        /// puts it across his chest in both fists.
        /// </summary>
        private static void FiremanAxe(GameObject root)
        {
            GameObject prefab = GlorifiedBody.Editor.Props.StockWeapons.Load("fire_axe");
            if (prefab == null) { Debug.LogWarning("[InvectorEnemyFactory] fireman: no stock fire axe"); return; }
            var axe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            axe.name = "Axe";
            axe.transform.SetParent(root.transform, false);
            axe.transform.localScale = Vector3.one / Mathf.Max(0.01f, root.transform.lossyScale.y);
            foreach (Collider c in axe.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (Renderer r in axe.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            axe.SetActive(false);
        }

        public static GameObject BuildSoldier(string name, Spec spec, Vector3 position, float yaw, CharacterCatalog catalog, vFSMBehaviour fsm)
        {
            GameObject old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);

            CharacterEntry entry = catalog != null ? catalog.Find(spec.classId) : null;
            if (entry == null || entry.prefab == null)
            {
                Debug.LogError($"[InvectorEnemyFactory] no prefab for the class '{spec.classId}'.");
                return null;
            }

            // The model with its Animator becomes the root (vAIMotor reads the Animator on its own object).
            var wrapper = (GameObject)PrefabUtility.InstantiatePrefab(entry.prefab);
            PrefabUtility.UnpackPrefabInstance(wrapper, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Animator animator = wrapper.GetComponentInChildren<Animator>();
            GameObject root = animator.gameObject;
            if (root != wrapper)
            {
                root.transform.SetParent(null, true);
                Object.DestroyImmediate(wrapper);
            }
            root.name = name;
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorPath);
            if (animator.runtimeAnimatorController == null) Debug.LogError($"[InvectorEnemyFactory] no animator controller at {AnimatorPath}.");
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // The Invector body, as vCreateAIWindow.Create builds it.
            var ai = root.AddComponent<vControlAI>();
            ai.CreatePrimaryComponents();
            Object.DestroyImmediate(ai);
            var fsmController = root.AddComponent<vFSMBehaviourController>();
            fsmController.fsmBehaviour = fsm;
            ai = root.AddComponent<vControlAI>();
            ai.CreateSecondaryComponents();
            root.tag = "Enemy";
            SetLayer(root, LayerMask.NameToLayer("Enemy"));

            // Sizes: the root carries the model scale, so local = world / scale.
            float scale = Mathf.Max(0.01f, root.transform.lossyScale.y);
            var capsule = root.GetComponent<CapsuleCollider>();
            capsule.height = entry.height / scale;
            capsule.radius = (spec.heavy ? 0.45f : 0.3f) / scale;
            capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
            var agent = root.GetComponent<NavMeshAgent>();
            agent.radius = capsule.radius;
            agent.height = capsule.height;
            agent.baseOffset = 0f;

            ai.SetDetectionLayer(LayerMask.GetMask("Player"));
            ai.SetDetectionTags(new List<string> { "Player" });
            ai.SetObstaclesLayer(LayerMask.GetMask("Default"));
            ai.SetLineOfSight(180f, 1f, spec.detectDistance, 4f);
            var aiSo = new SerializedObject(ai);
            // A fighter turns fast (Bruno, 2026-10-24: "they don't look like they're in combat at all").
            SetFloat(aiSo, "freeSpeed.rotationSpeed", 16f);
            SetFloat(aiSo, "strafeSpeed.rotationSpeed", 16f);
            SetFloat(aiSo, "_maxHealth", 100000f);
            SetFloat(aiSo, "_currentHealth", 100000f);
            // Off: Invector's cleanup destroys every MonoBehaviour on the object (our Health too).
            // InvectorEnemyBody lays the corpse down itself.
            SetBool(aiSo, "removeComponentsAfterDie", false);
            aiSo.ApplyModifiedPropertiesWithoutUndo();

            // Our side.
            Health health = root.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            SetFloat(healthSo, "maxHealth", spec.health);
            SetBool(healthSo, "destroyOnDeath", false);
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            LockOnTargetable target = root.AddComponent<LockOnTargetable>();
            var targetSo = new SerializedObject(target);
            // The chest of a 1.8 m soldier is 1.2 m; a taller class (the 2.6 m power armour) has a higher chest.
            SetFloat(targetSo, "fallbackHeight", Body.ChestHeight * Mathf.Max(1f, entry.height / 1.8f));
            SetBool(targetSo, "heavy", spec.heavy);
            SetBool(targetSo, "civilian", spec.civilian);
            targetSo.ApplyModifiedPropertiesWithoutUndo();
            // The subtitles name the speaker by the cast name: NURSE, LAB WORKER, SECURITY GUARD (Bruno, 2026-10-25).
            // Every body feeds her once dead (Bruno, 2026-10-30: HP only from feeding).
            root.AddComponent<GlorifiedBody.Interaction.FeedableBody>();
            var speaker = root.GetComponent<GlorifiedBody.Subtitles.Speaker>() ?? root.AddComponent<GlorifiedBody.Subtitles.Speaker>();
            speaker.DisplayName = entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : spec.classId.ToUpperInvariant();

            if (spec.civilian && spec.stayPut)
            {
                // It stays in its place: no flight, no care. It fears, trembles and dies like any civilian.
                root.AddComponent<Tremble>();
                root.AddComponent<PatientBrain>();
                root.AddComponent<InvectorEnemyBody>();
                EnemyMorale patientMorale = root.AddComponent<EnemyMorale>();
                var patientSo = new SerializedObject(patientMorale);
                patientSo.FindProperty("rank").enumValueIndex = (int)spec.rank;
                patientSo.ApplyModifiedPropertiesWithoutUndo();
                BuildRagdoll(root, animator);
                root.AddComponent<HitReactions>();
                return root;
            }
            if (spec.civilian)
            {
                // No gun, no fight: it backs away, runs after a kill, cowers, begs and trembles. Its death still
                // shocks the others (EnemyMorale). It tends bodies (CorpseCare): the nurse even in her sight.
                if (spec.classId == "fireman")
                {
                    // Round 526: neutral, no fear brain (FiremanBrain); the extinguisher in his right hand.
                    root.AddComponent<FiremanBrain>();
                    Extinguisher(animator);
                    FiremanLauncher(root);
                    FiremanAxe(root); // round 531: fireman A carries the stock fire axe W10a
                }
                else
                {
                    root.AddComponent<Tremble>();
                    CivilianBrain civilianBrain = root.AddComponent<CivilianBrain>();
                    var brainSo = new SerializedObject(civilianBrain);
                    SetBool(brainSo, "nurse", spec.classId == "nurse");
                    brainSo.ApplyModifiedPropertiesWithoutUndo();
                }
                root.AddComponent<InvectorEnemyBody>();
                EnemyMorale civilianMorale = root.AddComponent<EnemyMorale>();
                var civilianSo = new SerializedObject(civilianMorale);
                civilianSo.FindProperty("rank").enumValueIndex = (int)spec.rank;
                civilianSo.ApplyModifiedPropertiesWithoutUndo();
                root.AddComponent<CorpseCare>().SetKneelClip(KneelClip());
                BuildRagdoll(root, animator);
                root.AddComponent<HitReactions>(); // the flinch, the step, the hand on the wound (2026-10-27)
                return root;
            }

            DummyShooter gun = root.AddComponent<DummyShooter>();
            var gunSo = new SerializedObject(gun);
            // The killer id names the class and the weapon (the death screen: "soldier_rifle", then "soldier").
            gunSo.FindProperty("enemyId").stringValue = DummyShooter.KillerIdFor(spec.classId, spec.weapon);
            SetFloat(gunSo, "range", spec.range);
            SetBool(gunSo, "requireLineOfSight", true);
            gunSo.FindProperty("weapon").enumValueIndex = (int)spec.weapon;
            SetBool(gunSo, "canMelee", spec.canMelee);
            SetFloat(gunSo, "aimSpread", spec.aimSpread);
            gunSo.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<SoldierBrain>();
            root.AddComponent<InvectorEnemyBody>();
            // What a death does to the others (§11.4, §11.5), and the care of a dead colleague (not the heavies).
            EnemyMorale morale = root.AddComponent<EnemyMorale>();
            var moraleSo = new SerializedObject(morale);
            moraleSo.FindProperty("rank").enumValueIndex = (int)spec.rank;
            moraleSo.ApplyModifiedPropertiesWithoutUndo();
            if (spec.rank != EnemyMorale.Rank.Heavy) root.AddComponent<CorpseCare>().SetKneelClip(KneelClip());
            if (spec.rank == EnemyMorale.Rank.ArmedCivilian) root.AddComponent<Tremble>(); // its nerves (SoldierBrain)
            if (spec.weapon == DummyShooter.Weapon.Power) BuildAgent(root, spec.classId);
            else if (spec.weapon == DummyShooter.Weapon.Knife) BuildKnife(root);
            else BuildGun(root, scale, spec.weapon, spec.twoHanded);
            if (root.TryGetComponent(out EnemyGun hold) && (spec.twoHanded || spec.shakeDegrees > 0f))
            {
                hold.SetHold(spec.twoHanded, spec.shakeDegrees);
                EditorUtility.SetDirty(hold);
            }
            if (spec.shield) BuildShield(root, scale);
            // The ragdoll (Bruno, 2026-10-24): the lift, the throw and a full mk_warspite knock him down. A heavy
            // never falls alive (it only staggers), but every death plays out physically (Bruno, 2026-10-27): its
            // ragdoll acts at its death only.
            BuildRagdoll(root, animator, spec.heavy ? HeavyRagdollMass : RagdollMass, deathOnly: spec.heavy);
            // The answer to a hit that does not kill (2026-10-27): a heavy only flinches.
            HitReactions reactions = root.AddComponent<HitReactions>();
            reactions.SetHeavy(spec.heavy);
            EditorUtility.SetDirty(reactions);
            return root;
        }

        // ── A men in black agent ──────────────────────────────────────

        /// <summary>
        /// The agent's parts (2026-11-26): no gun. His one power (AgentPower, the kind from the class id), the box of roses and the draw
        /// (AgentDraw: the Warspite gauntlets travel in the box, round 431), the coat as a cloth (CoatCloth, round 455), and the street
        /// look until the draw (AgentLook, T69).
        /// </summary>
        private static void BuildAgent(GameObject root, string classId)
        {
            AgentPower.Kind kind = AgentPower.KindOf(classId) ?? AgentPower.Kind.Warspite;
            AgentPower power = root.AddComponent<AgentPower>();
            power.Power = kind;
            EditorUtility.SetDirty(power);
            AgentDraw draw = root.AddComponent<AgentDraw>();
            draw.hideWeaponUntilDraw = kind == AgentPower.Kind.Warspite;
            EditorUtility.SetDirty(draw);
            root.AddComponent<CoatCloth>();
            string street = BuildStreetLook(root, classId);
            Debug.Log($"[InvectorEnemyFactory] {root.name}: agent {power.PowerName}, the box of roses, the coat cloth, {street}.");
        }

        /// <summary>
        /// The street look of an agent (T69, rounds 405, 464): the model of its street class (agent_street_&lt;agent&gt;) as a child
        /// (AgentLook.StreetName) at the root, without its Animator; AgentLook puts the battle pose on it each frame and changes to the
        /// battle look at the draw. No street class in the catalog: he wears the battle look from the start (the log says so).
        /// </summary>
        private static string BuildStreetLook(GameObject root, string classId)
        {
            string streetId = CreateCharacterAssets.StreetClassOf(classId);
            CharacterCatalog catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CreateCharacterAssets.CatalogPath);
            CharacterEntry entry = catalog != null && streetId != null ? catalog.Find(streetId) : null;
            AgentLook look = root.AddComponent<AgentLook>();
            if (entry == null || entry.prefab == null)
            {
                Debug.LogWarning($"[InvectorEnemyFactory] {root.name}: no street look ({streetId}: run tools/characters.sh {streetId}, then CreateCharacterAssets.BuildAgents).");
                return "NO street look";
            }
            var wrapper = (GameObject)PrefabUtility.InstantiatePrefab(entry.prefab);
            PrefabUtility.UnpackPrefabInstance(wrapper, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Animator animator = wrapper.GetComponentInChildren<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                Object.DestroyImmediate(wrapper);
                Debug.LogError($"[InvectorEnemyFactory] {root.name}: the street look {streetId} has no humanoid avatar.");
                return "NO street look";
            }
            Avatar avatar = animator.avatar;
            GameObject model = animator.gameObject;
            Vector3 scale = model.transform.lossyScale;
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            Vector3 parent = root.transform.lossyScale;
            model.transform.localScale = new Vector3(scale.x / parent.x, scale.y / parent.y, scale.z / parent.z);
            model.name = AgentLook.StreetName;
            Object.DestroyImmediate(animator);
            if (wrapper != model) Object.DestroyImmediate(wrapper);
            SetLayer(model, root.layer);
            look.Setup(model, avatar);
            EditorUtility.SetDirty(look);
            return $"the street look {streetId}";
        }

        // ── The ragdoll ───────────────────────────────────────────────

        public const float RagdollMass = 60f; // kg, PROPOSED
        public const float HeavyRagdollMass = 220f; // kg, the power armour, PROPOSED

        /// <summary>
        /// The ragdoll from HumanoidRagdoll (the parts of Unity's ragdoll wizard, built by our editor code). Then
        /// every bone body is kinematic with its collider off (EnemyRagdoll turns them on when he goes limp), on the
        /// BodyPart layer (it hits the room and other ragdolls, not her and not the capsules).
        /// </summary>
        public static void BuildRagdoll(GameObject root, Animator animator, float mass = RagdollMass, bool deathOnly = false)
        {
            GlorifiedBody.Characters.HumanoidRagdoll.Result built = GlorifiedBody.Characters.HumanoidRagdoll.Build(animator, mass);
            if (built.Error != "")
            {
                Debug.LogError($"[InvectorEnemyFactory] the ragdoll of {root.name}: {built.Error}");
                return;
            }
            Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);
            Transform hips = Bone(HumanBodyBones.Hips);
            Rigidbody rootBody = root.GetComponent<Rigidbody>();
            var bones = new List<Rigidbody>();
            foreach (Rigidbody body in hips.GetComponentsInChildren<Rigidbody>(true))
            {
                // Only the builder's bodies: the hips and the bones with a joint (not a gun or a shield part).
                if (body == rootBody || (body.transform != hips && body.GetComponent<CharacterJoint>() == null && body.GetComponent<ConfigurableJoint>() == null)) continue;
                bones.Add(body);
            }
            // Parents before children: EnemyRagdoll puts the bones back in this order.
            bones.Sort((a, b) => Depth(a.transform).CompareTo(Depth(b.transform)));
            int bodyPart = LayerMask.NameToLayer("BodyPart");
            foreach (Rigidbody body in bones)
            {
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.None;
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                Collider c = body.GetComponent<Collider>();
                if (c != null) c.enabled = false;
                if (body.TryGetComponent(out CharacterJoint joint)) joint.enableProjection = true;
                body.gameObject.layer = bodyPart;
            }
            EnemyRagdoll ragdoll = root.GetComponent<EnemyRagdoll>() ?? root.AddComponent<EnemyRagdoll>();
            ragdoll.Bind(bones.ToArray());
            ragdoll.SetDeathOnly(deathOnly);
            EditorUtility.SetDirty(ragdoll);
            Debug.Log($"[InvectorEnemyFactory] ragdoll of {root.name}: {bones.Count} bones, {mass} kg{(deathOnly ? ", death only" : "")}.");
        }

        private static int Depth(Transform t)
        {
            int d = 0;
            for (Transform p = t.parent; p != null; p = p.parent) d++;
            return d;
        }

        // ── The gun and the shot effects ──────────────────────────────

        public const string GunPrefabPath = "Assets/Invector-FSMAIController/Prefabs/Weapons/AI_Handgun.prefab";
        public const string RiflePrefabPath = "Assets/Invector-FSMAIController/Prefabs/Weapons/AI_vAssaultRifle.prefab";
        public const string LauncherPrefabPath = "Assets/Invector-FSMAIController/Prefabs/Weapons/AI_vShotgun.prefab"; // the placeholder launcher
        public const string ShieldPrefabPath = "Assets/Invector-FSMAIController/Prefabs/Weapons/AI_vGreatShield.prefab";
        private const string MeleeAudio = "Assets/Invector-3rdPersonController/Melee Combat/Audio/";
        private const string ExplosionPath = "Assets/Invector-3rdPersonController/Shooter/Prefabs/Particles/Explosion/Explosion_Air.prefab";
        private const string SmokeGrenadePath = "Assets/Invector-3rdPersonController/Shooter/Scripts/ThrowSystem/Prefabs/Grenades/vSmokeGrenade.prefab";
        private const string RpgPath = "Assets/Invector-3rdPersonController/Shooter/3DModels/Weapons/vWeaponsNew/prefabs/vRPG.prefab";
        public const string GasSmokePath = "Assets/_Game/Effects/GasCloud_Smoke.prefab";
        public const string EffectsPath = "Assets/_Game/Resources/Effects/shot_effects.asset";
        private const string WeaponAudio = "Assets/Invector-3rdPersonController/Shooter/Audio/Weapons/";
        private const string ImpactFolder = "Assets/Invector-3rdPersonController/Shooter/Scripts/DecalManager/BulletEffect/Resources/prefabs/";
        private const string ImpactPath = ImpactFolder + "impactConcrete.prefab";
        private const string ImpactAudio = "Assets/_Game/Audio/Impacts/";
        private const string GameWeaponAudio = "Assets/_Game/Audio/Weapons/"; // T50, in the public repo

        /// <summary>
        /// The vendor AI handgun without its scripts and colliders: the mesh, the flash and smoke particles, the
        /// light, the audio source. EnemyGun places it at the right hand every frame.
        /// </summary>
        private static void BuildGun(GameObject root, float rootScale, DummyShooter.Weapon weapon, bool twoHanded = false)
        {
            // The launchers (frag, gas) stand on the vendor shotgun. Every power armour holds the pod gun (Bruno, 2026-11-24: "the
            // test doesn't give it the correct firearm"); the launcher kind fires its grenades and rockets from it.
            bool launcher = weapon == DummyShooter.Weapon.GrenadeLauncher || weapon == DummyShooter.Weapon.GasLauncher;
            bool longGun = weapon == DummyShooter.Weapon.Rifle || weapon == DummyShooter.Weapon.Shotgun || weapon == DummyShooter.Weapon.ArmourGuns
                || weapon == DummyShooter.Weapon.ArmourLaunchers || weapon == DummyShooter.Weapon.Laser; // the vendor rifle stands in
            string path = longGun ? RiflePrefabPath : launcher ? LauncherPrefabPath : GunPrefabPath;
            // The vendor animator's weapon set: handgun 1, rifle 2, shotgun 3 (the vendor prefabs' upperBodyID).
            int animatorId = longGun ? 2 : launcher ? 3 : 1;
            GameObject gun = StrippedVendorModel(path, "Gun", root, rootScale);
            if (gun == null) return;
            // The left-hand grip stays on the long guns and the two-hand pistol (EnemyGun holds them with both hands).
            foreach (string unused in weapon == DummyShooter.Weapon.Pistol && !twoHanded ? new[] { "AimReference", "leftHandIK" } : new[] { "AimReference" })
            {
                Transform t = FindDeep(gun.transform, unused);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            StockGun(gun, StockGunThing(weapon));
            SetLayer(gun, LayerMask.NameToLayer("Enemy"));

            var flashes = new List<ParticleSystem>();
            ParticleSystem smoke = null;
            foreach (ParticleSystem ps in gun.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.playOnAwake = false;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                bool top = ps.transform.parent == null || ps.transform.parent.GetComponent<ParticleSystem>() == null;
                if (!top) continue;
                if (ps.name.StartsWith("Smoke")) smoke = ps;
                else if (ps.name.StartsWith("Fire")) flashes.Add(ps);
            }
            Light light = gun.GetComponentInChildren<Light>(true);
            if (light != null) light.enabled = false;
            AudioSource source = gun.GetComponentInChildren<AudioSource>(true);
            if (source == null) source = gun.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.minDistance = 1.5f;
            source.maxDistance = 40f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            Transform muzzle = FindDeep(gun.transform, "muzzle");
            if (muzzle == null) Debug.LogWarning("[InvectorEnemyFactory] the gun has no muzzle: the shot leaves the chest.");

            EnemyGun enemyGun = root.AddComponent<EnemyGun>();
            enemyGun.Bind(gun.transform, muzzle, flashes.ToArray(), smoke, light, source, animatorId, animatorId);
            EditorUtility.SetDirty(enemyGun);
        }

        /// <summary>The stock gun of a weapon kind (StockWeapons: the T51 picks and the T57 armour gun), or null: the vendor gun stays.</summary>
        public static string StockGunThing(DummyShooter.Weapon weapon)
        {
            switch (weapon)
            {
                case DummyShooter.Weapon.Pistol: return "pistol";              // W1a
                case DummyShooter.Weapon.Rifle: return "assault_rifle";        // W2b
                case DummyShooter.Weapon.Shotgun: return "shotgun";            // W3a
                case DummyShooter.Weapon.GrenadeLauncher: return "grenade_launcher"; // W4b
                case DummyShooter.Weapon.GasLauncher: return "gas_launcher";   // W5a
                case DummyShooter.Weapon.ArmourGuns:
                case DummyShooter.Weapon.ArmourLaunchers: return "armour_gun"; // T57, the pod gun of the power armour (round 274; the launcher kind since 2026-11-24)
                case DummyShooter.Weapon.Laser: return "laser_rifle";          // T66, the Guard laser rifle (round 453)
                default: return null;
            }
        }

        /// <summary>
        /// The stock gun in place of the vendor mesh (T51, 2026-11-17). The vendor gun's root stays: it is the palm of
        /// Invector's Handler, so the measured holds (HoldOffsets) still fit. Its meshes go, and the stock prefab goes
        /// under the root with its grip at the root and its barrel along +z (the vendor barrel). The vendor muzzle,
        /// with the flash, the smoke and the light, moves to the stock muzzle; the vendor leftHandIK moves to the stock
        /// support point (a long gun). False without the stock prefab (tools/weapons_stock.sh): the vendor mesh stays.
        /// </summary>
        private static bool StockGun(GameObject gun, string thing)
        {
            GameObject prefab = thing != null ? GlorifiedBody.Editor.Props.StockWeapons.Load(thing) : null;
            if (prefab == null) return false;
            foreach (MeshRenderer r in gun.GetComponentsInChildren<MeshRenderer>(true)) Object.DestroyImmediate(r);
            foreach (SkinnedMeshRenderer r in gun.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Object.DestroyImmediate(r);
            foreach (MeshFilter f in gun.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(f);
            var stock = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(stock, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var children = new List<Transform>();
            foreach (Transform child in stock.transform) children.Add(child);
            foreach (Transform child in children) child.SetParent(gun.transform, false);
            GunCable cableLook = stock.GetComponent<GunCable>();
            Mesh linkMesh = cableLook != null ? cableLook.LinkMesh : null;
            Material linkMaterial = cableLook != null ? cableLook.LinkMaterial : null;
            int linkCount = cableLook != null ? cableLook.Links : 0;
            float linkLength = cableLook != null ? cableLook.LinkLength : 0f;
            Object.DestroyImmediate(stock);
            children[0].name = "StockModel";
            children[0].SetAsFirstSibling(); // the first Renderer under the gun is the gun (Drop sizes its collider by it), not a flash particle
            Transform stockMuzzle = children.Find(c => c.name == "muzzle"), support = children.Find(c => c.name == "support"), grip = children.Find(c => c.name == "grip");
            Transform plug = children.Find(c => c.name == "cable"); // the laser rifle's cable point (found before the other points go)
            if (stockMuzzle != null) stockMuzzle.name = "stock_muzzle"; // so the vendor muzzle is the one FindDeep finds
            Transform muzzle = FindDeep(gun.transform, "muzzle");
            if (muzzle != null && stockMuzzle != null)
            {
                Vector3 shift = stockMuzzle.position - muzzle.position;
                // The flash, the smoke and the light keep their place at the muzzle.
                foreach (ParticleSystem ps in gun.GetComponentsInChildren<ParticleSystem>(true))
                    if (ps.transform.parent == null || ps.transform.parent.GetComponentInParent<ParticleSystem>() == null) ps.transform.position += shift;
                foreach (Light l in gun.GetComponentsInChildren<Light>(true)) l.transform.position += shift;
                muzzle.position = stockMuzzle.position;
                Object.DestroyImmediate(stockMuzzle.gameObject);
            }
            Transform left = FindDeep(gun.transform, "leftHandIK");
            if (left != null && support != null) left.position = support.position;
            if (support != null) Object.DestroyImmediate(support.gameObject);
            if (grip != null) Object.DestroyImmediate(grip.gameObject); // the root is the grip (a knife reads "grip"; a gun must not)
            if (linkMesh != null && plug != null) Cable(gun, plug, linkMesh, linkMaterial, linkCount, linkLength);
            Debug.Log($"[InvectorEnemyFactory] gun: the stock {thing} in place of the vendor mesh; muzzle {(muzzle != null ? muzzle.localPosition.ToString("F3") : "none")}, leftHandIK {(left != null ? left.localPosition.ToString("F3") : "none")}.");
            return true;
        }

        /// <summary>The PLACEHOLDER battery pack (T66, round 447): its size in metres, and how far behind and under the chest bone it sits. PROPOSED.</summary>
        public static readonly Vector3 PackSize = new Vector3(0.24f, 0.30f, 0.10f);
        private const float PackBack = 0.17f, PackDown = 0.08f;

        /// <summary>The battery pack mesh of a class model (T70, the Guard soldier): the cable plugs into it, no placeholder.</summary>
        public const string ModelPackName = "guard_pack";
        /// <summary>The cable port on the model pack (T70): its radius and length (a short dark collar), and how far under the pack top it sits. PROPOSED.</summary>
        public const float PortRadius = 0.013f, PortLength = 0.022f, PortBelowTop = 0.035f;

        /// <summary>
        /// The power cable of a gun (the laser rifle, round 447): the GunCable on the gun from the plug to a socket on the holder's
        /// battery pack, round the torso (the hips to the upper chest). The pack of the model when the class has one (T70: guard_pack,
        /// ModelPort); else a PLACEHOLDER pack on his back (a dark box under the chest bone, no collider), its socket at the lower
        /// right corner.
        /// </summary>
        private static void Cable(GameObject gun, Transform plug, Mesh linkMesh, Material linkMaterial, int links, float linkLength)
        {
            Transform root = gun.transform.parent != null ? gun.transform.parent : gun.transform;
            Animator animator = root.GetComponentInChildren<Animator>();
            Transform Bone(HumanBodyBones b) => animator != null ? animator.GetBoneTransform(b) : null;
            Transform chest = Bone(HumanBodyBones.UpperChest);
            if (chest == null) chest = Bone(HumanBodyBones.Chest);
            if (chest == null) chest = Bone(HumanBodyBones.Spine);
            Transform hips = animator != null ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (chest == null) { Debug.LogWarning($"[InvectorEnemyFactory] {root.name}: no chest bone, the cable hangs from the plug."); }
            Transform socket = ModelPort(root, linkMaterial, out string where);
            if (socket == null && chest != null)
            {
                var pack = new GameObject("BatteryPack_PLACEHOLDER").transform;
                Vector3 back = -root.forward, up = Vector3.up;
                pack.SetPositionAndRotation(chest.position + back * PackBack - up * PackDown, Quaternion.LookRotation(root.forward, up));
                pack.SetParent(chest, true);
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(box.GetComponent<Collider>());
                box.name = "Box";
                box.transform.SetParent(pack, false);
                box.transform.localScale = PackSize;
                if (linkMaterial != null) box.GetComponent<MeshRenderer>().sharedMaterial = linkMaterial;
                socket = new GameObject("cable_socket").transform;
                socket.SetParent(pack, false);
                socket.localPosition = new Vector3(PackSize.x * 0.35f, -PackSize.y * 0.5f - 0.01f, -PackSize.z * 0.2f);
                socket.localRotation = Quaternion.Euler(90f, 0f, 0f); // the cable leaves the socket downward
                SetLayer(pack.gameObject, LayerMask.NameToLayer("Enemy"));
                where = "the PLACEHOLDER pack on his back";
            }
            var cable = gun.AddComponent<GunCable>();
            cable.Bind(plug, socket, hips, chest, linkMesh, linkMaterial, links, linkLength);
            EditorUtility.SetDirty(cable);
            Debug.Log($"[InvectorEnemyFactory] {root.name}: the cable, {links} links of {linkLength:0.000} m from the plug to {(socket != null ? where : "nothing")}.");
        }

        /// <summary>
        /// The cable port on the battery pack of the model (T70, the Guard soldier): the guard_pack mesh is rigid on one bone (Spine2),
        /// so its rest vertices are the bone's frame times the bind pose. The box of those vertices in his frame (x right, y up, z
        /// forward) gives the port: on the pack's right side (the rifle side; the mask hose goes into the top port on the left), 3.5 cm
        /// under the top, in the middle of its depth. A short dark collar (the cable material) marks it; the socket "cable_socket" is at
        /// the collar's outer end, under the pack's bone, its forward out to the right. Null when the class has no pack mesh.
        /// </summary>
        private static Transform ModelPort(Transform root, Material material, out string where)
        {
            where = "";
            SkinnedMeshRenderer pack = null;
            foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name == ModelPackName) { pack = r; break; }
            if (pack == null || pack.sharedMesh == null) return null;
            Mesh mesh = pack.sharedMesh;
            Transform[] bones = pack.bones;
            Matrix4x4[] binds = mesh.bindposes;
            BoneWeight[] weights = mesh.boneWeights;
            Vector3[] vertices = mesh.vertices;
            if (vertices.Length == 0 || weights.Length != vertices.Length) { Debug.LogWarning($"[InvectorEnemyFactory] {root.name}: the pack mesh has no weights: no port."); return null; }
            int boneIndex = weights[0].boneIndex0;
            if (boneIndex < 0 || boneIndex >= bones.Length || boneIndex >= binds.Length || bones[boneIndex] == null) return null;
            Transform bone = bones[boneIndex];
            Matrix4x4 toWorld = bone.localToWorldMatrix * binds[boneIndex];
            Quaternion frame = Quaternion.LookRotation(Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized, Vector3.up);
            Quaternion toFrame = Quaternion.Inverse(frame);
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            int others = 0;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (weights[i].boneIndex0 != boneIndex || weights[i].weight0 < 0.99f) others++;
                Vector3 p = toFrame * (toWorld.MultiplyPoint3x4(vertices[i]) - root.position);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            if (others > 0) Debug.LogWarning($"[InvectorEnemyFactory] {root.name}: {others} pack vertices are not on {bone.name} alone: the port follows {bone.name}.");
            float midZ = (min.z + max.z) * 0.5f, y = max.y - PortBelowTop;
            Vector3 Out(float x) => root.position + frame * new Vector3(x, y, midZ);
            Quaternion outward = frame * Quaternion.LookRotation(Vector3.right, Vector3.up);

            var port = new GameObject("cable_port").transform;
            port.SetPositionAndRotation(Out(max.x), frame); // the port in his frame (the holds bot views the cable from the pack's right and back)
            port.SetParent(bone, true);
            GameObject collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(collar.GetComponent<Collider>());
            collar.name = "Collar";
            collar.transform.SetParent(port, true);
            collar.transform.SetPositionAndRotation(Out(max.x + PortLength * 0.5f - 0.004f), outward * Quaternion.Euler(90f, 0f, 0f)); // the cylinder's axis (y) out to the right, 4 mm in the pack
            Vector3 world = new Vector3(PortRadius * 2f, PortLength * 0.5f, PortRadius * 2f);
            Vector3 parent = collar.transform.parent.lossyScale;
            collar.transform.localScale = new Vector3(world.x / parent.x, world.y / parent.y, world.z / parent.z);
            if (material != null) collar.GetComponent<MeshRenderer>().sharedMaterial = material;
            var socket = new GameObject("cable_socket").transform;
            socket.SetParent(port, true);
            socket.SetPositionAndRotation(Out(max.x + PortLength - 0.004f), outward);
            SetLayer(port.gameObject, LayerMask.NameToLayer("Enemy"));
            where = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "the port on the right of the model pack (box {0:0.00} x {1:0.00} x {2:0.00} m, the socket {3:0.00} m up, {4:0.00} m behind, on {5})",
                max.x - min.x, max.y - min.y, max.z - min.z, socket.position.y - root.position.y, -Vector3.Dot(socket.position - root.position, frame * Vector3.forward), bone.name);
            return socket;
        }

        public const string KnifeMaterialFolder = "Assets/_Game/Rendering/Materials";

        public const string ShortSwordPath = "Assets/Invector-3rdPersonController/Melee Combat/3DModels/vMeleeWeapons/vSword/SwordV_short.fbx";
        public const float KnifeLength = 0.45f;  // metres, pommel to tip, PROPOSED (0.32 until 2026-11-17: Bruno, the blade must read at the play camera; T51 brings the stock knife)
        public const float KnifeGripBack = 0.06f; // metres of the knife behind the hand point

        /// <summary>
        /// The knife of the knife lab worker. Invector has no knife (Bruno, 2026-10-29: use a vendor melee weapon as
        /// one): its short sword, made KnifeLength long, the blade forward (+z), the grip at the hand point, the tip the
        /// "muzzle" EnemyGun points along the strike. Without the vendor model: a PLACEHOLDER of two boxes. The vendor
        /// animator keeps its unarmed set (upper body 0): the strike is the vendor attack plus the overhead stab.
        /// </summary>
        private static void BuildKnife(GameObject root)
        {
            float scale = Mathf.Max(0.01f, root.transform.lossyScale.y);
            var knife = new GameObject("Gun"); // the same name as the gun models
            knife.transform.SetParent(root.transform, false);
            knife.transform.localScale = Vector3.one / scale; // the root carries the model scale: the knife in metres
            Transform tip;
            if (StockKnife(knife.transform, out tip))
            {
                // The T51 scalpel (W6c), its own grip and tip, made KnifeReadScale times its true size about the grip (Bruno,
                // 2026-11-28: "it's a scalpel; we can make it bigger to read better in-game": at 16 cm with a 2.4 cm blade the
                // fixed cameras showed no blade).
                knife.transform.localScale *= KnifeReadScale;
                Debug.Log($"[InvectorEnemyFactory] knife: the scalpel at {KnifeReadScale:0.0} times its size, {Vector3.Distance(knife.transform.position, tip.position):0.00} m from the grip to the tip.");
            }
            else if (!VendorKnife(knife.transform, out tip)) tip = BoxKnife(knife.transform);
            // The hold's points (EnemyGun.InvectorKnife): the grip in the palm, the tip ("muzzle") along the blade. A new model brings its own.
            if (knife.transform.Find("grip") == null)
            {
                var grip = new GameObject("grip").transform;
                grip.SetParent(knife.transform, false);
            }
            SetLayer(knife, LayerMask.NameToLayer("Enemy"));
            EnemyGun enemyGun = root.AddComponent<EnemyGun>();
            enemyGun.Bind(knife.transform, tip, new ParticleSystem[0], null, null, null, 0, 0);
            EditorUtility.SetDirty(enemyGun);
        }

        /// <summary>The stock knife of T51 (StockWeapons "scalpel", W6c, Bruno's pick): its model, "grip" and "muzzle" under the knife root. False before tools/weapons_stock.sh.</summary>
        public const string StockKnifeThing = "scalpel";

        /// <summary>How many times its true size the scalpel is in the game (PROPOSED: 40 cm long, a 6 cm blade).</summary>
        public const float KnifeReadScale = 2.5f;

        private static bool StockKnife(Transform knife, out Transform tip)
        {
            tip = null;
            GameObject prefab = GlorifiedBody.Editor.Props.StockWeapons.Load(StockKnifeThing);
            if (prefab == null) return false;
            var stock = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(stock, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            // The prefab's root is the grip: its children (the model and the points) go under the knife root.
            var children = new List<Transform>();
            foreach (Transform child in stock.transform) children.Add(child);
            foreach (Transform child in children) child.SetParent(knife, false);
            Object.DestroyImmediate(stock);
            tip = knife.Find("muzzle");
            if (tip == null) { Debug.LogError($"[InvectorEnemyFactory] the stock knife has no muzzle point."); return false; }
            Debug.Log($"[InvectorEnemyFactory] knife: the stock {StockKnifeThing}, {tip.localPosition.magnitude:0.000} m from the grip to the tip.");
            return true;
        }

        /// <summary>
        /// The vendor short sword under the knife root: measured upright at the origin, its long side turned to +z
        /// with the end farther from its pivot (the blade) forward, scaled to KnifeLength, the rear end KnifeGripBack
        /// behind the hand point. False when the model is missing.
        /// </summary>
        private static bool VendorKnife(Transform knife, out Transform tip)
        {
            tip = null;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ShortSwordPath);
            if (source == null) { Debug.LogWarning($"[InvectorEnemyFactory] no short sword at {ShortSwordPath}: the knife is two boxes."); return false; }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Blade";
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            for (int pass = 0; pass < 4; pass++)
                foreach (MonoBehaviour script in model.GetComponentsInChildren<MonoBehaviour>(true))
                    if (script != null) Object.DestroyImmediate(script);
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            model.transform.localScale = Vector3.one;
            Bounds bounds = new Bounds();
            bool any = false;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (!any) { Object.DestroyImmediate(model); return false; }
            Vector3 size = bounds.size;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            Vector3 along = Vector3.zero;
            along[axis] = 1f;
            // The blade is the end farther from the model's pivot (a weapon's pivot sits at its grip).
            if (Mathf.Abs(bounds.max[axis]) < Mathf.Abs(bounds.min[axis])) along = -along;
            float length = size[axis];
            float fit = length > 0.01f ? KnifeLength / length : 1f;
            Quaternion turn = Quaternion.FromToRotation(along, Vector3.forward);
            float rear = Mathf.Min(Vector3.Dot(bounds.min, along), Vector3.Dot(bounds.max, along)); // the grip end, along the blade
            Vector3 centre = bounds.center - along * Vector3.Dot(bounds.center, along); // the middle across the blade
            model.transform.SetParent(knife, false);
            model.transform.localRotation = turn;
            model.transform.localScale = Vector3.one * fit;
            model.transform.localPosition = -(turn * (centre + along * rear)) * fit - Vector3.forward * KnifeGripBack;
            tip = new GameObject("muzzle").transform;
            tip.SetParent(knife, false);
            tip.localPosition = Vector3.forward * (KnifeLength - KnifeGripBack);
            Debug.Log($"[InvectorEnemyFactory] knife from the short sword: bounds {size}, long axis {axis}, scale x{fit:0.00}.");
            return true;
        }

        /// <summary>The PLACEHOLDER knife of two boxes (a dark grip 0.11 m, a steel blade 0.17 m). Returns its tip.</summary>
        private static Transform BoxKnife(Transform knife)
        {
            Material grip = KnifeMaterial("GB_Knife_Grip", new Color(0.08f, 0.08f, 0.09f), 0.3f, 0f);
            Material steel = KnifeMaterial("GB_Knife_Blade", new Color(0.72f, 0.74f, 0.78f), 0.75f, 1f);
            KnifePart(knife, "Grip", new Vector3(0f, 0f, 0.025f), new Vector3(0.025f, 0.03f, 0.11f), grip);
            KnifePart(knife, "Blade", new Vector3(0f, 0.004f, 0.165f), new Vector3(0.004f, 0.026f, 0.17f), steel);
            var tip = new GameObject("muzzle").transform;
            tip.SetParent(knife, false);
            tip.localPosition = new Vector3(0f, 0f, 0.25f);
            return tip;
        }

        private static void KnifePart(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Material KnifeMaterial(string name, Color colour, float smoothness, float metallic)
        {
            string path = $"{KnifeMaterialFolder}/{name}.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A vendor weapon prefab, unpacked under the root, without its scripts and colliders.</summary>
        private static GameObject StrippedVendorModel(string path, string name, GameObject root, float rootScale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogError($"[InvectorEnemyFactory] no model at {path}."); return null; }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = name;
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one / rootScale; // the root carries the model scale
            // Scripts first (several passes: some require others), then the colliders.
            for (int pass = 0; pass < 4; pass++)
            {
                foreach (MonoBehaviour script in model.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (script != null) Object.DestroyImmediate(script);
                }
            }
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(model);
            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
            return model;
        }

        /// <summary>
        /// The vendor great shield, made 1.0 m tall. Its face (the thinnest side of its bounds) turns to the
        /// soldier's front and its long side up; EnemyShield holds it in front of his left side.
        /// </summary>
        private static void BuildShield(GameObject root, float rootScale)
        {
            if (StockShield(root, rootScale)) return;
            GameObject shield = StrippedVendorModel(ShieldPrefabPath, "Shield", root, rootScale);
            if (shield == null) return;
            SetLayer(shield, LayerMask.NameToLayer("Enemy"));
            // Measure the model upright at the origin, in its own axes.
            Quaternion keep = shield.transform.rotation;
            Vector3 keepPos = shield.transform.position;
            shield.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Bounds bounds = new Bounds();
            bool any = false;
            foreach (Renderer r in shield.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            Vector3 size = any ? bounds.size : Vector3.one;
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            float[] extents = { size.x, size.y, size.z };
            int thin = 0, tall = 0;
            for (int i = 1; i < 3; i++)
            {
                if (extents[i] < extents[thin]) thin = i;
                if (extents[i] > extents[tall]) tall = i;
            }
            if (thin == tall) tall = (thin + 1) % 3;
            // The long side in the face plane, from the spread of the mesh points (the main axis of their
            // covariance): the box axes lie when a child of the model is turned.
            int u = (thin + 1) % 3, v = (thin + 2) % 3;
            var points = new List<Vector3>();
            foreach (MeshFilter mf in shield.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                foreach (Vector3 p in mf.sharedMesh.vertices) points.Add(mf.transform.TransformPoint(p));
            }
            Vector3 longSide = axes[tall];
            float length = extents[tall];
            if (points.Count > 8)
            {
                Vector3 mean = Vector3.zero;
                foreach (Vector3 p in points) mean += p;
                mean /= points.Count;
                double cuu = 0, cvv = 0, cuv = 0;
                foreach (Vector3 p in points)
                {
                    double du = p[u] - mean[u], dv = p[v] - mean[v];
                    cuu += du * du; cvv += dv * dv; cuv += du * dv;
                }
                float angle = 0.5f * Mathf.Atan2((float)(2 * cuv), (float)(cuu - cvv));
                longSide = (axes[u] * Mathf.Cos(angle) + axes[v] * Mathf.Sin(angle)).normalized;
                if (Vector3.Dot(longSide, axes[tall]) < 0f) longSide = -longSide;
                float min = float.MaxValue, max = float.MinValue;
                foreach (Vector3 p in points)
                {
                    float d = Vector3.Dot(p, longSide);
                    min = Mathf.Min(min, d);
                    max = Mathf.Max(max, d);
                }
                length = max - min;
            }
            // The model's thin axis to +z (its face forward), its long side to +y.
            Quaternion face = Quaternion.Inverse(Quaternion.LookRotation(axes[thin], longSide));
            float fit = length > 0.01f ? 1.0f / length : 1f;
            shield.transform.localScale *= fit;
            shield.transform.SetPositionAndRotation(keepPos, keep);
            Debug.Log($"[InvectorEnemyFactory] shield bounds {size}, thin axis {thin}, long side {longSide}, {points.Count} points, scale x{fit:0.00}.");

            EnemyShield guard = root.AddComponent<EnemyShield>();
            guard.Bind(shield.transform, face);
            EditorUtility.SetDirty(guard);
        }

        /// <summary>
        /// The vendor guns measured in their root's frame (the Handler, the palm): the mesh box, the muzzle and the
        /// left-hand point. Batch: tools/unity.sh exec GlorifiedBody.Integration.Invector.Build.InvectorEnemyFactory.ProbeVendorGuns
        /// </summary>
        public static void ProbeVendorGuns()
        {
            foreach (string path in new[] { GunPrefabPath, RiflePrefabPath, LauncherPrefabPath })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var gun = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                gun.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var sb = new System.Text.StringBuilder($"[InvectorEnemyFactory] probe {prefab.name}:");
                foreach (Renderer r in gun.GetComponentsInChildren<Renderer>(true))
                    if (r is MeshRenderer || r is SkinnedMeshRenderer) sb.Append($"\n  mesh {r.name}: centre {r.bounds.center.ToString("F3")} size {r.bounds.size.ToString("F3")} min {r.bounds.min.ToString("F3")} max {r.bounds.max.ToString("F3")}");
                foreach (string n in new[] { "muzzle", "leftHandIK", "AimReference" })
                {
                    Transform t = FindDeep(gun.transform, n);
                    if (t != null) sb.Append($"\n  {n}: {t.position.ToString("F3")} forward {t.forward.ToString("F2")} up {t.up.ToString("F2")}");
                }
                Debug.Log(sb.ToString());
                Object.DestroyImmediate(gun);
            }
        }

        /// <summary>The stock riot shield of T51 (StockWeapons "riot_shield", W7a): its face to +z, up +y, the handle ("grip") and the cuff ("forearm") as children.</summary>
        public const string StockShieldThing = "riot_shield";

        /// <summary>
        /// The stock shield (0.95 m, its own handle and cuff) in place of the vendor great shield. EnemyShield reads the
        /// two points and holds the handle at the left wrist. False before tools/weapons_stock.sh.
        /// </summary>
        private static bool StockShield(GameObject root, float rootScale)
        {
            GameObject prefab = GlorifiedBody.Editor.Props.StockWeapons.Load(StockShieldThing);
            if (prefab == null) return false;
            var shield = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(shield, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            shield.name = "Shield";
            shield.transform.SetParent(root.transform, false);
            shield.transform.localScale = Vector3.one / rootScale; // the root carries the model scale: the shield in metres
            SetLayer(shield, LayerMask.NameToLayer("Enemy"));
            EnemyShield guard = root.AddComponent<EnemyShield>();
            guard.Bind(shield.transform, Quaternion.identity); // built with its face to +z and its height to +y
            EditorUtility.SetDirty(guard);
            Debug.Log($"[InvectorEnemyFactory] shield: the stock {StockShieldThing}.");
            return true;
        }

        /// <summary>Batch entry: tools/unity.sh exec GlorifiedBody.Integration.Invector.Build.InvectorEnemyFactory.BuildShotEffects</summary>
        public static void BuildShotEffects() => EnsureShotEffects();

        /// <summary>The fire and aim sounds and the impact, from the vendor's shooter assets.</summary>
        public static ShotEffects EnsureShotEffects()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Resources/Effects")) AssetDatabase.CreateFolder("Assets/_Game/Resources", "Effects");
            var fx = AssetDatabase.LoadAssetAtPath<ShotEffects>(EffectsPath);
            if (fx == null)
            {
                fx = ScriptableObject.CreateInstance<ShotEffects>();
                AssetDatabase.CreateAsset(fx, EffectsPath);
            }
            // One family of shots for each gun (Bruno, 2026-10-25: "the pistol has two sound effects?"). The shots, the
            // melee and the explosion are the T50 RFab takes with our corridor reverb (Bruno, 2026-11-17, round 203:
            // "Dry + our reverb"). The vendor files peaked 20 dB under the other effects. The aim clicks, the blocks and
            // the gas stay vendor clips. Weapons/Hall/ holds the hall set for big rooms (not in use yet).
            fx.fireClips = Clips(GameWeaponAudio, "pistol_shot_1.wav", "pistol_shot_2.wav");
            fx.aimClip = AssetDatabase.LoadAssetAtPath<AudioClip>(WeaponAudio + "NewWeaponSounds/LightWeaponAim.mp3");
            fx.impactPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ImpactPath);
            // The impact prefabs' own clip (pistol-shot-ricochet, from the FSM package, the same on every surface) opens
            // with a gunshot. ShotEffects turns the prefab's sources off and plays the surface's hit instead. The knife
            // clips that played here before rang like metal on a concrete wall (Bruno, 2026-10-25). The sounds come
            // from tools/impact_sfx.py: concrete synthesised, the rest Kenney's CC0 Impact Sounds.
            fx.impactClips = Clips(ImpactAudio, "concrete_hit_0.wav", "concrete_hit_1.wav", "concrete_hit_2.wav", "concrete_hit_3.wav");
            fx.surfaces = new[]
            {
                Surface(SurfaceKind.Concrete, "impactConcrete", fx.impactClips),
                Surface(SurfaceKind.Metal, "impactMetal", Clips(ImpactAudio, "impactMetal_light_000.ogg", "impactMetal_light_001.ogg", "impactMetal_light_002.ogg")),
                Surface(SurfaceKind.Wood, "impactWood", Clips(ImpactAudio, "impactWood_light_000.ogg", "impactWood_light_001.ogg", "impactWood_light_002.ogg")),
                Surface(SurfaceKind.Glass, "impactGlass", Clips(ImpactAudio, "impactGlass_light_000.ogg", "impactGlass_light_001.ogg", "impactGlass_light_002.ogg")),
                Surface(SurfaceKind.Soft, "impactDirt", Clips(ImpactAudio, "impactSoft_medium_000.ogg", "impactSoft_medium_001.ogg", "impactSoft_medium_002.ogg")),
            };
            foreach (ShotEffects.SurfaceImpact s in fx.surfaces)
            {
                if (s.prefab == null || s.clips.Length == 0) Debug.LogError($"[InvectorEnemyFactory] surface {s.kind}: prefab {(s.prefab != null)}, {s.clips.Length} clips. Run python3 tools/impact_sfx.py.");
            }
            fx.rifleFireClips = Clips(GameWeaponAudio, "rifle_shot_1.wav", "rifle_shot_2.wav");
            fx.rifleAimClip = AssetDatabase.LoadAssetAtPath<AudioClip>(WeaponAudio + "NewWeaponSounds/MediumWeaponAim.mp3");
            fx.launcherAimClip = AssetDatabase.LoadAssetAtPath<AudioClip>(WeaponAudio + "NewWeaponSounds/MediumWeaponAimB.mp3");
            fx.meleeSwingClips = Clips(GameWeaponAudio, "melee_swing_1.wav", "melee_swing_2.wav");
            fx.meleeHitClips = Clips(GameWeaponAudio, "melee_hit_1.wav", "melee_hit_2.wav");
            fx.blockClips = Clips(MeleeAudio, "Block 1.wav", "Block 2.wav");
            fx.explosionPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ExplosionPath);
            if (fx.explosionPrefab == null) Debug.LogWarning($"[InvectorEnemyFactory] no explosion prefab at {ExplosionPath}.");
            fx.explosionClip = AssetDatabase.LoadAssetAtPath<AudioClip>(GameWeaponAudio + "explosion_1.wav"); // one clip field: explosion_2 waits
            fx.launcherFireClips = Clips(GameWeaponAudio, "launcher_shot_1.wav", "launcher_shot_2.wav");
            // T64 (Bruno, 2026-11-25: "i prefer invector's rpg"): the vendor RPG takes, unprocessed, in both sets (no hall tail);
            // their level is SpectacleFx.RocketGain at play time. The launcher keeps its T50 takes (OPEN: no take pleased him).
            fx.rocketFireClips = Clips(WeaponAudio, "RPG@Fire.wav", "RPG@FireB.mp3");
            // The hall set (T50 README §9, sweep item 13): the same takes with the hall reverb, in a room with the flag (Room.IsHall: G18, G2).
            // There is no hall swing: a swing is a small sound, it keeps the normal clips.
            string hall = GameWeaponAudio + "Hall/";
            fx.hallFireClips = Clips(hall, "pistol_shot_1.wav", "pistol_shot_2.wav");
            fx.hallRifleFireClips = Clips(hall, "rifle_shot_1.wav", "rifle_shot_2.wav");
            fx.hallLauncherFireClips = Clips(hall, "launcher_shot_1.wav", "launcher_shot_2.wav");
            fx.hallRocketFireClips = Clips(WeaponAudio, "RPG@Fire.wav", "RPG@FireB.mp3");
            fx.hallMeleeHitClips = Clips(hall, "melee_hit_1.wav", "melee_hit_2.wav");
            fx.hallExplosionClip = AssetDatabase.LoadAssetAtPath<AudioClip>(hall + "explosion_1.wav");
            fx.gasClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Invector-3rdPersonController/Basic Locomotion/Audio/Others/grenade-explosion-sfx-medium-sized.flac");
            fx.gasPrefab = BuildGasSmoke();
            ReadRocketMesh(fx);
            if (fx.impactPrefab == null) Debug.LogWarning($"[InvectorEnemyFactory] no impact prefab at {ImpactPath}.");
            EditorUtility.SetDirty(fx);
            AssetDatabase.SaveAssets();
            return fx;
        }

        /// <summary>
        /// The smoke of the vendor smoke grenade, its scripts removed, saved as our prefab (it refers to the vendor
        /// particle materials, so it works only with the vendor folders present, like the soldiers).
        /// </summary>
        private static GameObject BuildGasSmoke()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SmokeGrenadePath);
            if (prefab == null) { Debug.LogWarning($"[InvectorEnemyFactory] no smoke grenade at {SmokeGrenadePath}."); return null; }
            var temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(temp, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Transform smoke = FindDeep(temp.transform, "SmokeEffect");
            if (smoke == null) { Object.DestroyImmediate(temp); Debug.LogWarning("[InvectorEnemyFactory] the smoke grenade has no SmokeEffect."); return null; }
            smoke.SetParent(null, false);
            smoke.gameObject.SetActive(true); // the vendor wakes it when its grenade bursts: ours plays at once
            smoke.localPosition = Vector3.zero;
            smoke.localRotation = Quaternion.identity;
            Object.DestroyImmediate(temp);
            for (int pass = 0; pass < 4; pass++)
            {
                foreach (MonoBehaviour script in smoke.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (script != null) Object.DestroyImmediate(script);
                }
            }
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(smoke.gameObject);
            foreach (Collider collider in smoke.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
            // The vendor burst sound (Explosion_A) goes off. The source stays: an audio filter needs it.
            foreach (AudioSource audio in smoke.GetComponentsInChildren<AudioSource>(true))
            {
                audio.playOnAwake = false;
                audio.enabled = false;
            }
            foreach (ParticleSystem ps in smoke.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.playOnAwake = true;
                main.loop = true;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy; // GasCloud scales it to its ring
            }
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Effects")) AssetDatabase.CreateFolder("Assets/_Game", "Effects");
            // The vendor smoke uses legacy built-in particle shaders: under URP they ignore a tint. Our own URP
            // particle material per smoke texture, green (git-ignored: it points at the vendor texture).
            var made = new Dictionary<Texture, Material>();
            foreach (ParticleSystemRenderer r in smoke.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                Texture tex = r.sharedMaterial != null ? r.sharedMaterial.mainTexture : null;
                if (tex == null) continue;
                if (!made.TryGetValue(tex, out Material gas))
                {
                    gas = GasMaterial(tex, $"Assets/_Game/Effects/GasSmoke_{made.Count}.mat");
                    made[tex] = gas;
                }
                if (gas != null) r.sharedMaterial = gas;
            }
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Effects")) AssetDatabase.CreateFolder("Assets/_Game", "Effects");
            smoke.name = "GasCloud_Smoke";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(smoke.gameObject, GasSmokePath);
            Object.DestroyImmediate(smoke.gameObject);
            return saved;
        }

        /// <summary>A URP particle material, unlit, alpha blended, green, with the smoke texture.</summary>
        private static Material GasMaterial(Texture texture, string path)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) { Debug.LogWarning("[InvectorEnemyFactory] no URP particle shader: the gas keeps the vendor smoke."); return null; }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", texture);
            mat.SetColor("_BaseColor", new Color(0.75f, 1f, 0.35f, 0.6f)); // with the sheet's own alpha (up to 0.56)
            mat.SetFloat("_Surface", 1f); // transparent
            mat.SetFloat("_Blend", 0f);   // alpha
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>The vendor RPG's missile mesh for the rocket, its long side along +z, 0.6 m long.</summary>
        private static void ReadRocketMesh(ShotEffects fx)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RpgPath);
            Transform missile = prefab != null ? FindDeep(prefab.transform, "RPG_missel") : null;
            MeshFilter filter = missile != null ? missile.GetComponentInChildren<MeshFilter>(true) : null;
            MeshRenderer renderer = filter != null ? filter.GetComponent<MeshRenderer>() : null;
            if (filter == null || filter.sharedMesh == null)
            {
                Debug.LogWarning($"[InvectorEnemyFactory] no missile mesh in {RpgPath}: the rocket is a capsule.");
                fx.rocketMesh = null;
                return;
            }
            Vector3 size = filter.sharedMesh.bounds.size;
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            float[] extents = { size.x, size.y, size.z };
            int longAxis = 0;
            for (int i = 1; i < 3; i++) if (extents[i] > extents[longAxis]) longAxis = i;
            Vector3 up = longAxis == 1 ? Vector3.forward : Vector3.up;
            fx.rocketMesh = filter.sharedMesh;
            fx.rocketMaterial = renderer != null ? renderer.sharedMaterial : null;
            fx.rocketMeshRotation = Quaternion.Inverse(Quaternion.LookRotation(axes[longAxis], up));
            fx.rocketMeshScale = extents[longAxis] > 0.0001f ? 0.6f / extents[longAxis] : 1f;
            Debug.Log($"[InvectorEnemyFactory] rocket mesh {filter.sharedMesh.name} size {size}, long axis {longAxis}, scale x{fx.rocketMeshScale:0.00}.");
        }

        private static ShotEffects.SurfaceImpact Surface(SurfaceKind kind, string prefab, AudioClip[] clips)
        {
            return new ShotEffects.SurfaceImpact
            {
                kind = kind,
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ImpactFolder + prefab + ".prefab"),
                clips = clips,
            };
        }

        private static AudioClip[] Clips(string folder, params string[] names)
        {
            var clips = new List<AudioClip>();
            foreach (string name in names)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(folder + name);
                if (clip != null) clips.Add(clip);
                else Debug.LogWarning($"[InvectorEnemyFactory] no clip {folder}{name}.");
            }
            return clips.ToArray();
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }

        private static void SetFloat(SerializedObject so, string property, float value)
        {
            SerializedProperty p = so.FindProperty(property);
            if (p == null) { Debug.LogWarning($"[InvectorEnemyFactory] no property {property} on {so.targetObject.GetType().Name}."); return; }
            if (p.propertyType == SerializedPropertyType.Integer) p.intValue = Mathf.RoundToInt(value);
            else p.floatValue = value;
        }

        private static void SetBool(SerializedObject so, string property, bool value)
        {
            SerializedProperty p = so.FindProperty(property);
            if (p == null) { Debug.LogWarning($"[InvectorEnemyFactory] no property {property} on {so.targetObject.GetType().Name}."); return; }
            p.boolValue = value;
        }

        private static void SetLayer(GameObject root, int layer)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
#endif
