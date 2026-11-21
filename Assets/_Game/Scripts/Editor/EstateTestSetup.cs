#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Characters;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Rooms;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// The ESTATE TEST room (round 334, Bruno: "add an isolated room to test it, same as sargon"). Not on the demo route. Two Room
    /// volumes with a doorway: E1, where she starts, with four figures that die at the start (EstateTestStart: a nurse and an armed
    /// lab worker, the civilians; a soldier and a guard) and one living guard (passive, it never wakes); E2, the next room, with one
    /// more body. The room raises mk_estate_unlocked, puts her at low HP and low bars, and selects mk_estate. EstateTests drive it.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.EstateTestSetup.BuildAll
    /// </summary>
    public static class EstateTestSetup
    {
        public const string SceneName = "EstateTest";
        public const string ScenePath = MenuLoopSetup.ScenesFolder + "/" + SceneName + ".unity";
        public const string NeverFlag = "estate_test_never"; // the living guard stays passive
        public const float Height = 3.5f;
        public const float X0 = -12f, XWall = 4f, X1 = 12f, Z0 = -8f, Z1 = 8f, DoorZ = 0f, DoorHalf = 0.9f;
        public static readonly Vector3 Start = new Vector3(-4f, 0f, -1.5f); // off the HUD, in the camera's middle

        /// <summary>The power asset (power_estate) and the room, in one batch run.</summary>
        public static void BuildAll()
        {
            CreatePowerAssets.CreateAll();
            BuildEstateTest();
        }

        [MenuItem("GlorifiedBody/Test Rooms/Estate Test (the drain of the dead, two rooms)", priority = 113)]
        public static void BuildEstateTest()
        {
            Scene scene = MenuLoopSetup.OpenOrCreate(ScenePath);
            CharacterCatalog catalog = MenuLoopSetup.LoadCatalog();
            MenuLoopSetup.EnsureCamera(new Vector3(0f, 9f, -13f), new Vector3(0f, 0f, 0f), 60f);
            MenuLoopSetup.EnsureLight();
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.33f, 0.36f);
            ItemAssets.CreateAll();

            float w = X1 - X0, d = Z1 - Z0, cx = (X0 + X1) * 0.5f;
            MenuLoopSetup.RemoveObject("[Room]");
            GameObject room = MenuLoopSetup.EnsureRoot("[Room]");
            RoomKit.Box(room, "Floor", new Vector3(cx, -0.05f, 0f), new Vector3(w, 0.1f, d));
            RoomKit.Box(room, "Wall_North", new Vector3(cx, Height * 0.5f, Z1 + 0.25f), new Vector3(w + 1f, Height, 0.5f));
            RoomKit.Box(room, "Wall_South", new Vector3(cx, Height * 0.5f, Z0 - 0.25f), new Vector3(w + 1f, Height, 0.5f));
            RoomKit.Box(room, "Wall_East", new Vector3(X1 + 0.25f, Height * 0.5f, 0f), new Vector3(0.5f, Height, d));
            RoomKit.Box(room, "Wall_West", new Vector3(X0 - 0.25f, Height * 0.5f, 0f), new Vector3(0.5f, Height, d));
            // The wall between E1 and E2, with a doorway in its middle.
            float southLen = (DoorZ - DoorHalf) - Z0, northLen = Z1 - (DoorZ + DoorHalf);
            RoomKit.Box(room, "Wall_Mid_South", new Vector3(XWall, Height * 0.5f, Z0 + southLen * 0.5f), new Vector3(0.3f, Height, southLen));
            RoomKit.Box(room, "Wall_Mid_North", new Vector3(XWall, Height * 0.5f, Z1 - northLen * 0.5f), new Vector3(0.3f, Height, northLen));

            MenuLoopSetup.RemoveObject("[Rooms]");
            GameObject rooms = MenuLoopSetup.EnsureRoot("[Rooms]");
            MakeRoom(rooms, "E1", "THE DEAD", new Vector4(X0, Z0, XWall, Z1), "E2");
            MakeRoom(rooms, "E2", "NEXT ROOM", new Vector4(XWall, Z0, X1, Z1), "E1");

            MenuLoopSetup.RemoveObject("[Figures]");
            GameObject figures = MenuLoopSetup.EnsureRoot("[Figures]");
            RoomKit.Spawn(figures, "Body_Nurse", "nurse", new Vector3(-7f, 0f, 4f), 180f);
            RoomKit.Spawn(figures, "Body_Worker", "labworker_pistol", new Vector3(-1.5f, 0f, 4.5f), 180f);
            RoomKit.Spawn(figures, "Body_Soldier", "soldier_rifle", new Vector3(-9f, 0f, 0.5f), 90f);
            RoomKit.Spawn(figures, "Body_Guard", "guard_pistol", new Vector3(0.5f, 0f, 0.5f), 270f);
            RoomKit.Spawn(figures, "Living_Guard", "guard_pistol", new Vector3(-10f, 0f, 6f), 150f);
            RoomKit.Spawn(figures, "Body_Next", "soldier_rifle", new Vector3(8f, 0f, 3f), 200f);
            foreach (EnemySpawn spawn in figures.GetComponentsInChildren<EnemySpawn>())
            {
                spawn.passiveUntilFlag = NeverFlag;
                EditorUtility.SetDirty(spawn);
            }
            RoomKit.Sign(room, "Sign_Key", "MK_ESTATE: KEY 6. HOLD ATTACK: A SHORT FULL CIRCLE", new Vector3(-4f, 2.4f, Z1 - 0.05f), Vector3.back, new Vector2(6f, 0.4f));
            RoomKit.Sign(room, "Sign_Next", "NEXT ROOM: ITS BODY STAYS", new Vector3(8f, 2.4f, Z1 - 0.05f), Vector3.back, new Vector2(4f, 0.4f));

            MenuLoopSetup.RemoveObject("[EstateStart]");
            GameObject start = MenuLoopSetup.EnsureRoot("[EstateStart]");
            MenuLoopSetup.EnsureComponent<EstateTestStart>(start);

            MenuLoopSetup.EnsureLucy(catalog, Start, 0f);
            GameObject camerasRoot = LookTestSetup.ResetCameras();
            FixedCameraDirector director = MenuLoopSetup.EnsureComponent<FixedCameraDirector>(camerasRoot);
            FixedCamera hall = MenuLoopSetup.EnsureFixedCamera(camerasRoot, "Cam_E1", new Vector3(-4f, 7.5f, -9f), new Vector3(0f, -0.1f, 1f), 60f);
            director.SetDefaultCamera(hall);
            MenuLoopSetup.EnsureCameraZone(camerasRoot, "Zone_All", new Vector3(cx, 1f, 0f), new Vector3(w, 3f, d), hall, 1);

            RoomKit.BakeNavMesh(room, MenuLoopSetup.ScenesFolder + "/EstateTest_NavMesh.asset");
            MenuLoopSetup.EnsureGameplaySystems();
            MenuLoopSetup.EnsureRuntimeUi();
            MenuLoopSetup.EnsureShotPoints(new[] { hall });
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            MenuLoopSetup.CleanBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[EstateTestSetup] built EstateTest: E1 with four bodies and a living guard, E2 with one body.");
        }

        private static void MakeRoom(GameObject parent, string id, string title, Vector4 rect, string neighbour)
        {
            GameObject root = MenuLoopSetup.EnsureChild(parent, "Room_" + id);
            root.transform.position = Vector3.zero;
            Room r = MenuLoopSetup.EnsureComponent<Room>(root);
            r.id = id;
            r.title = title;
            r.floor = "ESTATE TEST";
            r.rect = rect;
            r.height = Height;
            r.neighbours = new[] { neighbour };
            EditorUtility.SetDirty(r);
        }
    }
}
#endif
