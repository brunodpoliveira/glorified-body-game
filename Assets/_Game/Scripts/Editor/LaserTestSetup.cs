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
    /// The LASER TEST room (2026-11-26): the Guard laser stream and its deflect in isolation. Not on the demo route. One room of
    /// 16 x 14 m. She starts in the south half, facing north. The laser soldier (kind soldier_laser: the T49 soldier with the T66
    /// rifle, a stand-in for the Guard) stands on the north side. Around her start: two tables with things on them, crates and
    /// a barricade, in the shockwave radius of the stream's line (LaserFire), so a stream on her sets them on fire. A passive
    /// guard stands south-west of her, where the left strand of a deflect goes. The soldier is a real fighter; the laser bot
    /// turns his brain off to hold him on his spot. Batch: tools/unity.sh exec GlorifiedBody.Editor.LaserTestSetup.BuildLaserTest
    /// </summary>
    public static class LaserTestSetup
    {
        public const string SceneName = "LaserTest";
        public const string ScenePath = MenuLoopSetup.ScenesFolder + "/" + SceneName + ".unity";
        public const string NeverFlag = "laser_test_never"; // the guard in the strand's way stays passive
        public const float Height = 3.6f;
        public const float X0 = -8f, X1 = 8f, Z0 = -7f, Z1 = 7f;
        public static readonly Vector3 Start = new Vector3(0f, 0f, -2.5f);
        public static readonly Vector3 SoldierAt = new Vector3(0f, 0f, 5f);
        // The bystander stands at the edge of the left strand's path (2026-11-26, the T70 Guard): the strand leaves the dome level
        // at 1.29 m (his chest) and sweeps 0.8 to 0.9 m across as she slides back. On (-4.3, -4.3) it started 0.12 to 0.34 m
        // inside his body and often stayed on him: he burnt to death, the Guard saw it, was shocked and stopped firing. Here
        // it starts at his edge and leaves him, so it burns him without a kill. PROPOSED.
        public static readonly Vector3 GuardAt = new Vector3(-4.49f, 0f, -4.01f);

        [MenuItem("GlorifiedBody/Test Rooms/Laser Test (the Guard laser stream and the deflect)", priority = 116)]
        public static void BuildLaserTest()
        {
            Scene scene = MenuLoopSetup.OpenOrCreate(ScenePath);
            CharacterCatalog catalog = MenuLoopSetup.LoadCatalog();
            MenuLoopSetup.EnsureCamera(new Vector3(0f, 9f, -13f), Vector3.zero, 60f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.2f, 0.21f, 0.24f); // dim: the stream and the fire carry the light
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
            RoomKit.Box(room, "Column_A", new Vector3(-4.5f, Height * 0.5f, 2.5f), new Vector3(0.5f, Height, 0.5f));
            RoomKit.Box(room, "Column_B", new Vector3(4.5f, Height * 0.5f, 2.5f), new Vector3(0.5f, Height, 0.5f));

            // The lights: three hard spots from the ceiling (no breakable lamps: memory gb-breakable-lamps-last).
            MenuLoopSetup.RemoveObject("[Lights]");
            GameObject lights = MenuLoopSetup.EnsureRoot("[Lights]");
            Spot(lights, "Spot_South", new Vector3(0f, Height - 0.1f, -2.5f), 2.2f);
            Spot(lights, "Spot_North", new Vector3(0f, Height - 0.1f, 4.5f), 1.6f);
            Spot(lights, "Spot_West", new Vector3(-4.3f, Height - 0.1f, -4.3f), 1.2f);

            MenuLoopSetup.RemoveObject("[Rooms]");
            GameObject rooms = MenuLoopSetup.EnsureRoot("[Rooms]");
            GameObject roomRoot = MenuLoopSetup.EnsureChild(rooms, "Room_L1");
            roomRoot.transform.position = Vector3.zero;
            Room r = MenuLoopSetup.EnsureComponent<Room>(roomRoot);
            r.id = "L1";
            r.title = "THE RANGE";
            r.floor = "LASER TEST";
            r.rect = new Vector4(X0, Z0, X1, Z1);
            r.height = Height;
            r.neighbours = new string[0];
            EditorUtility.SetDirty(r);

            // The things that burn, round her start (in the 2.5 m radius of a line that ends on her).
            MenuLoopSetup.RemoveObject("[Breakables]");
            GameObject breakables = MenuLoopSetup.EnsureRoot("[Breakables]");
            BreakableAssets.Table(breakables, "Table_East", Start + new Vector3(1.9f, 0f, 0.6f), 90f);
            BreakableAssets.Table(breakables, "Table_West", Start + new Vector3(-1.9f, 0f, 1.4f), 90f);
            BreakableAssets.Barricade(breakables, "Barricade_South", Start + new Vector3(1.2f, 0f, -2.2f), 0f);
            MenuLoopSetup.RemoveObject("[Props]");
            GameObject props = MenuLoopSetup.EnsureRoot("[Props]");
            foreach ((string name, Vector3 at, float yaw) in new[]
            {
                ("Crate_1", Start + new Vector3(1.4f, 0f, 2.2f), 10f),
                ("Crate_2", Start + new Vector3(-1.1f, 0f, -1.4f), 35f),
                ("Crate_3", Start + new Vector3(-0.9f, 0f, 3.4f), 0f),
            })
            {
                GameObject crate = PropAssets.Crate(name, at, yaw);
                crate.transform.SetParent(props.transform, true);
            }

            MenuLoopSetup.RemoveObject("[Figures]");
            GameObject figures = MenuLoopSetup.EnsureRoot("[Figures]");
            RoomKit.Spawn(figures, "Guard_Laser", "soldier_laser", SoldierAt, 180f);
            EnemySpawn guard = RoomKit.Spawn(figures, "Guard_Bystander", "guard_pistol", GuardAt, 45f);
            guard.passiveUntilFlag = NeverFlag;
            EditorUtility.SetDirty(guard);
            RoomKit.Sign(room, "Sign_Key", "LASER: MK_ORZABAL + DEFEND KEY BENDS THE STREAM", new Vector3(0f, 2.6f, Z0 + 0.05f), Vector3.forward, new Vector2(7f, 0.4f));

            MenuLoopSetup.EnsureLucy(catalog, Start, 0f);
            GameObject camerasRoot = LookTestSetup.ResetCameras();
            FixedCameraDirector director = MenuLoopSetup.EnsureComponent<FixedCameraDirector>(camerasRoot);
            FixedCamera hall = MenuLoopSetup.EnsureFixedCamera(camerasRoot, "Cam_L1", new Vector3(6.6f, 4.2f, -6.4f), new Vector3(-0.5f, 0.8f, 0.6f), 62f);
            director.SetDefaultCamera(hall);
            MenuLoopSetup.EnsureCameraZone(camerasRoot, "Zone_All", new Vector3(cx, 1f, cz), new Vector3(w, 3f, d), hall, 1);

            RoomKit.BakeNavMesh(room, MenuLoopSetup.ScenesFolder + "/LaserTest_NavMesh.asset");
            MenuLoopSetup.EnsureGameplaySystems();
            MenuLoopSetup.EnsureRuntimeUi();
            MenuLoopSetup.EnsureShotPoints(new[] { hall });
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            MenuLoopSetup.CleanBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[LaserTestSetup] built LaserTest: the laser soldier, a passive guard, two tables, a barricade, three crates.");
        }

        private static void Spot(GameObject parent, string name, Vector3 at, float intensity)
        {
            GameObject go = MenuLoopSetup.EnsureChild(parent, name);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(90f, 0f, 0f));
            Light l = MenuLoopSetup.EnsureComponent<Light>(go);
            l.type = LightType.Spot;
            l.spotAngle = 95f;
            l.range = 8f;
            l.intensity = intensity;
            l.color = new Color(0.92f, 0.94f, 1f);
            l.shadows = LightShadows.Hard;
        }
    }
}
#endif
