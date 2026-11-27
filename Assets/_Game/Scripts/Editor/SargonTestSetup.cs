#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Characters;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Story;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// The SARGON TEST room (round 324, Bruno: "add code for sargon, test it in an isolated room"). Not on the demo route. A
    /// hall: on the west side a soldier, a guard and a lab worker near her start, inside the short's 6 m; on the east side the
    /// power armour (Armour_D, heavy), out of reach from the start. It is a normal enemy, as in the game: the short and the
    /// bolts hurt it (Bruno, 2026-11-23: "in the real game, the short does damage power armor; just bosses that don't get
    /// damaged by it"). The boss rule is tested on it in code (SargonTests: LockOnTargetable.SetShockImmune). The room raises mk_sargon_unlocked,
    /// empties every MK bar and selects mk_sargon (SargonTestStart). The figures stay passive until the switch beside her
    /// start wakes them. SargonTests drive it.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.SargonTestSetup.BuildAll
    /// </summary>
    public static class SargonTestSetup
    {
        public const string SceneName = "SargonTest";
        public const string ScenePath = MenuLoopSetup.ScenesFolder + "/" + SceneName + ".unity";
        public const string AwakeFlag = "sargon_test_awake";
        public const float Width = 24f, Depth = 16f, Height = 3.5f;
        /// <summary>Her start, and the point beside the power armour (the tests).</summary>
        public static readonly Vector3 Start = new Vector3(-4f, 0f, -2.5f), BossSide = new Vector3(6f, 0f, -2.5f); // her start off the HUD, the camera's middle

        /// <summary>The power asset (power_sargon) and the room, in one batch run:
        /// tools/unity.sh exec GlorifiedBody.Editor.SargonTestSetup.BuildAll</summary>
        public static void BuildAll()
        {
            CreatePowerAssets.CreateAll();
            BuildSargonTest();
        }

        [MenuItem("GlorifiedBody/Test Rooms/Sargon Test (the controlled short, three figures, a power armour)", priority = 112)]
        public static void BuildSargonTest()
        {
            Scene scene = MenuLoopSetup.OpenOrCreate(ScenePath);
            CharacterCatalog catalog = MenuLoopSetup.LoadCatalog(); // after the scene opens
            MenuLoopSetup.EnsureCamera(new Vector3(0f, 8f, -12f), new Vector3(0f, 0f, 0f), 60f);
            MenuLoopSetup.EnsureLight();
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.33f, 0.36f);
            ItemAssets.CreateAll();

            float hw = Width * 0.5f, hd = Depth * 0.5f;
            MenuLoopSetup.RemoveObject("[Room]");
            GameObject room = MenuLoopSetup.EnsureRoot("[Room]");
            RoomKit.Box(room, "Floor", new Vector3(0f, -0.05f, 0f), new Vector3(Width, 0.1f, Depth));
            RoomKit.Box(room, "Wall_North", new Vector3(0f, Height * 0.5f, hd + 0.25f), new Vector3(Width + 1f, Height, 0.5f));
            RoomKit.Box(room, "Wall_South", new Vector3(0f, Height * 0.5f, -hd - 0.25f), new Vector3(Width + 1f, Height, 0.5f));
            RoomKit.Box(room, "Wall_East", new Vector3(hw + 0.25f, Height * 0.5f, 0f), new Vector3(0.5f, Height, Depth));
            RoomKit.Box(room, "Wall_West", new Vector3(-hw - 0.25f, Height * 0.5f, 0f), new Vector3(0.5f, Height, Depth));

            MenuLoopSetup.RemoveObject("[Figures]");
            GameObject figures = MenuLoopSetup.EnsureRoot("[Figures]");
            RoomKit.Spawn(figures, "Soldier_A", "soldier_rifle", new Vector3(-6f, 0f, 1f), 180f);
            RoomKit.Spawn(figures, "Guard_B", "guard_pistol", new Vector3(-1.5f, 0f, 1f), 200f);
            RoomKit.Spawn(figures, "Worker_C", "labworker", new Vector3(-8f, 0f, -1f), 120f, 0);
            RoomKit.Spawn(figures, "Armour_D", "power_armour", new Vector3(8.5f, 0f, 0.5f), 240f); // not a boss: the shocks hurt it
            foreach (EnemySpawn spawn in figures.GetComponentsInChildren<EnemySpawn>())
            {
                spawn.passiveUntilFlag = AwakeFlag;
                EditorUtility.SetDirty(spawn);
            }

            GameObject wake = RoomKit.Box(room, "Switch_Wake", new Vector3(-10.5f, 0.6f, -6.5f), new Vector3(0.3f, 1.2f, 0.3f));
            wake.GetComponent<Renderer>().sharedMaterial = ItemAssets.UnlitMaterial("sargon_wake", new Color(0.85f, 0.7f, 0.2f));
            FlagSwitch wakeSwitch = MenuLoopSetup.EnsureComponent<FlagSwitch>(wake);
            wakeSwitch.flag = AwakeFlag;
            wakeSwitch.question = "Wake the figures?";
            wakeSwitch.hint = "wake the figures";
            wakeSwitch.doneText = "THE FIGURES ARE AWAKE";
            wakeSwitch.range = 1.6f;
            EditorUtility.SetDirty(wakeSwitch);
            RoomKit.Sign(room, "Sign_Wake", "AI OFF. SWITCH WAKES THEM", new Vector3(-10.5f, 1.55f, -6.7f), Vector3.back, new Vector2(2.6f, 0.4f));
            RoomKit.Sign(room, "Sign_Key", "MK EMPTY. KEY 5: MK_SARGON. HOLD ATTACK: BOLTS", new Vector3(0f, 2.4f, hd - 0.05f), Vector3.back, new Vector2(6f, 0.4f));

            // The room unlocks mk_sargon and empties the bars, as the end of act 2 will leave her.
            MenuLoopSetup.RemoveObject("[SargonStart]");
            GameObject start = MenuLoopSetup.EnsureRoot("[SargonStart]");
            MenuLoopSetup.EnsureComponent<SargonTestStart>(start);

            MenuLoopSetup.EnsureLucy(catalog, Start, 0f);
            GameObject camerasRoot = LookTestSetup.ResetCameras();
            FixedCameraDirector director = MenuLoopSetup.EnsureComponent<FixedCameraDirector>(camerasRoot);
            FixedCamera hall = MenuLoopSetup.EnsureFixedCamera(camerasRoot, "Cam_Hall", new Vector3(0f, 8f, -9f), new Vector3(0f, 0f, 1f), 60f);
            director.SetDefaultCamera(hall);
            MenuLoopSetup.EnsureCameraZone(camerasRoot, "Zone_Hall", new Vector3(0f, 1f, 0f), new Vector3(Width, 3f, Depth), hall, 1);

            RoomKit.BakeNavMesh(room, MenuLoopSetup.ScenesFolder + "/SargonTest_NavMesh.asset");
            MenuLoopSetup.EnsureGameplaySystems();
            MenuLoopSetup.EnsureRuntimeUi();
            MenuLoopSetup.EnsureShotPoints(new[] { hall });
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            MenuLoopSetup.CleanBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[SargonTestSetup] built SargonTest: three figures in the short's reach, a power armour out of it, the flag, empty bars.");
        }
    }
}
#endif
