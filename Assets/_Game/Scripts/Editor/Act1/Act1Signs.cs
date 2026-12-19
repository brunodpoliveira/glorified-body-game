#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rooms;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The T59 sign look in Act 1 (rounds 344, 346, 348; production/tests/T59_sign_look/BRIEF.md): every sign of the level gets the plate of
    /// its group and setting, or the texture of its own, at the end of the build (after the camera passes: it measures each sign from the
    /// camera that shows it best).
    /// - A group plate (ward enamel, public brass, back-of-house safety plate, Hold vinyl, CODA aluminium, the UPS LCD) goes on the face of
    ///   the T54 plate model (sign_2x1 or sign_3x1, BRIEF §2.4: its face maps 0 to 1). The face is a 9-slice quad: the corners and screws
    ///   keep their shape at any length (compose.py does the same to the textures). The words are TextMeshPro, lit (SignText).
    /// - A printed notice is a laminated page on the wall (paper plate). A screen (the CRT, the projected slide) glows.
    /// - A sign with a texture of its own (BRIEF §4) has no text component: the words are in the picture, and on SignWords.
    /// - The H5 floor sign is a flat decal 2 mm over the floor (BRIEF §2.5): the raised slab and the yellow box Gap_Warning go.
    /// - The rule (BRIEF §2.3): a capital letter is at least 14 px tall on the 1080p frame of the camera that shows the sign. A code-text
    ///   sign under it grows (at most 1.5 times) when it is free on a wall; a label on a device keeps its size and is reported.
    /// The report: act1_signs.tsv (ward_act1_signs.tsv for the ward slice) in the run folder.
    /// </summary>
    public static class Act1Signs
    {
        public enum Plate { Ward, Brass, Safety, Hold, Paper, Coda, Crt, Lcd, Slide, Own }
        public enum Surface { Enamel, Brass, Steel, Vinyl, Safety, Paper, Stone, Coda, Crt, Lcd }

        public const string TextureFolder = SignText.Folder + "/Textures";
        public const string MaterialFolder = SignText.Folder + "/Materials";
        public const float MinCapPixels = 14f, MaxGrow = 1.5f, FrameHeight = 1080f, Aspect = 16f / 9f;
        /// <summary>The import marker of the sign textures (BRIEF §2.7: sRGB, mipmaps, BC7, the size of §5).</summary>
        private const string ImportMark = "t59_sign_v1";

        /// <summary>One sign of the inventory (production/tests/T59_sign_look/inventory.tsv) and how it is drawn.</summary>
        public sealed class Row
        {
            public string Name, Room, Group, Texture = "";
            public Plate Plate;
            public Surface Surface;
            /// <summary>The size of the sign (m); zero: the size the room code gave.</summary>
            public Vector2 Size;
            /// <summary>On a device or a thing (a console, a UPS, a plinth, a car): its size stays, under the rule it is only reported.</summary>
            public bool Fixed;
            /// <summary>A thin decal on its wall (the crayon, a note): no backing plate, alpha cut out.</summary>
            public bool Decal;
            /// <summary>The distance of the face from the sign's point, into the wall (m); NaN: by the plate.</summary>
            public float FaceZ = float.NaN;
        }

        private static Row Code(string name, string room, string group, Plate plate, bool fix = false) =>
            new Row { Name = name, Room = room, Group = group, Plate = plate, Surface = SurfaceOf(plate), Fixed = fix };

        private static Row Own(string name, string room, string group, string texture, Surface surface, float w = 0f, float h = 0f, bool decal = false, bool fix = false) =>
            new Row { Name = name, Room = room, Group = group, Plate = Plate.Own, Texture = texture, Surface = surface, Size = new Vector2(w, h), Decal = decal, Fixed = fix };

        /// <summary>
        /// The inventory rows that do not follow the plain rule of their room (ByRoom). The sizes of BRIEF §4 are CANON (round 348); an own
        /// texture whose inventory size has another shape keeps the inventory width and takes the height of the texture (no stretch).
        /// </summary>
        public static readonly Row[] Rows =
        {
            // HOLD
            new Row { Name = "Sign_Frame_Plate", Room = "H1", Group = "HOLD", Plate = Plate.Own, Texture = "H1_frame_plate", Surface = Surface.Steel, Fixed = true, Decal = true, FaceZ = 0.003f },
            Own("Sign_Booth_Door", "H4", "HOLD", "H4_booth_door", Surface.Vinyl, 1.0f, 0.424f),
            Own("Sign_Gap", "H5", "HOLD", "H5_floor_decal", Surface.Vinyl, 2.0f, 0.86f, decal: true, fix: true),
            Code("Sign_Card_Door", "H5", "HOLD", Plate.Hold),
            Code("Sign_Sealed", "H5", "HOLD", Plate.Hold, fix: true), // T59 phase 4, fault 1: its own size (it grew under the tube warning)
            Own("Sign_Tube_Warning", "H5", "HOLD", "H5_tube_warning", Surface.Vinyl, 1.0f, 0.424f),
            Code("Sign_Tube_Control", null, "HOLD", Plate.Hold),
            Code("Sign_Extend", null, "HOLD", Plate.Hold, fix: true),
            // WAY: by the room (ByRoom); the directory is brass on the public floor.
            // NOTICE
            Own("Sign_Induction", "W8", "NOTICE", "W8_induction", Surface.Enamel, 2.4f, 0.9f),
            Code("Sign_Wash", null, "NOTICE", Plate.Paper),
            Own("Sign_Handbook", null, "NOTICE", "G10_handbook", Surface.Paper, 0.9f, 0.66f, decal: true),
            Code("Sign_Menu", null, "NOTICE", Plate.Paper),
            Code("Sign_Lockdown", null, "NOTICE", Plate.Safety), // PROPOSED: an emergency sign over the shutters is a rigid safety plate, not a page
            Own("Sign_Halon_Danger", null, "NOTICE", "G17b_halon_danger", Surface.Safety, 1.9f, 0.5f),
            Code("Sign_Lodge_Closed", null, "NOTICE", Plate.Paper),
            Code("Sign_Service_Exit", null, "NOTICE", Plate.Safety),
            Code("Sign_Service_Exit_Back", null, "NOTICE", Plate.Safety),
            Code("Sign_Servery_*", null, "NOTICE", Plate.Safety, fix: true),
            // BRAND
            Own("Sign_Pain", "W2", "BRAND", "W2_letter", Surface.Enamel, 2.6f, 0.5f),
            Code("Sign_Hard_Days", null, "BRAND", Plate.Ward),
            Own("Sign_Mission", null, "BRAND", "G2_mission", Surface.Stone, 6.0f, 1.172f),
            Own("Sign_Plaque", null, "BRAND", "G3_plaque", Surface.Brass, 2.2f, 0.35f),
            Code("Sign_Verse", null, "BRAND", Plate.Brass),
            Code("Sign_Modesty", null, "BRAND", Plate.Brass, fix: true),
            Code("Sign_Base_*", null, "BRAND", Plate.Brass, fix: true),
            Code("Sign_Dining_Hall", null, "BRAND", Plate.Brass),
            Code("Sign_Winter_Menu", null, "BRAND", Plate.Brass, fix: true),
            Own("Sign_Lodge", null, "BRAND", "G18_lodge", Surface.Brass, 2.0f, 0.6f),
            // HAND
            Own("Sign_Code", "W14", "HAND", "W14_code_crayon", Surface.Paper, 1.1f, 0.25f, decal: true), // round 728: removed later in the build (Act1W14Drawings)
            Own("IT_Note", null, "HAND", "G8_it_note", Surface.Paper, 0.4f, 0.278f, decal: true, fix: true),
            Own("Sign_Banner", null, "HAND", "G10_banner", Surface.Paper, 2.2f, 0.934f, decal: true),
            Own("Sign_Leftovers", null, "HAND", "G10_pizza_notes", Surface.Paper, 0.7f, 0.289f, decal: true, fix: true),
            Own("Sign_Halon_Hand", null, "HAND", "G17b_halon_note", Surface.Paper, 0.45f, 0.388f, decal: true),
            Own("Sign_Riser_Note", null, "HAND", "G16_riser_note", Surface.Paper, 0.45f, 0.6f, decal: true),
            // BACK
            Code("Sign_Temperature", null, "BACK", Plate.Safety),
            Code("Sign_Sector_C", null, "BACK", Plate.Safety, fix: true), // T59 phase 4, fault 4: the construction door of sector C (G5 took brass from the room rule); its size fits the 2 m recess (the red pass)
            Code("Sign_Vent_Valve", null, "BACK", Plate.Safety, fix: true),
            Code("Sign_Fuse_Lock", null, "BACK", Plate.Safety, fix: true), // T59 phase 4, fault 3: its own size (it grew 1.5 times over the door frame)
            Code("Sign_Fuse_Box", null, "BACK", Plate.Safety, fix: true),
            Code("Sign_Breaker", null, "BACK", Plate.Safety, fix: true),
            Code("Sign_Breaker_DB_G18", "G18", "BACK", Plate.Safety, fix: true), // round 570: the label of the breaker of the fire shutters, on its board
            Code("Sign_Shutter_Panel", "G18", "BACK", Plate.Safety, fix: true),  // round 570: the printed label of the dead shutter panel by the bar
            Own("Sign_Riser", null, "BACK", "G16_riser", Surface.Safety, 3.4f, 0.8f),
            Code("Sign_Lockout", null, "BACK", Plate.Safety, fix: true),
            Code("Sign_Halon_Abort", null, "BACK", Plate.Safety, fix: true),
            Code("Label_Rack_*", null, "BACK", Plate.Paper, fix: true), // tape on a rack
            Code("Label_L6", null, "BACK", Plate.Safety, fix: true),    // on the plate of its stand
            // SCREEN
            Code("Sign_Azoth_Nominal", null, "SCREEN", Plate.Crt, fix: true),
            Code("Screen_Slide", null, "SCREEN", Plate.Slide, fix: true),
            Code("Halon_Display", null, "SCREEN", Plate.Lcd, fix: true),
            Code("Hub_Display_*", null, "SCREEN", Plate.Lcd, fix: true),
            Code("UPS_Label_*", null, "SCREEN", Plate.Lcd, fix: true),
            // THE WING AND THE TOWERS (round 778, the words of round 788). PROPOSED plates until the art pass.
            Code("P4_Sign_Private", "P4", "NOTICE", Plate.Paper),            // a card on the door
            Code("W17_Note_Stacks", "W17", "NOTICE", Plate.Paper, fix: true), // a note by hand beside the plate
            Code("E3_Stair_Sign_Exit", "E3", "SCREEN", Plate.Crt, fix: true), // EXIT, lit
            Code("T2b_Stair_Sign_Exit", "T2b", "SCREEN", Plate.Crt, fix: true),
            // CODA: by the room; the licence plate is on the car.
            Code("Sign_Plate", "X1", "CODA", Plate.Coda, fix: true),
        };

        /// <summary>The back of house and sector C (BRIEF §3: "BACK, and WAY in the back of house").</summary>
        public static readonly HashSet<string> BackOfHouse = new HashSet<string> { "G9", "G9b", "G14", "G16", "G17", "G17b", "G19", "U1", "B1", "B2" };

        public static Surface SurfaceOf(Plate p) => p switch
        {
            Plate.Ward => Surface.Enamel, Plate.Brass => Surface.Brass, Plate.Safety => Surface.Safety, Plate.Hold => Surface.Vinyl,
            Plate.Paper => Surface.Paper, Plate.Coda => Surface.Coda, Plate.Crt => Surface.Crt, Plate.Lcd => Surface.Lcd, _ => Surface.Paper,
        };

        /// <summary>The plain rule: the setting of the room decides the plate (round 346, answer 2B).</summary>
        public static Row ByRoom(string name, string room)
        {
            room ??= "";
            Plate p = room.StartsWith("H") ? Plate.Hold
                : room.StartsWith("W") ? Plate.Ward
                : room.StartsWith("R") || room == "X1" ? Plate.Coda
                : BackOfHouse.Contains(room) ? Plate.Safety
                : room.StartsWith("G") || room.StartsWith("E") ? Plate.Brass : Plate.Ward; // E: the executive floor of the towers (round 778)
            string group = p == Plate.Hold ? "HOLD" : p == Plate.Coda ? "CODA" : "WAY";
            return Code(name, room, group, p);
        }

        public static Row RowFor(string name, string room)
        {
            foreach (Row r in Rows)
            {
                if (r.Room != null && r.Room != room) continue;
                bool match = r.Name.EndsWith("*") ? name.StartsWith(r.Name.TrimEnd('*')) : name == r.Name;
                if (match) return r;
            }
            return ByRoom(name, room);
        }

        /// <summary>The texture of a plate for a sign of this shape (2:1 or 3:1 as the T54 model: 3:1 from a ratio of 2.4).</summary>
        public static string PlateTexture(Plate p, Vector2 size)
        {
            string shape = size.x / Mathf.Max(0.01f, size.y) >= 2.4f ? "3x1" : "2x1";
            return p switch
            {
                Plate.Ward => "plate_ward_enamel_" + shape,
                Plate.Brass => "plate_public_brass_" + shape,
                Plate.Safety => "plate_back_safety_" + shape,
                Plate.Hold => "plate_hold_" + shape,
                Plate.Coda => "plate_coda_" + shape,
                Plate.Paper => "plate_notice_paper",
                Plate.Crt => "plate_screen_crt",
                Plate.Lcd => "plate_screen_lcd",
                _ => "",
            };
        }

        public static string TextureName(string key) => string.IsNullOrEmpty(key) ? "" : $"T_Shared_sign_{key}_BaseColor";
        public static string TexturePath(string key) => $"{TextureFolder}/{TextureName(key)}.png";

        /// <summary>The ink of the code text on each plate (BRIEF §3).</summary>
        public static Color Ink(Plate p) => p switch
        {
            Plate.Ward => new Color32(40, 44, 52, 255),
            Plate.Brass => new Color32(26, 22, 16, 255),
            Plate.Safety => new Color32(38, 38, 40, 255),
            Plate.Hold => new Color32(18, 18, 18, 255),
            Plate.Paper => new Color32(20, 20, 20, 255),
            Plate.Coda => new Color32(22, 70, 40, 255),
            Plate.Crt => new Color32(120, 255, 150, 255),
            Plate.Lcd => new Color32(20, 40, 30, 255),
            Plate.Slide => new Color32(235, 235, 235, 255),
            _ => Color.black,
        };

        /// <summary>Arimo for printed sentences (a notice; a back-of-house sign with lower case or more than six words), else Roboto Condensed.</summary>
        public static SignText.Face FaceOf(Plate p, string words)
        {
            if (p == Plate.Paper) return SignText.Face.Arimo;
            if (p == Plate.Safety && (words.Any(char.IsLower) || words.Split(new[] { ' ', '\n' }, System.StringSplitOptions.RemoveEmptyEntries).Length > 6))
                return SignText.Face.Arimo;
            return SignText.Face.RobotoCondensed;
        }

        public static bool Glows(Plate p) => p == Plate.Crt || p == Plate.Slide;

        // ── The build ───────────────────────────────────────────────

        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private static string meshFolder;

        /// <summary>Every sign of the scene's world: its plate, its words, the 14 px check, the report. Call it last, after the cameras.</summary>
        public static void Finish(GameObject world, string reportTag)
        {
            EnsureTextures();
            meshes.Clear();
            meshFolder = Act1Details.MeshFolder + "/Signs";
            AssetDatabase.DeleteAsset(meshFolder);
            Directory.CreateDirectory(meshFolder);
            AssetDatabase.Refresh();
            Physics.SyncTransforms();
            int solid = 1 << LayerMask.NameToLayer("Default");
            FixedCamera[] cams = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            // The riser's note by hand is a decal of its own beside the printed sign (BRIEF §4, row 14; 0.45 x 0.6 m, CANON round 348).
            foreach (SignWords riser in world.GetComponentsInChildren<SignWords>(true).Where(s => s.name == "Sign_Riser").ToList()) RiserNote(riser);
            var report = new StringBuilder("sign\troom\tgroup\tplate\ttexture\tfont\tsize_m\tcap_m\tbest_camera\tcap_px\tgrown\tstatus\twords\n");
            int n = 0, small = 0, grownCount = 0, unseen = 0;
            foreach (SignWords info in world.GetComponentsInChildren<SignWords>(true).OrderBy(s => Path(s.transform), System.StringComparer.Ordinal).ToList())
            {
                Room room = info.GetComponentInParent<Room>(true);
                string id = room != null ? room.id : "";
                Row row = RowFor(info.name, id);
                Vector2 size = row.Size != Vector2.zero ? row.Size : PlateSize(info.transform);
                if (row.Name == "Sign_Gap") Floor(info, room);
                Dress(info, row, size);
                (float px, string cam) = Best(info, cams, solid);
                float grow = 1f;
                if (row.Plate != Plate.Own && !row.Fixed && px > 0f && px < MinCapPixels)
                {
                    grow = Mathf.Min(MaxGrow, MinCapPixels / px * 1.02f);
                    Dress(info, row, size * grow);
                    (px, cam) = Best(info, cams, solid);
                    grownCount++;
                }
                info.capPixels = px;
                info.bestCamera = cam;
                EditorUtility.SetDirty(info);
                TextMeshPro tmp = Words(info);
                string status = row.Plate == Plate.Own ? (cam == "" ? "own texture, no camera" : "own texture")
                    : cam == "" ? "no camera" : px >= MinCapPixels - 0.05f ? "ok" : row.Fixed ? "small (fixed: on a thing)" : "small (grown to the limit)";
                if (status.StartsWith("small")) small++;
                if (cam == "") unseen++;
                report.Append(string.Join("\t", info.name, id, info.group, info.plate, info.texture, tmp != null ? tmp.font.name : "-",
                    F(size.x * grow) + " x " + F(size.y * grow), tmp != null ? F(SignText.CapHeight(tmp), "0.000") : "-", cam, F(px, "0.0"), F(grow, "0.00"), status,
                    info.words.Replace("\n", " / ").Replace("\t", " "))).Append('\n');
                n++;
            }
            foreach (TMP_FontAsset fa in new[] { SignText.Font(SignText.Face.RobotoCondensed), SignText.Font(SignText.Face.Arimo) }) if (fa != null) EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            string file = System.IO.Path.Combine(Act1Audit.RunDir(), reportTag + "act1_signs.tsv");
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            File.WriteAllText(file, report.ToString());
            Debug.Log($"[Act1Signs] {n} signs dressed; {grownCount} grown for the 14 px rule; {small} still under {MinCapPixels} px; {unseen} seen by no camera; report {file}");
        }

        private static string F(float v, string fmt = "0.00") => v.ToString(fmt, CultureInfo.InvariantCulture);

        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

        /// <summary>The size of the sign as the room code made it: its greybox plate.</summary>
        private static Vector2 PlateSize(Transform sign)
        {
            Transform plate = sign.Find("Plate") ?? sign.Find("Label");
            return plate != null ? new Vector2(plate.localScale.x, plate.localScale.y) : new Vector2(1f, 0.3f);
        }

        public static TextMeshPro Words(SignWords info)
        {
            Transform w = info.transform.Find("Words");
            return w != null ? w.GetComponent<TextMeshPro>() : null;
        }

        /// <summary>The H5 floor sign lies 2 mm over the floor (BRIEF §2.5); the yellow box under it goes (the decal has its own hazard border).</summary>
        private static void Floor(SignWords info, Room room)
        {
            Transform props = info.transform.parent;
            Transform box = props != null ? props.Find("Gap_Warning") : null;
            if (box != null) Object.DestroyImmediate(box.gameObject);
            float y = room != null ? room.BaseY : 0f;
            Vector3 p = info.transform.position;
            // Its far edge 0.1 m from the edge of the gap (the decal is 0.86 m deep, the slab was 0.62): its centre moves 0.12 m into the airlock.
            Vector3 back = -info.transform.up; back.y = 0f;
            info.transform.position = new Vector3(p.x, y + 0.002f, p.z) + back.normalized * 0.12f;
        }

        /// <summary>The note by hand beside the riser sign; the printed sign keeps only the printed words.</summary>
        private static void RiserNote(SignWords riser)
        {
            string words = riser.words;
            int hand = words.IndexOf("By hand:", System.StringComparison.Ordinal);
            string printed = hand > 0 ? words.Substring(0, hand).Trim() : words, note = hand > 0 ? words.Substring(hand).Trim() : "";
            riser.words = printed;
            Transform parent = riser.transform.parent;
            Transform old = parent.Find("Sign_Riser_Note");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Vector2 size = PlateSize(riser.transform);
            // T59 phase 4, fault 2: on the LEFT of the printed sign (on its right it covered the breaker label and the panel).
            Vector3 at = riser.transform.position - riser.transform.right * (Mathf.Max(size.x, 3.4f) * 0.5f + 0.08f + 0.225f);
            GameObject obj = RoomKit.Sign(parent.gameObject, "Sign_Riser_Note", note, at, -riser.transform.forward, new Vector2(0.45f, 0.6f), 20);
            obj.isStatic = riser.gameObject.isStatic;
        }

        /// <summary>
        /// The places of the T59 phase 4 fixes in the saved scenes, as the builder now makes them (Act1Details.SealedBack,
        /// Act1Trap.FuseSignOff), for scenes built before those numbers. A move only: the size and the dress stay.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Signs.PlaceFixes
        /// </summary>
        public static void PlaceFixes()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var lines = new List<string>();
                foreach (Room room in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (room.id == "H5")
                    {
                        Transform sealedSign = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Sign_Sealed");
                        if (sealedSign != null)
                        {
                            float z = room.transform.position.z + room.rect.w - GlorifiedBody.Editor.Demo.DemoRoom.Wall * 0.5f - Act1Details.SealedBack;
                            lines.Add($"Sign_Sealed z {sealedSign.position.z:0.00} to {z:0.00}");
                            sealedSign.position = new Vector3(sealedSign.position.x, sealedSign.position.y, z);
                        }
                    }
                    if (room.id == "G3")
                    {
                        Transform fuse = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Sign_Fuse_Lock");
                        Transform door = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Door_G2");
                        if (fuse != null && door != null)
                        {
                            float z = door.position.z + Act1Trap.FuseSignOff;
                            lines.Add($"Sign_Fuse_Lock z {fuse.position.z:0.00} to {z:0.00}");
                            fuse.position = new Vector3(fuse.position.x, fuse.position.y, z);
                        }
                    }
                }
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"[Act1Signs] {path}: {string.Join("; ", lines)}");
            }
        }

        /// <summary>
        /// New signs on a saved scene (a patch, round 570): each gets the plate of its row, its face meshes in their own folder (the build's
        /// Signs folder belongs to Finish, which deletes it).
        /// </summary>
        public static void DressNew(IEnumerable<SignWords> signs, string folder)
        {
            EnsureTextures();
            string keep = meshFolder;
            meshFolder = folder;
            meshes.Clear();
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            try
            {
                foreach (SignWords info in signs)
                {
                    Room room = info.GetComponentInParent<Room>(true);
                    Row row = RowFor(info.name, room != null ? room.id : "");
                    Dress(info, row, row.Size != Vector2.zero ? row.Size : PlateSize(info.transform));
                    EditorUtility.SetDirty(info);
                }
            }
            finally
            {
                meshFolder = keep;
                meshes.Clear();
            }
        }

        // ── One sign ────────────────────────────────────────────────

        /// <summary>The plate, the face and the words of one sign at this size (again from the start each time).</summary>
        public static void Dress(SignWords info, Row row, Vector2 size)
        {
            Transform sign = info.transform;
            Transform face = sign.Find("Face");
            if (face != null) Object.DestroyImmediate(face.gameObject);
            foreach (string w in new[] { "Warning_Triangle", "Warning_Mark" })
            {
                Transform old = sign.Find(w);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            Transform plate = sign.Find("Plate") ?? sign.Find("Label");
            Transform model = sign.Find("Sign_Plate_Model");
            bool t54 = row.Plate == Plate.Ward || row.Plate == Plate.Brass || row.Plate == Plate.Safety || row.Plate == Plate.Hold || row.Plate == Plate.Coda || row.Plate == Plate.Lcd;
            if (!t54 && model != null) { Object.DestroyImmediate(model.gameObject); model = null; }
            string key = row.Plate == Plate.Own ? row.Texture : PlateTexture(row.Plate, size);
            info.group = row.Group;
            info.plate = row.Plate.ToString().ToLowerInvariant();
            info.texture = TextureName(key);
            Material mat = row.Plate == Plate.Slide ? SlideMaterial() : PlateMaterial(key, row.Surface);

            // The backing: the greybox plate, at the size, in the plate's material (its edges show), or hidden.
            if (plate != null)
            {
                plate.localScale = new Vector3(size.x, size.y, plate.localScale.z);
                Renderer pr = plate.GetComponent<Renderer>();
                bool backing = row.Plate == Plate.Slide || (row.Plate == Plate.Own && !row.Decal && float.IsNaN(row.FaceZ));
                if (backing)
                {
                    float depth = row.Plate == Plate.Slide ? plate.localScale.z : 0.012f;
                    plate.localScale = new Vector3(size.x, size.y, depth);
                    plate.localPosition = new Vector3(0f, 0f, 0.02f - depth * 0.5f);
                    pr.sharedMaterial = mat;
                }
                pr.enabled = backing;
            }

            // The face: where it stands and how large it is.
            Vector2 faceSize = size;
            Vector2 faceCentre = Vector2.zero;
            float faceZ;
            if (t54)
            {
                if (model == null) model = Act1Unique.PlateModel(sign, size);
                else Act1Unique.FitPlate(sign, model.gameObject, size);
                Bounds fb = model != null ? FaceBounds(sign, model) : new Bounds(Vector3.zero, new Vector3(size.x, size.y, 0f));
                faceSize = new Vector2(fb.size.x, fb.size.y);
                faceCentre = new Vector2(fb.center.x, fb.center.y);
                faceZ = model != null ? fb.min.z - 0.0008f : -0.001f;
            }
            else if (!float.IsNaN(row.FaceZ)) faceZ = row.FaceZ;
            else if (row.Name == "Sign_Gap") faceZ = 0f;                 // the sign's point is 2 mm over the floor
            else if (row.Plate == Plate.Crt) faceZ = 0.011f;              // the sign's point is 12 mm off the CRT glass
            else if (row.Plate == Plate.Slide) faceZ = -0.0008f;          // on the front of the slide's plate
            else if (row.Decal) faceZ = 0.0175f;                          // on its wall (the wall is 0.02 m behind the point)
            else if (row.Plate == Plate.Paper) faceZ = 0.012f;            // a laminated page
            else faceZ = 0.02f - 0.012f - 0.0008f;                        // on the front of the backing

            if (row.Plate != Plate.Slide)
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(key));
                var faceObj = new GameObject("Face");
                faceObj.transform.SetParent(sign, false);
                faceObj.transform.localPosition = new Vector3(faceCentre.x, faceCentre.y, faceZ);
                faceObj.transform.localRotation = Quaternion.identity;
                faceObj.isStatic = sign.gameObject.isStatic;
                faceObj.AddComponent<MeshFilter>().sharedMesh = FaceMesh(key, tex, row.Plate, faceSize);
                MeshRenderer mr = faceObj.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;
                mr.renderingLayerMask = plate != null ? plate.GetComponent<Renderer>().renderingLayerMask : mr.renderingLayerMask;
                faceObj.layer = sign.gameObject.layer;
            }

            // The words: none on an own texture (they are in the picture); else the TMP restyled, sized and placed on the face.
            foreach (string w in new[] { "Words", "Words_Small" })
            {
                Transform t = sign.Find(w);
                if (t != null && (row.Plate == Plate.Own || w == "Words_Small")) Object.DestroyImmediate(t.gameObject);
            }
            if (row.Plate == Plate.Own) return;
            TextMeshPro tmp = Words(info);
            if (tmp == null) tmp = SignText.Make(sign.gameObject, "Words", info.words, faceSize * 0.8f, SignText.Face.RobotoCondensed, Color.white, false, false, 0.1f);
            tmp.text = info.words;
            (Vector2 box, Vector2 centre) = TextBox(row.Plate, faceSize, key);
            if (row.Plate == Plate.Hold && HoldWarnings.Contains(row.Name))
            {
                // The black warning triangle on the left (BRIEF §3), a pale mark in it; the words take the rest of the box.
                float side = Mathf.Min(box.y * 0.95f, faceSize.y * 0.7f), gap = side * 0.3f;
                Vector3 at = new Vector3(faceCentre.x + centre.x - box.x * 0.5f + side * 0.5f, faceCentre.y + centre.y, faceZ - 0.001f);
                var tri = new GameObject("Warning_Triangle");
                tri.transform.SetParent(sign, false);
                tri.transform.localPosition = at;
                tri.transform.localRotation = Quaternion.identity;
                tri.transform.localScale = Vector3.one * side;
                tri.layer = sign.gameObject.layer;
                tri.AddComponent<MeshFilter>().sharedMesh = TriangleMesh();
                MeshRenderer tr = tri.AddComponent<MeshRenderer>();
                tr.sharedMaterial = Act1Art.LitColour("sign_warning_black", new Color(0.04f, 0.04f, 0.04f), 0.2f);
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                TextMeshPro mark = SignText.Make(sign.gameObject, "Warning_Mark", "!", new Vector2(side * 0.6f, side * 0.7f), SignText.Face.RobotoCondensed, new Color(0.93f, 0.95f, 0.97f), false, false, 0.1f);
                mark.transform.localPosition = new Vector3(at.x, at.y - side * 0.1f, faceZ - 0.002f);
                mark.transform.localRotation = Quaternion.identity;
                mark.gameObject.isStatic = false;
                SignText.Fit(mark, side * 0.55f);
                box.x -= side + gap;
                centre.x += (side + gap) * 0.5f;
            }
            SignText.Style(tmp, FaceOf(row.Plate, info.words), Ink(row.Plate), Glows(row.Plate), row.Plate == Plate.Hold);
            tmp.rectTransform.sizeDelta = box;
            tmp.transform.localPosition = new Vector3(faceCentre.x + centre.x, faceCentre.y + centre.y, faceZ - 0.0015f);
            tmp.transform.localRotation = Quaternion.identity;
            tmp.gameObject.isStatic = false;
            SignText.Fit(tmp, box.y * 0.72f);
        }

        /// <summary>A unit triangle that points up (side 1, its centre at the origin), drawn from both sides; saved with the sign meshes.</summary>
        private static Mesh TriangleMesh()
        {
            if (meshes.TryGetValue("warning_triangle", out Mesh m) && m != null) return m;
            float h = Mathf.Sqrt(3f) * 0.5f;
            m = new Mesh { name = "SM_sign_warning_triangle" };
            m.vertices = new[] { new Vector3(-0.5f, -h / 3f, 0f), new Vector3(0f, h * 2f / 3f, 0f), new Vector3(0.5f, -h / 3f, 0f) };
            m.triangles = new[] { 1, 2, 0, 1, 0, 2 };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back };
            m.RecalculateBounds();
            if (!string.IsNullOrEmpty(meshFolder))
            {
                Directory.CreateDirectory(meshFolder);
                AssetDatabase.CreateAsset(m, $"{meshFolder}/SM_sign_warning_triangle.asset");
            }
            meshes["warning_triangle"] = m;
            return m;
        }

        /// <summary>The face of the T54 model (its "sign_face" sub-mesh) in the sign's space.</summary>
        private static Bounds FaceBounds(Transform sign, Transform model)
        {
            bool first = true;
            var b = new Bounds();
            foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Material[] ms = r.sharedMaterials;
                Vector3[] v = mf.sharedMesh.vertices;
                for (int i = 0; i < ms.Length && i < mf.sharedMesh.subMeshCount; i++)
                {
                    if (ms[i] == null || !ms[i].name.ToLowerInvariant().Contains("face")) continue;
                    foreach (int k in mf.sharedMesh.GetIndices(i))
                    {
                        Vector3 p = sign.InverseTransformPoint(mf.transform.TransformPoint(v[k]));
                        if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
                    }
                }
            }
            if (first) Debug.LogWarning($"[Act1Signs] {sign.name}: the T54 model has no face sub-mesh");
            return b;
        }

        /// <summary>
        /// The text box on the face (size, centre): inside the drawn border of each plate (the 9-slice border, in metres), the CODA
        /// stripe at the foot, the LCD's bezel, the CRT's curve, the lower part of the slide (the gear is over it).
        /// </summary>
        private static (Vector2, Vector2) TextBox(Plate p, Vector2 face, string key)
        {
            var (tw, th, bxPx, byPx, _) = Slices(key, p);
            float s = Mathf.Min(face.x / tw, face.y / th);
            float bx = Mathf.Min(bxPx * s, face.x * 0.45f), by = Mathf.Min(byPx * s, face.y * 0.45f);
            switch (p)
            {
                case Plate.Hold: return (new Vector2(face.x - 2.2f * bx, face.y - 2f * by), Vector2.zero);
                case Plate.Brass: return (new Vector2(face.x - 2f * bx, face.y - 1.6f * by), Vector2.zero);
                case Plate.Paper: return (new Vector2(face.x - 1.4f * bx, face.y - 1.4f * by), Vector2.zero);
                case Plate.Lcd: return (new Vector2(face.x - 2.2f * bx, face.y - 2.4f * by), Vector2.zero);
                case Plate.Crt: return (face * 0.8f, Vector2.zero);
                case Plate.Coda: return (new Vector2(face.x - 1.4f * bx, face.y * 0.66f), new Vector2(0f, face.y * 0.1f));
                case Plate.Slide: return (new Vector2(face.x * 0.9f, face.y * 0.36f), new Vector2(0f, -face.y * 0.27f));
                default: return (new Vector2(face.x - 1.8f * bx, face.y - 1.5f * by), Vector2.zero); // ward, safety
            }
        }

        /// <summary>The texture size and the 9-slice border (px) of a plate; the Hold vinyl repeats its middle (the stripes stay true).</summary>
        private static (int, int, float, float, bool) Slices(string key, Plate p)
        {
            int tw = 1024, th = key.EndsWith("3x1") ? 341 : 512;
            switch (p)
            {
                case Plate.Paper: return (1024, 750, 150f, 150f, false);
                case Plate.Lcd: return (512, 128, 72f, 32f, false);
                case Plate.Crt: return (512, 384, 0f, 0f, false);
                case Plate.Own: return (1024, 512, 0f, 0f, false);
                case Plate.Hold: return (tw, th, th * 0.2f, th * 0.2f, true);
                default: return (tw, th, th * 0.2f, th * 0.2f, false);
            }
        }

        /// <summary>The face quad (a 9-slice for a plate: the corners keep their shape), shared between signs of one shape, saved under the scene's mesh folder.</summary>
        private static Mesh FaceMesh(string key, Texture2D tex, Plate p, Vector2 size)
        {
            string id = $"{key}_{F(size.x, "0.000")}x{F(size.y, "0.000")}";
            if (meshes.TryGetValue(id, out Mesh cached) && cached != null) return cached;
            (int tw, int th, float bxPx, float byPx, bool repeat) = Slices(key, p);
            if (tex != null && p != Plate.Own) { tw = tex.width; th = tex.height; if (p == Plate.Hold || p == Plate.Ward || p == Plate.Brass || p == Plate.Safety || p == Plate.Coda) bxPx = byPx = th * 0.2f; }
            Mesh mesh = Sliced(size.x, size.y, tw, th, bxPx, byPx, repeat);
            mesh.name = "SM_SignFace_" + id;
            AssetDatabase.CreateAsset(mesh, $"{meshFolder}/{mesh.name}.asset");
            meshes[id] = mesh;
            return mesh;
        }

        /// <summary>A quad of w x h metres on the local xy plane facing -z (the reader's side), cut in 3 x 3 cells: the borders at their own scale.</summary>
        public static Mesh Sliced(float w, float h, int tw, int th, float bxPx, float byPx, bool repeatX)
        {
            float s = Mathf.Min(w / tw, h / th);
            float bx = bxPx > 0f ? Mathf.Min(bxPx * s, w * 0.45f) : 0f, by = byPx > 0f ? Mathf.Min(byPx * s, h * 0.45f) : 0f;
            float ub = bxPx / tw, vb = byPx / th;
            var cols = new List<(float x0, float x1, float u0, float u1)>();
            float x = -w * 0.5f;
            if (bx > 0f) { cols.Add((x, x + bx, 0f, ub)); x += bx; }
            float mid = w - 2f * bx;
            int nMid = repeatX && bx > 0f ? Mathf.Max(1, Mathf.RoundToInt(mid / Mathf.Max(0.001f, (tw - 2f * bxPx) * s))) : 1;
            for (int i = 0; i < nMid; i++) { cols.Add((x, x + mid / nMid, ub, 1f - ub)); x += mid / nMid; }
            if (bx > 0f) cols.Add((x, w * 0.5f, 1f - ub, 1f));
            var rows = new List<(float y0, float y1, float v0, float v1)>();
            float y = -h * 0.5f;
            if (by > 0f) { rows.Add((y, y + by, 0f, vb)); y += by; }
            rows.Add((y, h * 0.5f - by, vb, 1f - vb));
            if (by > 0f) rows.Add((h * 0.5f - by, h * 0.5f, 1f - vb, 1f));
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            foreach (var c in cols)
                foreach (var r in rows)
                {
                    int k = verts.Count;
                    verts.Add(new Vector3(c.x0, r.y0, 0f)); uvs.Add(new Vector2(c.u0, r.v0));
                    verts.Add(new Vector3(c.x0, r.y1, 0f)); uvs.Add(new Vector2(c.u0, r.v1));
                    verts.Add(new Vector3(c.x1, r.y1, 0f)); uvs.Add(new Vector2(c.u1, r.v1));
                    verts.Add(new Vector3(c.x1, r.y0, 0f)); uvs.Add(new Vector2(c.u1, r.v0));
                    tris.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); // clockwise seen from -z: the front faces the reader
                }
            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.SetNormals(Enumerable.Repeat(Vector3.back, verts.Count).ToList());
            mesh.SetTangents(Enumerable.Repeat(new Vector4(1f, 0f, 0f, -1f), verts.Count).ToList());
            mesh.RecalculateBounds();
            return mesh;
        }

        // ── Materials and textures ───────────────────────────────────

        /// <summary>
        /// The URP Lit material of a sign texture (BRIEF §2.6, PROPOSED values): enamel 0.6, vinyl 0.35, safety plastic 0.3, paper 0.1 (alpha
        /// clip for the notes and the crayon). Brass and brushed steel take metallic 0.6 (the brief proposes 0.9; at 0.9 the plate shows
        /// only the room's reflection probe, and a probe can be stale or missing): smoothness 0.5 and 0.45. Only the screens glow: the CRT,
        /// and the backlight of the LCD.
        /// </summary>
        public static Material PlateMaterial(string key, Surface surface)
        {
            Directory.CreateDirectory(MaterialFolder);
            string path = $"{MaterialFolder}/M_Sign_{key}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Universal Render Pipeline/Lit");
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(key));
            if (tex == null) Debug.LogError("[Act1Signs] no texture " + TexturePath(key));
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", Color.white);
            (float metal, float smooth) = surface switch
            {
                Surface.Enamel => (0f, 0.6f), Surface.Brass => (0.6f, 0.5f), Surface.Steel => (0.6f, 0.45f), Surface.Vinyl => (0f, 0.35f),
                Surface.Safety => (0f, 0.3f), Surface.Paper => (0f, 0.1f), Surface.Stone => (0f, 0.25f), Surface.Coda => (0f, 0.35f),
                Surface.Crt => (0f, 0.7f), Surface.Lcd => (0f, 0.4f), _ => (0f, 0.3f),
            };
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            bool alpha = tex != null && TextureHasAlpha(key);
            m.SetFloat("_AlphaClip", alpha ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.5f);
            if (alpha) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = alpha ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : -1;
            float glow = surface == Surface.Crt ? 1f : surface == Surface.Lcd ? 0.45f : 0f;
            if (glow > 0f)
            {
                m.SetTexture("_EmissionMap", tex);
                m.SetColor("_EmissionColor", Color.white * glow);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.SetTexture("_EmissionMap", null);
                m.SetColor("_EmissionColor", Color.black);
                m.DisableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The slide's black (the projector shows the last slide: white on black).</summary>
        private static Material SlideMaterial()
        {
            Directory.CreateDirectory(MaterialFolder);
            string path = $"{MaterialFolder}/M_Sign_slide_black.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.035f));
            m.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static readonly HashSet<string> AlphaKeys = new HashSet<string> { "W14_code_crayon", "G17b_halon_note", "G16_riser_note" };
        private static bool TextureHasAlpha(string key) => AlphaKeys.Contains(key);

        /// <summary>The import of the sign textures (BRIEF §2.7 and §5): sRGB, mipmaps, BC7; 2048 for a close camera, 512 for a small label, else 1024.</summary>
        public static void EnsureTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti) || ti.userData == ImportMark) continue;
                string key = System.IO.Path.GetFileNameWithoutExtension(path).Replace("T_Shared_sign_", "").Replace("_BaseColor", "");
                int max = key == "H5_floor_decal" || key == "H1_frame_plate" ? 2048 : key.StartsWith("plate_screen_") ? 512 : 1024;
                bool alpha = TextureHasAlpha(key);
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.alphaIsTransparency = alpha;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.anisoLevel = key == "H5_floor_decal" ? 8 : 4;
                ti.maxTextureSize = max;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings("Standalone");
                ps.overridden = true;
                ps.maxTextureSize = max;
                ps.format = TextureImporterFormat.BC7;
                ti.SetPlatformTextureSettings(ps);
                ti.userData = ImportMark;
                ti.SaveAndReimport();
            }
        }

        // ── The 14 px rule ─────────────────────────────────────────

        /// <summary>
        /// The camera that shows the sign best and the capital height there (px on a 1080p frame): the cameras within 30 m that see its
        /// middle in frame from its front, with no wall between. An own texture: the plate's height instead of a capital.
        /// </summary>
        public static (float, string) Best(SignWords info, IEnumerable<FixedCamera> cams, int solid)
        {
            Transform t = info.transform;
            TextMeshPro tmp = Words(info);
            Vector3 centre, up = t.up, normal = -t.forward;
            float height;
            if (tmp != null) { centre = tmp.transform.position; height = SignText.CapHeight(tmp); }
            else
            {
                Transform face = t.Find("Face");
                centre = face != null ? face.GetComponent<Renderer>().bounds.center : t.position;
                MeshFilter mf = face != null ? face.GetComponent<MeshFilter>() : null;
                height = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.size.y : 0.3f;
            }
            float best = 0f;
            string bestName = "";
            foreach (FixedCamera cam in cams)
            {
                float px = CapPixels(cam.transform.position, cam.transform.rotation, cam.fieldOfView, centre, up, normal, height, solid);
                if (px > best) { best = px; bestName = cam.name; }
            }
            return (best, bestName);
        }

        /// <summary>A hit of the sight line this near the sign does not hide it (T59 phase 4, item 8: the linecast hit the mount).</summary>
        public const float NearTolerance = 0.25f;

        /// <summary>The Hold warnings (BRIEF §3: "a black warning triangle on the left for warnings"; T59 phase 4, item 9).</summary>
        public static readonly HashSet<string> HoldWarnings = new HashSet<string> { "Sign_Sealed", "Sign_Card_Door" };

        public static float CapPixels(Vector3 eye, Quaternion rot, float fov, Vector3 centre, Vector3 up, Vector3 normal, float height, int solid)
        {
            Vector3 to = eye - centre;
            float dist = to.magnitude;
            if (dist > 30f || Vector3.Dot(to, normal) <= 0.05f * dist) return 0f;
            Quaternion inv = Quaternion.Inverse(rot);
            Vector3 l = inv * (centre - eye);
            if (l.z <= FixedCamera.NearClip) return 0f;
            float tan = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            if (Mathf.Abs(l.x / (l.z * tan * Aspect)) > 1f || Mathf.Abs(l.y / (l.z * tan)) > 1f) return 0f;
            // T59 phase 4, item 8: a hit within NearTolerance of the sign is its own mount or the frame round it, not a wall between.
            if (Physics.Linecast(eye, centre + normal * 0.03f, out RaycastHit hit, solid, QueryTriggerInteraction.Ignore) && Vector3.Distance(hit.point, centre) > NearTolerance) return 0f;
            Vector3 a = inv * (centre + up * height * 0.5f - eye), b = inv * (centre - up * height * 0.5f - eye);
            if (a.z <= 0f || b.z <= 0f) return 0f;
            Vector2 d = new Vector2(a.x / a.z - b.x / b.z, a.y / a.z - b.y / b.z);
            return d.magnitude / (2f * tan) * FrameHeight;
        }
    }
}
#endif
