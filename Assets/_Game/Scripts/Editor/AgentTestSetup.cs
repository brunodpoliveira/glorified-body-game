#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Characters;
using GlorifiedBody.Editor.Destruction;
using GlorifiedBody.Enemy;
using GlorifiedBody.Rooms;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// The AGENT TEST room (2026-11-26): the three men in black (T68) in isolation, for the later acts. Not on the demo route. One
    /// room of 20 x 18 m, a grey street. She starts in the south, facing north. On the north side the three agents walk the street
    /// with their boxes of roses (AgentDraw): Warspite west, Erebus in the middle, Orzabal east. A wall with one gap at its west end stands
    /// between them and her, so they walk before they see her. Around her start: two tables, crates and a barricade, for the side wave
    /// (mk_warspite), the fire (mk_erebus) and the lift (mk_orzabal). They are real fighters; the tests and the bot hold them.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.AgentTestSetup.BuildAgentTest
    /// </summary>
    public static class AgentTestSetup
    {
        public const string SceneName = "AgentTest";
        public const string ScenePath = MenuLoopSetup.ScenesFolder + "/" + SceneName + ".unity";
        public const float Height = 4f;
        public const float X0 = -10f, X1 = 10f, Z0 = -9f, Z1 = 9f;
        public static readonly Vector3 Start = new Vector3(0f, 0f, -4.5f);
        public static readonly (string name, string kind, Vector3 at, float yaw)[] Agents =
        {
            ("Agent_Warspite", "agent_warspite", new Vector3(-7f, 0f, 5.5f), 90f),
            ("Agent_Erebus", "agent_erebus", new Vector3(-2f, 0f, 7f), 90f),
            ("Agent_Orzabal", "agent_orzabal", new Vector3(7f, 0f, 5.5f), 270f),
        };

        /// <summary>
        /// The whole agent route after new game files (tools/characters.sh agent_warspite agent_erebus agent_orzabal agent_street_warspite
        /// agent_street_erebus agent_street_orzabal, and tools/rose_box.sh first): the three classes and their street looks
        /// (CreateCharacterAssets.BuildAgents), the box of roses (AgentStreetAssets.BuildRoseBox), their enemy prefabs (InvectorEnemyFactory, the agent kinds only), and the room.
        /// Restore Assets/_Game/AI/FSM_GB_Soldier.asset after it (the factory writes it again).
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.AgentTestSetup.BuildAgentsAndRoom
        /// </summary>
        public static void BuildAgentsAndRoom()
        {
            GlorifiedBody.Editor.Characters.CreateCharacterAssets.BuildAgents();
            GlorifiedBody.Editor.Characters.AgentStreetAssets.BuildRoseBox();
            GlorifiedBody.Integration.Invector.Build.InvectorEnemyFactory.BuildEnemyPrefabs(new[] { "agent_warspite", "agent_erebus", "agent_orzabal" });
            BuildAgentTest();
        }

        [MenuItem("GlorifiedBody/Test Rooms/Agent Test (the three men in black)", priority = 117)]
        public static void BuildAgentTest()
        {
            Scene scene = MenuLoopSetup.OpenOrCreate(ScenePath);
            CharacterCatalog catalog = MenuLoopSetup.LoadCatalog();
            MenuLoopSetup.EnsureCamera(new Vector3(0f, 10f, -15f), Vector3.zero, 60f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.33f, 0.36f); // a clean, bright base light (the light rule)
            ItemAssets.CreateAll();
            BreakableAssets.EnsureAll();

            float w = X1 - X0, d = Z1 - Z0, cx = (X0 + X1) * 0.5f, cz = (Z0 + Z1) * 0.5f;
            MenuLoopSetup.RemoveObject("[Room]");
            GameObject room = MenuLoopSetup.EnsureRoot("[Room]");
            RoomKit.Box(room, "Floor", new Vector3(cx, -0.05f, cz), new Vector3(w, 0.1f, d));
            RoomKit.Box(room, "Wall_North", new Vector3(cx, Height * 0.5f, Z1 + 0.25f), new Vector3(w + 1f, Height, 0.5f));
            RoomKit.Box(room, "Wall_South", new Vector3(cx, Height * 0.5f, Z0 - 0.25f), new Vector3(w + 1f, Height, 0.5f));
            RoomKit.Box(room, "Wall_East", new Vector3(X1 + 0.25f, Height * 0.5f, cz), new Vector3(0.5f, Height, d));
            RoomKit.Box(room, "Wall_West", new Vector3(X0 - 0.25f, Height * 0.5f, cz), new Vector3(0.5f, Height, d));
            // The screen between the street and her, with one gap of 1.5 m at the west end: they walk before they see her.
            MenuLoopSetup.RemoveObject("Screen_West");
            MenuLoopSetup.RemoveObject("Screen_Middle");
            MenuLoopSetup.RemoveObject("Screen_East");
            RoomKit.Box(room, "Screen", new Vector3(0.75f, 1.5f, 2.5f), new Vector3(18.5f, 3f, 0.3f));

            MenuLoopSetup.RemoveObject("[Lights]");
            GameObject lights = MenuLoopSetup.EnsureRoot("[Lights]");
            Spot(lights, "Spot_South", new Vector3(0f, Height - 0.1f, -4f), 2.4f);
            Spot(lights, "Spot_Street_W", new Vector3(-5f, Height - 0.1f, 6f), 2f);
            Spot(lights, "Spot_Street_E", new Vector3(5f, Height - 0.1f, 6f), 2f);
            Spot(lights, "Spot_Gaps", new Vector3(0f, Height - 0.1f, 1f), 1.6f);

            MenuLoopSetup.RemoveObject("[Rooms]");
            GameObject rooms = MenuLoopSetup.EnsureRoot("[Rooms]");
            GameObject roomRoot = MenuLoopSetup.EnsureChild(rooms, "Room_A1");
            roomRoot.transform.position = Vector3.zero;
            Room r = MenuLoopSetup.EnsureComponent<Room>(roomRoot);
            r.id = "A1";
            r.title = "THE STREET";
            r.floor = "AGENT TEST";
            r.rect = new Vector4(X0, Z0, X1, Z1);
            r.height = Height;
            r.neighbours = new string[0];
            EditorUtility.SetDirty(r);

            MenuLoopSetup.RemoveObject("[Breakables]");
            GameObject breakables = MenuLoopSetup.EnsureRoot("[Breakables]");
            BreakableAssets.Table(breakables, "Table_East", Start + new Vector3(2.4f, 0f, 0.8f), 90f);
            BreakableAssets.Table(breakables, "Table_West", Start + new Vector3(-2.4f, 0f, 1.2f), 90f);
            BreakableAssets.Barricade(breakables, "Barricade_South", Start + new Vector3(1.5f, 0f, -2.4f), 0f);
            MenuLoopSetup.RemoveObject("[Props]");
            GameObject props = MenuLoopSetup.EnsureRoot("[Props]");
            foreach ((string name, Vector3 at, float yaw) in new[]
            {
                ("Crate_1", Start + new Vector3(1.6f, 0f, 2.4f), 10f),
                ("Crate_2", Start + new Vector3(-1.3f, 0f, -1.5f), 35f),
                ("Crate_3", Start + new Vector3(-3.1f, 0f, 3.4f), 0f),
            })
            {
                GameObject crate = PropAssets.Crate(name, at, yaw);
                crate.transform.SetParent(props.transform, true);
            }

            MenuLoopSetup.RemoveObject("[Figures]");
            GameObject figures = MenuLoopSetup.EnsureRoot("[Figures]");
            foreach ((string name, string kind, Vector3 at, float yaw) in Agents) RoomKit.Spawn(figures, name, kind, at, yaw);
            RoomKit.Sign(room, "Sign_Key", "AGENT TEST: THE DRAW STARTS THE FIGHT. ONE POWER EACH.", new Vector3(0f, 3.2f, Z0 + 0.05f), Vector3.forward, new Vector2(8f, 0.4f));

            MenuLoopSetup.EnsureLucy(catalog, Start, 0f);
            GameObject camerasRoot = LookTestSetup.ResetCameras();
            FixedCameraDirector director = MenuLoopSetup.EnsureComponent<FixedCameraDirector>(camerasRoot);
            FixedCamera hall = MenuLoopSetup.EnsureFixedCamera(camerasRoot, "Cam_A1", new Vector3(8.5f, 5.2f, -8.2f), new Vector3(-0.55f, 0.75f, 0.75f), 64f);
            director.SetDefaultCamera(hall);
            MenuLoopSetup.EnsureCameraZone(camerasRoot, "Zone_All", new Vector3(cx, 1f, cz), new Vector3(w, 3f, d), hall, 1);

            RoomKit.BakeNavMesh(room, MenuLoopSetup.ScenesFolder + "/AgentTest_NavMesh.asset");
            MenuLoopSetup.EnsureGameplaySystems();
            MenuLoopSetup.EnsureRuntimeUi();
            MenuLoopSetup.EnsureShotPoints(new[] { hall });
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            MenuLoopSetup.CleanBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[AgentTestSetup] built AgentTest: three agents on the street, a screen with a gap, two tables, a barricade, three crates.");
        }

        private static void Spot(GameObject parent, string name, Vector3 at, float intensity)
        {
            GameObject go = MenuLoopSetup.EnsureChild(parent, name);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(90f, 0f, 0f));
            Light l = MenuLoopSetup.EnsureComponent<Light>(go);
            l.type = LightType.Spot;
            l.spotAngle = 100f;
            l.range = 9f;
            l.intensity = intensity;
            l.color = new Color(0.95f, 0.95f, 1f);
            l.shadows = LightShadows.Hard;
        }
    }
}
#endif
