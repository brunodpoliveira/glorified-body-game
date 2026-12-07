#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GlorifiedBody.Editor.Demo;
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
    /// Round 598 (Bruno, 2026-12-07, the five questions of the level build):
    /// - G8 (item 1, "4 soldiers in G8"): at her first visit to G8, four soldiers come in from the break room G11 (VisitSquad, the flag
    ///   g8_squad). The firemen rule of round 526 does not change: four kills in G8 and one burn give the firemen's window there.
    /// - L13 (round 591): when the firemen come to G8, the case of fireman B's gas launcher stands by the north wall, the card on its lid.
    /// - U0 (item 4, "Move it to U0"): the hand truck stands in the dust tunnel, in front of the steel door (Act1Finish.Truck).
    /// - The shortcut doors SC1 to SC4 (item 2): Shortcuts (the next step of this work).
    /// In the build (Act1World, World; the truck in Act1Finish) and on the saved scenes with no rebuild:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round598.Patch (safe to run again).
    /// </summary>
    public static class Act1Round598
    {
        public const string SquadFlag = "g8_squad", SquadGroup = "G8_Squad", CaseGroup = "Firemen_Case_G8", CaseName = "Launcher_Case", L13Name = "L13_Standing_Order";

        /// <summary>The four soldiers in the break room G11 (plan metres, the frame of the room's [Props]): off the line through the door to G8.</summary>
        public static readonly (string name, string kind, Vector3 at)[] Squad =
        {
            ("G8_Squad_A", "soldier_rifle", new Vector3(2.0f, 0f, -17.0f)),
            ("G8_Squad_B", "soldier_pistol", new Vector3(2.0f, 0f, -21.0f)),
            ("G8_Squad_C", "soldier_rifle", new Vector3(0.5f, 0f, -17.6f)),
            ("G8_Squad_D", "soldier_shield", new Vector3(0.5f, 0f, -20.4f)),
        };

        /// <summary>The launcher case on the floor by the north wall of G8, west of the door to G5 (plan): 0.9 x 0.35 x 0.5 m.</summary>
        public static readonly Vector3 CaseAt = new Vector3(10.9f, 0f, -16.65f), CaseSize = new Vector3(0.9f, 0.35f, 0.5f);

        public static ItemDefinition L13() => DemoItems.Log("l13_standing_order", "A LAMINATED CARD",
            DemoPlan.Log("L13", "STANDING ORDER 41. PNEUMATIC LAUNCHER: CONDITIONS OF USE.")); // the plan's cell holds the whole card: this is only the fallback

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!System.IO.File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var done = new List<string>();
                Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                Room Get(string id) => rooms.FirstOrDefault(r => r.id == id);
                Room g8 = Get("G8"), u0 = Get("U0"), u1 = Get("U1");
                if (g8 != null) done.Add(G8(g8));
                if (u0 != null) done.Add(Truck(u0, u1));
                Debug.Log($"[Act1Round598] {scene.name}: {string.Join("; ", done)}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>The build (Act1World): G8. The truck is Act1Finish's.</summary>
        public static void World(GameObject world)
        {
            Room g8 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "G8");
            Debug.Log("[Act1Round598] " + (g8 != null ? G8(g8) : "no G8"));
        }

        public static string G8(Room g8)
        {
            Transform props = g8.transform.Find("[Props]");
            GameObject figures = MenuLoopSetup.EnsureChild(g8.gameObject, "[Figures]");
            if (props == null) return "G8 has no [Props]";
            // The squad: a group that its flag shows, where she cannot see it.
            Transform oldSquad = figures.transform.Find(SquadGroup);
            if (oldSquad != null) Object.DestroyImmediate(oldSquad.gameObject);
            GameObject group = MenuLoopSetup.EnsureChild(figures, SquadGroup);
            FlagGate gate = MenuLoopSetup.EnsureComponent<FlagGate>(group);
            gate.flag = SquadFlag;
            gate.showWhenRaised = true;
            gate.waitUnseen = true;
            foreach ((string name, string kind, Vector3 at) in Squad)
                RoomKit.Spawn(group, name, kind, props.TransformPoint(at), 90f);
            // The watcher stays on [Figures] (always on): the group is hidden until the flag.
            VisitSquad watch = MenuLoopSetup.EnsureComponent<VisitSquad>(MenuLoopSetup.EnsureChild(figures, "G8_Squad_Watch"));
            watch.room = g8;
            watch.flag = SquadFlag;
            watch.group = group.transform;
            EditorUtility.SetDirty(watch);
            // L13 on the launcher case, with the firemen.
            Transform oldCase = props.Find(CaseGroup);
            if (oldCase != null) Object.DestroyImmediate(oldCase.gameObject);
            GameObject caseGroup = MenuLoopSetup.EnsureChild(props.gameObject, CaseGroup);
            FlagGate caseGate = MenuLoopSetup.EnsureComponent<FlagGate>(caseGroup);
            caseGate.flag = FiremanDirector.CamePrefix + "G8";
            caseGate.showWhenRaised = true;
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = CaseName;
            box.transform.SetParent(caseGroup.transform, false);
            box.transform.SetPositionAndRotation(props.TransformPoint(CaseAt + Vector3.up * CaseSize.y * 0.5f), props.rotation);
            box.transform.localScale = CaseSize;
            box.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Shared/Surfaces/M_Shared_painted_steel.mat") ?? DemoRoom.Grey(0.4f); // a painted steel case
            // Pickup takes a local position: the group sits at the origin of [Props], so the plan point is right as it is.
            GameObject card = ItemAssets.Pickup(caseGroup, L13Name, L13(), PrimitiveType.Cube, CaseAt + Vector3.up * (CaseSize.y + 0.006f), new Vector3(0.21f, 0.01f, 0.3f), props.rotation);
            string logs = $"{Act1Logs.Build(new[] { g8 }, new List<ItemPickup> { card.GetComponent<ItemPickup>() })} log dressed";
            return $"G8 squad of {Squad.Length} in G11 under {SquadGroup} ({SquadFlag}); L13 on the case at {box.transform.position:F2} ({caseGate.flag}); {logs}";
        }

        /// <summary>The truck from U1 to U0 (round 598).</summary>
        private static string Truck(Room u0, Room u1)
        {
            if (u1 != null)
            {
                Transform old = u1.transform.Find("[Props]/" + Act1Finish.TruckName);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            Transform props = u0.transform.Find("[Props]");
            if (props == null) return "U0 has no [Props]";
            Act1Finish.Truck(props.gameObject, u0);
            Transform t = props.Find(Act1Finish.TruckName);
            return $"hand truck in U0 at {t.position:F2}";
        }

        /// <summary>The walls of the rooms of the four shortcut doors, as the saved scenes hold them (a read, nothing is saved).</summary>
        public static void Dump()
        {
            var sb = new StringBuilder();
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!System.IO.File.Exists(path)) continue;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (Room r in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => new[] { "G17b", "G9b", "G18", "G10", "G16", "G4", "W11", "W12", "U0", "U1", "G8", "G9", "G11" }.Contains(r.id)))
                {
                    Transform props = r.transform.Find("[Props]");
                    Transform monitor = props != null ? props.Find("Clerk_Monitor") : null;
                    if (props != null)
                        foreach (Transform p in props.Cast<Transform>().Where(p => p.name.Contains("Roster") || p.name.Contains("L29") || p.name.StartsWith("L4") || p.name.StartsWith("L13") || p.name.StartsWith("Clerk") || p.name.Contains("Shelf") || p.name.Contains("Desk")))
                            sb.AppendLine($"  prop {p.name} local {p.localPosition:F2} world {p.position:F2}");
                    sb.AppendLine($"== {path} {r.id} root {r.transform.position:F2} rot {r.transform.eulerAngles:F0} rect {r.rect} [Props] local {(props != null ? props.localPosition.ToString("F2") : "-")}"
                        + (monitor != null ? $" Clerk_Monitor local {monitor.localPosition:F2} world {monitor.position:F2}" : "")
                        + $" exits {string.Join(", ", r.exits.Select(e => $"{e.to}@{e.mouth:F1}"))}");
                    foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                    {
                        string n = t.name;
                        if (!(n.StartsWith("Wall") || n.StartsWith("Lintel") || n.StartsWith("FireDoor") || n.StartsWith("Hand_Truck") || n.StartsWith("[") || n.Contains("Shell") || n.Contains("Skirting") || n.StartsWith("Doorway") || n.StartsWith("Frame"))) continue;
                        Renderer rd = t.GetComponent<Renderer>();
                        Collider c = t.GetComponent<Collider>();
                        Bounds b = rd != null ? rd.bounds : c != null ? c.bounds : new Bounds(t.position, Vector3.zero);
                        sb.AppendLine($"  {PathOf(t, r.transform)} at {t.position:F2} bounds {b.min:F2}..{b.max:F2} mesh {MeshName(t)} col {(c != null ? c.GetType().Name : "-")}");
                    }
                }
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.Environment.GetEnvironmentVariable("HOME"), "MEGA/code/glorified-body-game/runs/r598_walls.txt"), sb.ToString());
            Debug.Log("[Act1Round598] walls dumped to runs/r598_walls.txt");
        }

        private static string MeshName(Transform t)
        {
            MeshFilter f = t.GetComponent<MeshFilter>();
            return f != null && f.sharedMesh != null ? f.sharedMesh.name : "-";
        }

        private static string PathOf(Transform t, Transform root)
        {
            string p = t.name;
            for (Transform x = t.parent; x != null && x != root; x = x.parent) p = x.name + "/" + p;
            return p;
        }
    }
}
#endif
