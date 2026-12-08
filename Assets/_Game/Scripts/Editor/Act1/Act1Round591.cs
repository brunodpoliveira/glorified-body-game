#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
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
    /// Round 591 (Bruno, 2026-12-06, the five written items; production/round_591_game_changes.md) on the saved scenes, no rebuild (the
    /// builders DemoHold, DemoNight and DemoPublic make the same at the next build):
    /// - H5: the vinyl on the glass card door reads AIRLOCK. CARD ACCESS ONLY. (DemoHold.CardDoorSign).
    /// - H4: the booth button asks "Press the door release?", and a label plate over it reads THEATER DOOR RELEASE.
    /// - H2: the runner's two lines (and, until round 633, the give line of the card) from the bark book (Resources/Barks/barks.csv, the copy of game/barks.csv).
    /// - G8: L42, the ONS email thread, on a second clerk's monitor (the east desk). G9: L43, the ONS service schedule, in a binder on a
    ///   wall shelf east of the roster L29. Both get their final look (Act1Logs).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round591.Patch (safe to run again).
    /// </summary>
    public static class Act1Round591
    {
        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!System.IO.File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var done = new List<string> { Hold(), Booth(), Runner() };
                Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                Room g8 = rooms.FirstOrDefault(r => r.id == "G8"), g9 = rooms.FirstOrDefault(r => r.id == "G9");
                var fresh = new List<ItemPickup>();
                if (g8 != null) done.Add(Email(g8, fresh));
                if (g9 != null) done.Add(Binder(g9, fresh));
                if (fresh.Count > 0) done.Add($"{Act1Logs.Build(new[] { g8, g9 }.Where(r => r != null), fresh)} logs dressed");
                Debug.Log($"[Act1Round591] {scene.name}: {string.Join("; ", done)}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        private static IEnumerable<T> All<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        private static string Hold()
        {
            SignWords sign = All<SignWords>().FirstOrDefault(s => s.name == "Sign_Card_Door");
            if (sign == null) return "no card door sign";
            sign.words = DemoHold.CardDoorSign;
            EditorUtility.SetDirty(sign);
            Act1Signs.DressNew(new[] { sign }, Act1Details.MeshFolder + "/Signs591");
            return $"card door '{Act1Signs.Words(sign)?.text}'";
        }

        private static string Booth()
        {
            FlagSwitch sw = All<FlagSwitch>().FirstOrDefault(s => s.name == "Theater_Release");
            if (sw == null) return "no booth switch";
            sw.question = DemoHold.ReleaseQuestion;
            sw.hint = "press the door release";
            EditorUtility.SetDirty(sw);
            // The plate: 0.32 m over the middle of the button's box, on the wall face behind it, facing the booth.
            Bounds b = sw.GetComponent<Renderer>() != null ? sw.GetComponent<Renderer>().bounds : new Bounds(sw.transform.position, Vector3.one * 0.2f);
            foreach (Renderer r in sw.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(r.bounds);
            Room room = sw.GetComponentInParent<Room>(true);
            Vector3 toRoom = room != null ? room.Centre - sw.transform.position : Vector3.back;
            Vector3 face = Mathf.Abs(toRoom.x) > Mathf.Abs(toRoom.z) ? new Vector3(Mathf.Sign(toRoom.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(toRoom.z));
            // The box is thinnest along the wall's normal: that axis wins when the room centre is off to the side.
            Vector3 size = b.size;
            if (size.x < size.z * 0.5f) face = new Vector3(Mathf.Sign(toRoom.x == 0f ? 1f : toRoom.x), 0f, 0f);
            else if (size.z < size.x * 0.5f) face = new Vector3(0f, 0f, Mathf.Sign(toRoom.z == 0f ? -1f : toRoom.z));
            float back = Vector3.Dot(b.extents, new Vector3(Mathf.Abs(face.x), 0f, Mathf.Abs(face.z)));
            Vector3 at = new Vector3(b.center.x, b.max.y + 0.08f + DemoHold.ReleasePlateSize.y * 0.5f, b.center.z) - face * (back - 0.02f);
            Transform parent = room != null ? room.transform.Find("[Props]") : sw.transform.parent;
            GameObject plate = RoomKit.Sign(parent != null ? parent.gameObject : sw.transform.parent.gameObject, "Sign_Theater_Release", DemoHold.ReleasePlate, at, face, DemoHold.ReleasePlateSize, 20);
            SignWords words = plate.GetComponent<SignWords>();
            if (words != null) Act1Signs.DressNew(new[] { words }, Act1Details.MeshFolder + "/Signs591");
            return $"booth '{sw.question}', plate at {at:F2} facing {face}";
        }

        private static string Runner()
        {
            // Since round 633 the runner has no card and no give line (Act1Round633): only his two lines.
            string one = DemoHold.Bark("h2_runner_1"), two = DemoHold.Bark("h2_runner_2");
            int n = 0;
            foreach (EnemySpawn s in All<EnemySpawn>())
            {
                if (s.escapeLines == null || s.escapeLines.Length != 2 || s.kind != "labworker") continue;
                s.escapeLines = new[] { one, two };
                EditorUtility.SetDirty(s);
                n++;
            }
            return $"{n} runner(s): '{one}' / '{two}'";
        }

        private static Transform Props(Room r) => r.transform.Find("[Props]");

        /// <summary>A copy of the clerk's monitor (its box and its model) on the east desk, and L42 on its glass.</summary>
        private static string Email(Room g8, List<ItemPickup> fresh)
        {
            Transform props = Props(g8);
            if (props == null) return "G8 has no [Props]";
            Transform box = props.Find("Clerk_Monitor");
            if (box == null) return "G8 has no Clerk_Monitor";
            // L42 on the glass of the second monitor (as DemoNight: L42At against G8MonitorB). ItemAssets.Pickup takes a position in
            // [Props] (2026-12-07: a world point there put L42, L43 and L13 at twice the room's offset, 3 m under the floor).
            Transform was = props.Find("L42_Ons_Email"), monitorB = props.Find("Clerk_Monitor_B");
            if (was != null && monitorB != null)
            {
                was.localPosition = monitorB.localPosition + (DemoNight.L42At - DemoNight.G8MonitorB);
                return $"L42 moved to {was.position:F2}";
            }
            if (was != null) return "L42 is there";
            Vector3 shift = props.TransformVector(DemoNight.G8MonitorB - new Vector3(8.5f, 0.94f, -18.75f));
            foreach (Transform t in props.Cast<Transform>().Where(t => t.name.StartsWith("Clerk_Monitor") && !t.name.Contains("_B")).ToList())
            {
                Transform copy = Object.Instantiate(t.gameObject, props).transform;
                copy.name = t.name.Replace("Clerk_Monitor", "Clerk_Monitor_B");
                copy.SetPositionAndRotation(t.position + shift, t.rotation);
            }
            Vector3 l42 = box.localPosition + (DemoNight.G8MonitorB - new Vector3(8.5f, 0.94f, -18.75f)) + (DemoNight.L42At - DemoNight.G8MonitorB);
            GameObject pickup = ItemAssets.Pickup(props.gameObject, "L42_Ons_Email", DemoNight.L42(), PrimitiveType.Cube, l42, new Vector3(0.34f, 0.24f, 0.01f), props.rotation);
            fresh.Add(pickup.GetComponent<ItemPickup>());
            return $"L42 at {pickup.transform.position:F2}";
        }

        /// <summary>A wall shelf east of the roster L29, and L43 in a binder on it.</summary>
        private static string Binder(Room g9, List<ItemPickup> fresh)
        {
            Transform props = Props(g9);
            if (props == null) return "G9 has no [Props]";
            Transform roster = props.Find("L29_Holiday_Roster");
            Transform was = props.Find("L43_Ons_Schedule"), oldShelf = props.Find("Binder_Shelf");
            if (was != null && oldShelf != null)
            {
                // A patch again: the binder on the shelf (a [Props] position, as ItemAssets.Pickup takes it).
                Vector3 d = DemoNight.L43At - DemoNight.G9Shelf;
                was.localPosition = oldShelf.localPosition + new Vector3(d.x, (DemoNight.ShelfSize.y + DemoNight.BinderSize.y) * 0.5f, d.z); // on the shelf's top
                return $"L43 moved to {was.position:F2} (roster {(roster != null ? roster.position.ToString("F2") : "none")})";
            }
            if (was != null) return "L43 is there";
            Vector3 shelfAt = props.TransformPoint(DemoNight.G9Shelf), binderAt = props.TransformPoint(DemoNight.L43At);
            if (roster != null)
            {
                // The roster as it stands in the level (the Act1 layout may move a wall): the shelf keeps its offset from it.
                Vector3 off = roster.position - props.TransformPoint(new Vector3(29.6f, 1.5f, -9.14f));
                shelfAt += off; binderAt += off;
            }
            GameObject shelf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shelf.name = "Binder_Shelf";
            shelf.transform.SetParent(props, true);
            shelf.transform.SetPositionAndRotation(shelfAt, props.rotation);
            shelf.transform.localScale = DemoNight.ShelfSize;
            shelf.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Shared/Surfaces/M_Shared_painted_steel.mat") ?? DemoRoom.Grey(0.3f);
            GameObject pickup = ItemAssets.Pickup(props.gameObject, "L43_Ons_Schedule", DemoNight.L43(), PrimitiveType.Cube, props.InverseTransformPoint(binderAt + Vector3.up * 0.02f), DemoNight.BinderSize, props.rotation);
            fresh.Add(pickup.GetComponent<ItemPickup>());
            return $"L43 at {pickup.transform.position:F2} (roster {(roster != null ? roster.position.ToString("F2") : "none")})";
        }
    }
}
#endif
