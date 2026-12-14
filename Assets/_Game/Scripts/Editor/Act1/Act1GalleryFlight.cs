#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The flight of the scientists from the control room of the gallery H7 (rounds 569 and 570; Bruno: "add a sequence where lucy comes
    /// into the control room where a number of scientists run awawy in fear and the ones + guards currently in the room continue to
    /// fight"; his pick: "go out through the fire door to H8, ahead of her. The door shuts behind them").
    /// Four unarmed lab workers (PROPOSED: three to five) stand at the control window. When she comes in from the landing, they run
    /// through the fire door to the save room H8 (RoomFlight), with the stock fear barks of the lab workers (barks.csv, "retreats, fear at
    /// the limit", and "cower"). When they are through, the door shuts behind them (its jamFlag), and once she is not in H8 they are gone
    /// (they went on through the office). She opens the door with its lever, as before. The three armed scientists and the shield guard
    /// stay and fight. The places are PROPOSED.
    /// In the build (Act1World, after Act1HoldFixes.World) and on the saved scenes (Act1 and the ward slice) with no rebuild:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1GalleryFlight.Patch
    /// </summary>
    public static class Act1GalleryFlight
    {
        public const string GroupName = "Group_Flight", FlightName = "Flight_H7", SpotsName = "Spots";
        public const string StartFlag = "hold_h7_flight", ShutFlag = "hold_h7_flight_shut", GoneFlag = "hold_h7_fled";
        public const string DoorName = "FireDoor_H7_H8";

        /// <summary>The four at the west end of the console row (clear of the guard station: a run from x 2.6 caught on it), in front of the standing consoles (Act1GalleryConsoles: their fronts at z 27.33), facing the window (world metres; floor 2 of Act1 is the greybox frame), the cower pose (CivilianBrain variant).</summary>
        public static readonly (string name, Vector3 at, float yaw, int variant)[] Runners =
        {
            ("Scientist_Flee_1", new Vector3(-2.4f, 0f, 27.5f), 0f, 0),
            ("Scientist_Flee_2", new Vector3(-1.3f, 0f, 27.4f), 0f, 2),
            ("Scientist_Flee_3", new Vector3(-0.2f, 0f, 26.95f), 0f, 3),
            ("Scientist_Flee_4", new Vector3(1.2f, 0f, 26.95f), 0f, 0),
        };

        /// <summary>
        /// Where each one runs in H8: clear of the cot, the sink, the save machine and the doorway. T84 (2026-12-13): Spot_4 was at
        /// (3.4, 21.9), 1.1 m from the doorway and on the way of the others: a body there held the door open, and the others jammed at it.
        /// Now it is in the north-east corner, 2.1 m from the doorway (the fourth one is the nearest to the door: it goes first, RoomFlight).
        /// </summary>
        public static readonly Vector3[] Spots =
        {
            new Vector3(3.1f, 0f, 20.7f),
            new Vector3(4.9f, 0f, 20.2f),
            new Vector3(5.5f, 0f, 21.5f),
            new Vector3(6.0f, 0f, 22.2f),
        };

        public static string Apply(IEnumerable<Room> rooms)
        {
            List<Room> list = rooms.ToList();
            Room h7 = list.FirstOrDefault(r => r.id == "H7"), h8 = list.FirstOrDefault(r => r.id == "H8");
            if (h7 == null || h8 == null) return "no H7 or no H8 here";
            Transform figures = h7.transform.Find("[Figures]"), story = h7.transform.Find("[Story]");
            if (figures == null || story == null) return "H7 has no [Figures] or [Story]";
            foreach (Transform parent in new[] { figures, story })
                foreach (string old in new[] { GroupName, FlightName })
                    for (Transform t = parent.Find(old); t != null; t = parent.Find(old)) Object.DestroyImmediate(t.gameObject);

            var flightObj = new GameObject(FlightName);
            flightObj.transform.SetParent(story, false);
            flightObj.transform.position = h7.Centre;
            var spots = new GameObject(SpotsName);
            spots.transform.SetParent(flightObj.transform, false);
            var group = new GameObject(GroupName);
            group.transform.SetParent(figures, false);
            for (int i = 0; i < Runners.Length; i++)
            {
                var spot = new GameObject("Spot_" + (i + 1));
                spot.transform.SetParent(spots.transform, false);
                spot.transform.position = Spots[i];
                EnemySpawn s = RoomKit.Spawn(group, Runners[i].name, "labworker", Runners[i].at, Runners[i].yaw, Runners[i].variant);
                s.escapeTo = spot.transform;
                s.escapeLines = new string[0]; // the stock fear barks (CivilianBrain: "retreats, fear at the limit", then "cower")
                s.cowerFlag = "";
                EditorUtility.SetDirty(s);
            }

            FireDoor door = h7.transform.parent.GetComponentsInChildren<FireDoor>(true).FirstOrDefault(d => d.name == DoorName);
            if (door != null)
            {
                var flags = (door.jamFlag ?? "").Split(',').Select(f => f.Trim()).Where(f => f.Length > 0).ToList();
                if (!flags.Contains(ShutFlag)) flags.Add(ShutFlag);
                door.jamFlag = string.Join(",", flags);
                EditorUtility.SetDirty(door);
            }

            RoomFlight flight = flightObj.AddComponent<RoomFlight>();
            flight.roomId = "H7";
            flight.toRoom = "H8";
            flight.group = group.transform;
            flight.door = door;
            flight.startFlag = StartFlag;
            flight.shutFlag = ShutFlag;
            flight.goneFlag = GoneFlag;
            EditorUtility.SetDirty(flight);
            return $"H7: {Runners.Length} scientists run to H8, the door {(door != null ? door.name + " jams on " + door.jamFlag : "NOT FOUND")}";
        }

        /// <summary>The build (Act1World.Build, after Act1HoldFixes.World).</summary>
        public static void World(GameObject world) => Debug.Log("[Act1GalleryFlight] " + Apply(world.GetComponentsInChildren<Room>(true)));

        /// <summary>The saved scenes (Act1, then the ward slice), no rebuild: nothing here is in the NavMesh.</summary>
        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                string done = Apply(Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None));
                Debug.Log($"[Act1GalleryFlight] {scene.name}: {done}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }
    }
}
#endif
