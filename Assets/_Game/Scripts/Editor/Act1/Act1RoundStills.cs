#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The frame sheets of rounds 591 to 605 for Bruno: for each new thing, the fixed camera of its room that shows it best, and a close
    /// view. Nothing is saved. GB_STILLS_SET=rounds (the default): the signs, logs and props of rounds 591, 593, 598 and the W14 drawings.
    /// GB_STILLS_SET=sc_before or sc_after: the four shortcut doors, from the cameras of both rooms and close from each side.
    /// Batch: GB_STILLS_SET=rounds tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1RoundStills.Run. PNGs in Folder
    /// (tools/art_puzzle_sheet.py makes the tall sheets).
    /// </summary>
    public static class Act1RoundStills
    {
        public static string Folder => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/act1_slice/round598");

        /// <summary>The things of the rounds: the file tag, the room, the object (a trailing * takes every object with that start), a flag to show, the close distance.</summary>
        public static readonly (string tag, string room, string focus, string flag, float close)[] Things =
        {
            ("r591_h5_card_door_sign", "H5", "Sign_Card_Door", "", 1.6f),
            ("r591_h4_release_plate", "H4", "Sign_Theater_Release", "", 0.9f),
            ("r591_g8_l42_monitor", "G8", "L42_Ons_Email", "", 1.0f),
            ("r591_g9_l43_binder", "G9", "L43_Ons_Schedule", "", 1.0f),
            ("r593_w3_curtain", "W3", "Curtain_W3", "", 2.2f),
            ("r593_g5_sheeting", "G5", "Gate_Sheeting", "", 2.6f),
            ("r593_g10_radio", "G10", "Radio_Model", "", 1.0f),
            ("r598_g8_l13_case", "G8", "Firemen_Case_G8", "firemen_came:G8", 1.4f),
            ("r598_u0_hand_truck", "U0", "Hand_Truck", "", 2.4f),
            ("w14_drawings", "W14", "Drawing_*", "", 3.4f),
        };

        public static void Run()
        {
            string set = System.Environment.GetEnvironmentVariable("GB_STILLS_SET");
            if (string.IsNullOrEmpty(set)) set = "rounds";
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(Folder);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int n = 0;
            if (set == "rounds")
                foreach ((string tag, string roomId, string focus, string flag, float close) in Things)
                {
                    Room room = rooms.FirstOrDefault(r => r.id == roomId);
                    if (room == null) { Debug.LogWarning("[Act1RoundStills] no room " + roomId); continue; }
                    if (flag != "") Raise(flag);
                    Transform[] found = room.GetComponentsInChildren<Transform>(true).Where(t => focus.EndsWith("*") ? t.name.StartsWith(focus.TrimEnd('*')) : t.name == focus).ToArray();
                    Renderer[] rs = found.SelectMany(t => t.GetComponentsInChildren<Renderer>(true)).Where(r => r.gameObject.activeInHierarchy).ToArray();
                    if (rs.Length == 0) { Debug.LogWarning($"[Act1RoundStills] {tag}: no {focus} in {roomId}"); continue; }
                    Bounds b = rs[0].bounds;
                    foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                    n += Pair(set, tag, room, b.center, close);
                }
            else
                foreach ((string id, string fromId, string toId, char side) in Act1Shortcuts.Doors)
                {
                    Room from = rooms.FirstOrDefault(r => r.id == fromId), to = rooms.FirstOrDefault(r => r.id == toId);
                    if (from == null || to == null) continue;
                    Vector3 mouth = Act1Shortcuts.Mouth(id, from, to, side) + Vector3.up * 1.2f;
                    foreach (Room room in new[] { from, to }) n += Pair(set, $"{id}_{room.id}", room, mouth, 2.6f);
                }
            Debug.Log($"[Act1RoundStills] {set}: {n} stills in {Folder}");
        }

        /// <summary>The best camera of the room on the point, and a close view from the room's side. Returns the number of stills.</summary>
        private static int Pair(string set, string tag, Room room, Vector3 point, float close)
        {
            int n = 0;
            FixedCamera best = room.GetComponentsInChildren<FixedCamera>(true)
                .Where(c => Vector3.Angle(c.transform.forward, point - c.transform.position) < c.fieldOfView * 0.55f)
                .OrderBy(c => Vector3.Angle(c.transform.forward, point - c.transform.position) + Vector3.Distance(c.transform.position, point) * 2f).FirstOrDefault();
            string pre = set == "rounds" ? "" : set + "_";
            if (best != null)
            {
                Act1ArtPuzzleLock.Shot(Path.Combine(Folder, $"{pre}{tag}_game_{best.name}.png"), best.transform.position, best.transform.rotation, best.fieldOfView);
                n++;
            }
            Vector3 toRoom = room.Centre - point;
            toRoom.y = 0f;
            if (toRoom.sqrMagnitude < 0.01f) toRoom = Vector3.back;
            Vector3 eye = point + toRoom.normalized * close + Vector3.up * Mathf.Min(0.5f, close * 0.25f);
            Act1ArtPuzzleLock.Shot(Path.Combine(Folder, $"{pre}{tag}_close.png"), eye, Quaternion.LookRotation(point - eye), 55f);
            return n + 1;
        }

        /// <summary>Shows what a flag shows (the FlagGate children), as the game does when the flag goes up.</summary>
        private static void Raise(string flag)
        {
            foreach (FlagGate gate in Object.FindObjectsByType<FlagGate>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g.flag == flag))
                for (int i = 0; i < gate.transform.childCount; i++) gate.transform.GetChild(i).gameObject.SetActive(gate.showWhenRaised);
        }
    }
}
#endif
