#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The sign words of the wing and the towers (round 788, CANON; Bruno, 2026-12-18: "yes, approve all 33 with director of
    /// finance in row 21"; the table is in RULINGS.md and DEMO_PLAN.md §7). The spelling is American. This step runs after the
    /// rooms and the story parts, on the signs that stand: it changes the words of a plate, adds a new plate, and removes a plate
    /// that the table does not have. Safe to run again: a plate with the right words stays as it is.
    /// The greybox has no door leaves on the offices of E5 and the guest rooms of E4, so their plates hang on the wall of each
    /// place (PROPOSED places; the words are the table's).
    /// </summary>
    public static partial class Act1Wing
    {
        private static string Signs(GameObject world, bool whole)
        {
            var did = new List<string>();
            void Note(bool changed, string what) { if (changed) did.Add(what); }

            // Row 32, 31 and 33: the ward (both scenes).
            Note(Reword(world, Storage, "W17_Sign_Cage", "CONTROLLED SUBSTANCES.\nPHARMACY STAFF ONLY.", new Vector2(1.1f, 0.34f), 30), "W17 cage");
            Note(Reword(world, Storage, "W17_Sign_Stacks", "ROLLING STACKS.\nONE AISLE AT A TIME.", new Vector2(1.6f, 0.4f), 34), "W17 stacks");
            Room storage = Find(world, Storage), w11 = Find(world, "W11");
            Transform stacks = storage != null ? storage.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "W17_Sign_Stacks") : null;
            if (stacks != null)
                Note(Paper(stacks.parent.gameObject, "W17_Note_Stacks", "Look down the aisle\nbefore you turn\nthe wheel.", stacks.position + new Vector3(0f, -0.03f, 1.08f), -stacks.forward,
                    new Vector2(0.4f, 0.26f), 15, 4f), "W17 hand note");
            if (storage != null && w11 != null)
            {
                // The old door of the cold room: the doorway from W11 into the storage hall (the exit of W17 to W11 that is not the old one).
                Vector3 o = storage.transform.position;
                Room.Exit[] ways = storage.exits.Where(e => e.to == "W11").ToArray();
                if (ways.Length > 0)
                {
                    Room.Exit way = ways.OrderBy(e => e.mouth.x).First();
                    Vector3 mouth = o + way.mouth, into = -way.outward.normalized; // outward: out of W17, into W11
                    Note(Put(w11, "[Props]", "W11_Sign_Storage", "STORAGE.\nSTAFF ONLY.", mouth - into * 0.17f + Vector3.up * 2.58f, -into, new Vector2(1.3f, 0.36f), 34), "W11 old cold room door");
                }
            }
            if (!whole) return did.Count == 0 ? "" : $"the sign words of round 788: {string.Join(", ", did)}";

            float f = Floor1Y;
            // Row 2: the lobby.
            Note(Reword(world, Lobby, "P0_Sign_Wing", "PATIENT WING\nWING 1. QUIET HOURS 20:00 TO 07:00.", new Vector2(2.6f, 0.46f), 34), "P0 lobby");
            // Rows 3, 6, 7, 9, 11: the door plates of the corridor.
            Note(Reword(world, Corridor, "P1_Sign_Bay", "BAYS 1 TO 4", new Vector2(0.9f, 0.3f), 40), "P2 door");
            Note(Reword(world, Corridor, "P1_Sign_Private", "PRIVATE ROOM", new Vector2(0.9f, 0.3f), 40), "P4 door");
            Note(Reword(world, Corridor, "P1_Sign_Lounge", "DAY LOUNGE", new Vector2(0.9f, 0.3f), 40), "P3 door");
            Note(Reword(world, Corridor, "P1_Sign_Station", "NURSES' STATION", new Vector2(0.9f, 0.3f), 40), "P5 door");
            Note(Reword(world, Corridor, "P1_Sign_Cold", "COLD ROOM.\nAUTHORIZED STAFF ONLY.\nKEEP THIS DOOR SHUT.", new Vector2(1.1f, 0.5f), 30), "W16 door");
            // Rows 4 and 5: the bay.
            Note(Reword(world, Bay, "P2_Sign_Bay", "PATIENTS AT REST.\nPLEASE KEEP YOUR VOICE DOWN.\nNO VISITORS AFTER 20:00.", new Vector2(2.6f, 0.62f), 34), "P2 inside");
            Room bay = Find(world, Bay);
            if (bay != null)
            {
                (float z, bool west)[] beds = { (-28.6f, true), (-24.4f, true), (-28.6f, false), (-24.4f, false) }; // as DressBay
                for (int i = 0; i < beds.Length; i++)
                    Note(Put(bay, "[Props]", $"P2_Sign_Bed_{i + 1}", $"BAY {i + 1}", new Vector3(beds[i].west ? -8f + 0.17f : 4f - 0.17f, f + 1.75f, beds[i].z),
                        beds[i].west ? Vector3.right : Vector3.left, new Vector2(0.6f, 0.22f), 36), $"P2 bed {i + 1}");
            }
            // Row 8: the name card (no initials; round 789, Bruno: "Approve both": DO NOT DISTURB, NOTHING BY MOUTH goes). Row 10: no plate over the board.
            Note(Reword(world, Private, "P4_Sign_Private", "DO NOT DISTURB.\nNO VISITORS EXCEPT\nTHE EXECUTIVE OFFICE.", new Vector2(1.5f, 0.5f), 30), "P4 name card");
            Note(Drop(world, Station, "P5_Patient_Board") || Drop(world, Corridor, "P5_Patient_Board"), "P5 board plate removed");

            // Rows 13 to 17: the lifts. The plate over a car hangs in the top of its doorway (the cars have no roof).
            Note(Reword(world, Entrance, "G13b_Palm_Sign", "EXECUTIVE FLOOR.\nPALM ACCESS ONLY.", new Vector2(0.5f, 0.2f), 22), "T1 palm plate");
            Room hall = Find(world, Entrance), e1 = Find(world, Reception), e3 = Find(world, Suite);
            var cars = new (Room room, string name, Vector3 centre, Vector3 d, string words, bool gated)[]
            {
                (hall, "T1", T1Car, Vector3.left, "TOWER 1.\nEXECUTIVE FLOOR.", false),
                (hall, "T2", T2Car, Vector3.left, "TOWER 2.\nEXECUTIVE FLOOR.", true),
                (e1, "T1_Top", new Vector3(T1Top.x, TopY, T1Top.z), Vector3.back, "TOWER 1.\nMAIN ENTRANCE.", false),
                (e3, "T2_Top", new Vector3(T2Top.x, TopY, T2Top.z), Vector3.right, "TOWER 2.\nMAIN ENTRANCE.", true),
            };
            foreach (var car in cars)
            {
                if (car.room == null) continue;
                Vector3 d = car.d.normalized, side = Vector3.Cross(Vector3.up, d);
                float jamb = CarHalf - CarDoor * 0.5f;
                Note(Put(car.room, "[Props]", car.name + "_Sign", car.words, car.centre + d * (CarHalf + 0.09f) + Vector3.up * (CarWall - 0.2f), d, new Vector2(CarDoor - 0.1f, 0.34f), 30), car.name + " over the door");
                if (!car.gated) continue;
                Note(Reword(world, car.room.id, car.name + "_Sign_Shut", "OUT OF SERVICE", new Vector2(1.1f, 0.3f), 36), car.name + " panel");
                // IN SERVICE after the key: a plate on the jamb that the flag shows.
                GameObject story = MenuLoopSetup.EnsureChild(car.room.gameObject, "[Story]");
                GameObject gateObj = MenuLoopSetup.EnsureChild(story, car.name + "_Gate_Open");
                FlagGate gate = MenuLoopSetup.EnsureComponent<FlagGate>(gateObj);
                gate.flag = T2Open;
                gate.showWhenRaised = true;
                gate.waitUnseen = false;
                EditorUtility.SetDirty(gate);
                Note(PutIn(gateObj, car.name + "_Sign_Open", "IN SERVICE", car.centre + d * (CarHalf + 0.08f) + side * (CarDoor * 0.5f + jamb * 0.5f) + Vector3.up * 1.45f, d, new Vector2(jamb - 0.06f, 0.2f), 20), car.name + " IN SERVICE");
            }

            // Rows 19, 21, 22, 25: the tops.
            Note(Reword(world, Reception, "E1_Sign_Offices", "EXECUTIVE OFFICES", new Vector2(1.6f, 0.24f), 34), "E1 door to E5");
            Room e5 = Find(world, Offices), e2 = Find(world, Bridge), e4 = Find(world, ExecRooms), t2b = Find(world, Records);
            if (e5 != null)
            {
                Note(Put(e5, "[Props]", "E5_Sign_Office_A", "OFFICE OF THE\nCHIEF MEDICAL OFFICER", new Vector3(158.0f, TopY + 2.3f, -26f + 0.17f), Vector3.forward, new Vector2(1.7f, 0.4f), 28), "E5 office A");
                Note(Put(e5, "[Props]", "E5_Sign_Office_B", "OFFICE OF THE\nDIRECTOR OF FINANCE", new Vector3(163.2f, TopY + 2.3f, -26f + 0.17f), Vector3.forward, new Vector2(1.7f, 0.4f), 28), "E5 office B");
            }
            if (e2 != null)
            {
                Note(Put(e2, "[Props]", "E2_Sign_South", "TO TOWER 2", new Vector3(154f, TopY + 2.62f, -56f + 0.17f), Vector3.forward, new Vector2(1.3f, 0.26f), 34), "E2 south end");
                Note(Put(e2, "[Props]", "E2_Sign_North", "TO TOWER 1", new Vector3(154f, TopY + 2.62f, -36f - 0.17f), Vector3.back, new Vector2(1.3f, 0.26f), 34), "E2 north end");
            }
            if (e4 != null)
            {
                (float z, string n)[] rooms = { (-58.6f, "1"), (-64f, "2"), (-69.8f, "3") };
                foreach ((float z, string n) in rooms)
                    Note(Brass(MenuLoopSetup.EnsureChild(e4.gameObject, "[Props]"), "E4_Number_" + n, n, new Vector3(166f - 0.17f, TopY + 1.9f, z), Vector3.left, 0.22f), "E4 number " + n);
            }
            // Rows 27 to 29: the fire stair and the records wall.
            if (e3 != null) Note(StairSigns(e3, "E3_Stair", new Vector3(151.5f, TopY, -72f), Vector3.forward, "FIRE STAIR\nDOWN TO RECORDS.\nFLOOR 2B."), "E3 fire stair");
            if (t2b != null) Note(StairSigns(t2b, "T2b_Stair", new Vector3(152.5f, RecordsY, -58f), Vector3.back, "FIRE STAIR\nUP TO THE\nEXECUTIVE FLOOR."), "T2b fire stair");
            Note(Reword(world, Records, "T2b_Sign_Name", "RECORDS. FLOOR 2B.\nAUTHORIZED STAFF ONLY.", new Vector2(2.6f, 0.46f), 36), "T2b wall");
            // Row 30: the open offices.
            Note(Reword(world, OpenOffices, "G25_Sign_Name", "ADMINISTRATION.\nSTAFF ONLY.", new Vector2(1.6f, 0.42f), 36), "G25 door");
            // The T59 plate look (Act1Signs.DressNew, as every patch since round 570): a plate this build made has no face yet. The rows
            // of Act1Signs.Rows, else the plain rule of its room, give the plate. Act1SignTests checks every sign of the level.
            SignWords[] plain = world.GetComponentsInChildren<SignWords>(true).Where(s => s.transform.Find("Face") == null && NeedsFace(s)).ToArray();
            if (plain.Length > 0)
            {
                Act1Signs.DressNew(plain, (whole ? Act1Details.MeshRoot : Act1Details.MeshRoot + "/Ward") + "/SignsWing");
                did.Add($"the T59 plate look on {plain.Length} plates");
            }
            return did.Count == 0 ? "" : $"the sign words of round 788: {string.Join(", ", did)}";
        }

        /// <summary>A sign whose row has a face (a projected slide has none).</summary>
        private static bool NeedsFace(SignWords s)
        {
            Room room = s.GetComponentInParent<Room>(true);
            return Act1Signs.RowFor(s.name, room != null ? room.id : "").Plate != Act1Signs.Plate.Slide;
        }

        /// <summary>The fire stair door: EXIT, lit, over the door, and the stair plate beside it. at: the floor point in the doorway, on the wall line.</summary>
        private static bool StairSigns(Room room, string name, Vector3 at, Vector3 inward, string words)
        {
            Vector3 d = inward.normalized, side = Vector3.Cross(Vector3.up, d);
            GameObject props = MenuLoopSetup.EnsureChild(room.gameObject, "[Props]");
            Transform old = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name + "_Sign");
            if (old != null) props = old.parent.gameObject;
            bool a = PutIn(props, name + "_Sign", words, at + d * 0.18f + side * 1.05f + Vector3.up * 1.6f, d, new Vector2(0.8f, 0.46f), 24);
            bool b = PutIn(props, name + "_Sign_Exit", "EXIT", at + d * 0.18f + Vector3.up * 2.32f, d, new Vector2(0.6f, 0.24f), 40);
            // EXIT is lit: its row in Act1Signs.Rows is a screen plate (green words that glow).
            return a || b;
        }

        /// <summary>A plate that stands gets new words, at its place and turn. False when the plate is missing or the words are right.</summary>
        private static bool Reword(GameObject world, string roomId, string name, string words, Vector2 size, int font)
        {
            Room room = Find(world, roomId);
            if (room == null) return false;
            Transform sign = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name && t.GetComponent<SignWords>() != null);
            if (sign == null) return false;
            if (sign.GetComponent<SignWords>().words == words) return false;
            RoomKit.Sign(sign.parent.gameObject, name, words, sign.position, -sign.forward, size, font);
            return true;
        }

        /// <summary>A plate in a part of a room, by its world place. False when it stands there with these words.</summary>
        private static bool Put(Room room, string part, string name, string words, Vector3 at, Vector3 facing, Vector2 size, int font)
        {
            Transform old = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name && t.GetComponent<SignWords>() != null);
            GameObject parent = old != null ? old.parent.gameObject : MenuLoopSetup.EnsureChild(room.gameObject, part);
            return PutIn(parent, name, words, at, facing, size, font);
        }

        private static bool PutIn(GameObject parent, string name, string words, Vector3 at, Vector3 facing, Vector2 size, int font)
        {
            Transform old = parent.transform.Find(name);
            SignWords info = old != null ? old.GetComponent<SignWords>() : null;
            if (info != null && info.words == words && (old.position - at).sqrMagnitude < 0.0001f) return false;
            RoomKit.Sign(parent, name, words, at, facing, size, font);
            return true;
        }

        private static bool Drop(GameObject world, string roomId, string name)
        {
            Room room = Find(world, roomId);
            Transform sign = room != null ? room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name && t.GetComponent<SignWords>() != null) : null;
            if (sign == null) return false;
            Object.DestroyImmediate(sign.gameObject);
            return true;
        }

        /// <summary>A note by hand on paper: dark words on a pale sheet, a little askew.</summary>
        private static bool Paper(GameObject parent, string name, string words, Vector3 at, Vector3 facing, Vector2 size, int font, float tilt)
        {
            Transform old = parent.transform.Find(name);
            SignWords was = old != null ? old.GetComponent<SignWords>() : null;
            if (was != null && was.words == words) return false;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject sign = Sheet(parent, name, at, facing, size, ItemAssets.UnlitMaterial("wing_hand_note", new Color(0.86f, 0.83f, 0.7f)), tilt);
            SignText.Make(sign, "Words", words, size * 0.88f, SignText.Face.Arimo, new Color(0.1f, 0.12f, 0.3f), false, true, font / 400f);
            SignWords info = sign.AddComponent<SignWords>();
            info.words = words;
            info.codeFontSize = font;
            info.plate = "paper";
            return true;
        }

        /// <summary>A brass number, as the keys of the safe: a square plate with a dark digit.</summary>
        private static bool Brass(GameObject parent, string name, string digit, Vector3 at, Vector3 facing, float size)
        {
            Transform old = parent.transform.Find(name);
            SignWords was = old != null ? old.GetComponent<SignWords>() : null;
            if (was != null && was.words == digit) return false;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject sign = Sheet(parent, name, at, facing, new Vector2(size, size), ItemAssets.UnlitMaterial("wing_brass_number", new Color(0.72f, 0.56f, 0.22f)), 0f);
            SignText.Make(sign, "Words", digit, new Vector2(size, size) * 0.8f, SignText.Face.RobotoCondensed, new Color(0.12f, 0.09f, 0.04f), false, false, size * 0.8f);
            SignWords info = sign.AddComponent<SignWords>();
            info.words = digit;
            info.plate = "brass";
            return true;
        }

        /// <summary>The body of a plate, as RoomKit.Sign makes it, in a material of its own.</summary>
        private static GameObject Sheet(GameObject parent, string name, Vector3 at, Vector3 facing, Vector2 size, Material material, float tilt)
        {
            var sign = new GameObject(name);
            sign.transform.SetParent(parent.transform, false);
            sign.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-facing.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, tilt));
            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Plate";
            Object.DestroyImmediate(plate.GetComponent<Collider>());
            plate.transform.SetParent(sign.transform, false);
            plate.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            plate.transform.localScale = new Vector3(size.x, size.y, 0.02f);
            plate.GetComponent<Renderer>().sharedMaterial = material;
            return sign;
        }
    }
}
#endif
