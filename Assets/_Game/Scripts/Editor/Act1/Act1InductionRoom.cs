#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rendering;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The induction suite W8 and its computer room W8b (rounds 569 to 572; DEMO_PLAN §10.5d, the details PROPOSED; cutscene 04b).
    /// 1. The surgery bed and its ring of arms go. The hero prop is the stock chair P114c (induction_chair, round 572: "p114c with the
    ///    grebles of p114e") with simple leather straps (wrists, ankles, chest), on a red and grey hazard stripe on the floor, under the
    ///    gantry of lamps, monitors and cables of P114e (induction_gantry, its table cut, nothing glows). Two standing consoles P113b
    ///    (standing_console) stand side by side on the north wall west of the gantry, their fronts to the chair's head (the look:
    ///    galerians_chair_room_standing_consoles; on the side walls they filled the frames of the room's cameras).
    /// 2. The chair is dead with no program (ProgramSlot): NO PROGRAM., and the scan of the chair (Scan_Chair) is not there. The
    ///    program disc lies on the desk of W8b. A yes at the chair puts the disc in: the inventory loses it, w8_disc_in goes up, and the
    ///    disc stays in the chair (it cannot be lost: a key item has no slot and no drop). Then the scan plays cutscene 04b (the scan
    ///    movie, in place of the clip C9), each time she scans the running chair (rule 3, the second source).
    /// 3. The door to W9 is shut: a grey steel leaf in the doorway (a NavMesh carve), with a keypad on the W8 side (CodeTerminal with
    ///    no card, KeypadUI). The code is the four digits that the gloved hand keys in shot S11 of 04b (PROPOSED: 4127). A wrong code
    ///    costs nothing (rule 2). The right code raises w8_w9_released: the leaf goes, with the sound of a door.
    /// 4. W8b, the computer room (PROPOSED: 4 x 4 m, north of W8, its doorway in the north wall of W8 at x 16): a server rack, a desk
    ///    with a computer and the disc, a chair, a shelf of disc cases with one gap, a lamp, two cameras. The main way H9, W2, W5, W7,
    ///    W8, W9 does not pass through it.
    /// A save keeps the two flags and the pickup; a load puts the chair, the scan and the door in their state.
    /// In the build (Act1World, before the last NavMesh bake) and on the saved scenes (Act1 and the ward slice) with the NavMesh again:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1InductionRoom.Patch
    /// </summary>
    public static class Act1InductionRoom
    {
        public const string DiscFlag = "w8_disc_in", DoorFlag = "w8_w9_released", DiscId = "program_disc", Code = "4127", CutsceneId = "cs04b";
        public const string RoomId = "W8b", RoomTitle = "COMPUTER ROOM";
        public const string GroupName = "W8_Induction", ChairName = "Induction_Chair_Model", GantryName = "Induction_Gantry_Model", SlotName = "Program_Slot";
        public const string ScanGate = "Gate_Chair_Running", DoorGate = "Gate_W9_Door", LeafName = "Door_W8_W9_Leaf", KeypadName = "Keypad_W8_W9", DiscName = "Program_Disc";

        /// <summary>
        /// The doorway from W8 to W8b: the middle in x, the width, the head (world metres; floor 2 is the greybox frame). The NavMesh agent
        /// has a radius of 0.5 m: a 1.2 m doorway left a strip of 0.2 m, and the bake (voxels of 0.17 m) closed it. At 1.5 m the strip is
        /// 0.5 m, and the casings stay 2 cm clear of the east wall.
        /// </summary>
        public const float DoorX = 16.0f, DoorWidth = 1.5f, DoorHead = 2.3f;
        /// <summary>W8b's plan (x0, z0, x1, z1) and its height.</summary>
        public static readonly Vector4 Rect = new Vector4(13f, 5f, 17f, 9f);
        public const float Height = 3f, Wall = 0.3f;
        /// <summary>The chair: its middle on the floor of W8, its feet to the south (the cameras of W8 look north).</summary>
        public static readonly Vector3 ChairAt = new Vector3(14f, 0f, 2.2f);

        /// <summary>
        /// The south edge of the east console. North of the chair it closed the way to the W8b door (0.54 m to the gantry column). At
        /// z -0.45 its NW corner stood 1.13 m from the chair: less than two agent radii (1.0 m) and a voxel, so the NavMesh was cut there
        /// too. At -0.90 the corner stands 1.46 m from the chair and 1.68 m from the column: a way of about 0.45 m up the east side.
        /// </summary>
        public const float ConsoleEastZ = -0.90f;

        /// <summary>The words (PROPOSED, functional: the writer confirms them for DEMO_PLAN §7 and §10.5d).</summary>
        public const string DeadText = "NO PROGRAM.", RunningText = "SESSION READY.", EnterText = "ENTER DOOR CODE.", RightText = "DOOR RELEASED.", WrongText = "CODE NOT RECOGNISED.";
        public const string DiscName_ = "THE PROGRAM DISC", DiscWords = "A disc in a clear case. The label: INDUCTION SUITE 2. SESSION PROGRAM.";

        // ── The whole patch ──────────────────────────────────────────

        public static string Apply(GameObject world)
        {
            Room[] rooms = world != null ? world.GetComponentsInChildren<Room>(true) : Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Room w8 = rooms.FirstOrDefault(r => r.id == "W8");
            if (w8 == null) return "no W8 here";
            var changes = new List<string>();
            changes.Add(Hero(w8));
            changes.Add(DoorToW9(w8));
            changes.Add(ComputerRoom(w8, rooms.FirstOrDefault(r => r.id == RoomId)));
            return string.Join("; ", changes);
        }

        // ── 1. The chair, the gantry, the consoles, the stripe, the slot and the scan ──

        private static string Hero(Room w8)
        {
            Transform props = w8.transform.Find("[Props]"), story = w8.transform.Find("[Story]");
            for (Transform t = props.Find(GroupName); t != null; t = props.Find(GroupName)) Object.DestroyImmediate(t.gameObject);
            // The surgery bed and its ring of arms go (round 569: "remove the surgery bed").
            int gone = 0;
            foreach (Transform t in props.Cast<Transform>().Where(t => t.name == "Induction_Chair" || t.name == "Induction_Machine" || t.name == "Machine_Ring" || t.name == "Monitor_Cart" || t.name.StartsWith("Machine_Arm_")).ToList())
            {
                t.gameObject.SetActive(false);
                gone++;
            }
            var group = new GameObject(GroupName);
            group.transform.SetParent(props, false);

            // The chair P114c, its feet to the south.
            GameObject chair = Act1Details.Stock(group, "induction_chair", ChairName, ChairAt, Quaternion.Euler(0f, 180f, 0f), 0f);
            if (chair == null) return "no induction_chair prefab";
            Straps(chair.transform);
            Solid(chair, "Solid", Act1Audit.Bounds(chair));

            // The gantry P114e round it: its column and monitor box at the head (north), its old table's place on the chair.
            GameObject gantry = Act1Details.Stock(group, "induction_gantry", GantryName, ChairAt, Quaternion.identity, 0f);
            if (gantry == null) return "no induction_gantry prefab";
            gantry.transform.position += GantryTableOffset(gantry);
            Bounds low = LowPart(gantry, 1.0f, out bool any);
            if (any) Solid(gantry, "Solid_Column", low);

            // The two standing consoles P113b, their fronts to the chair: one on the north wall in the NW corner (by the patient's head),
            // one on the east wall by the feet. Both do not fit side by side west of the gantry (1.86 m for 2.06 m), and on the east wall
            // further north the console closes the way to the W8b door. The frame pass in Patch moves the cameras that they fill (the world
            // build runs its frame passes after this hook).
            float west = w8.transform.position.x + w8.rect.x + Wall * 0.5f, north = w8.transform.position.z + w8.rect.w - Wall * 0.5f;
            float east = w8.transform.position.x + w8.rect.z - Wall * 0.5f;
            Bounds gb = Act1Audit.Bounds(gantry);
            string consoleNote = "";
            foreach ((string name, float yaw) in new[] { ("Standing_Console_W", 180f), ("Standing_Console_E", 270f) })
            {
                GameObject c = Act1Details.Stock(group, "standing_console", name, ChairAt, Quaternion.Euler(0f, yaw, 0f), 0f);
                if (c == null) continue;
                Bounds b = Act1Audit.Bounds(c);
                Vector3 shift = yaw == 180f
                    ? new Vector3(west + 0.02f - b.min.x, 0f, north - 0.02f - b.max.z)
                    : new Vector3(east - 0.02f - b.max.x, 0f, ConsoleEastZ - b.min.z);
                c.transform.position += shift;
                b = Act1Audit.Bounds(c);
                Solid(c, "Solid", b);
                GlorifiedBody.Audio.AmbientLoop hum = MenuLoopSetup.EnsureComponent<GlorifiedBody.Audio.AmbientLoop>(c);
                hum.volume = 0.3f;
                consoleNote += $" {c.name} x {b.min.x:0.00}..{b.max.x:0.00} z {b.min.z:0.00}..{b.max.z:0.00}{(b.Intersects(gb) ? " (TOUCHES THE GANTRY)" : "")};";
            }
            consoleNote += $" the gantry x {gb.min.x:0.00}..{gb.max.x:0.00} z {gb.min.z:0.00}..{gb.max.z:0.00}";

            // The hazard stripe on the floor round the chair (red and grey diagonals, clean paint).
            Stripe(group.transform);

            // The slot: the chair runs only with its program.
            var slotObj = new GameObject(SlotName);
            slotObj.transform.SetParent(group.transform, false);
            slotObj.transform.position = ChairAt + Vector3.up * 0.9f;
            ProgramSlot slot = slotObj.AddComponent<ProgramSlot>();
            slot.itemId = DiscId;
            slot.itemName = "the program disc";
            slot.loadedFlag = DiscFlag;
            slot.deadText = DeadText;
            slot.runningText = RunningText;
            slot.thing = "the chair";
            slot.range = 1.8f;
            EditorUtility.SetDirty(slot);

            // The scan of the chair: only while it runs, and it plays 04b.
            Transform gate = story.Find(ScanGate);
            if (gate == null)
            {
                gate = new GameObject(ScanGate).transform;
                gate.SetParent(story, false);
            }
            Scannable scan = story.GetComponentsInChildren<Scannable>(true).FirstOrDefault(s => s.name == "Scan_Chair");
            string scanNote = "no Scan_Chair";
            if (scan != null)
            {
                scan.transform.SetParent(gate, true);
                scan.transform.position = ChairAt + Vector3.up * 1.0f;
                scan.cutscene = Cutscene();
                if (scan.image == null) scan.image = TutorialSetup.EnsureScanImage(); // the scanner takes a target with a picture or a clip
                EditorUtility.SetDirty(scan);
                scanNote = "the scan plays " + (scan.cutscene != null ? scan.cutscene.name : "NOTHING");
            }
            FlagGate fg = MenuLoopSetup.EnsureComponent<FlagGate>(gate.gameObject);
            fg.flag = DiscFlag;
            fg.showWhenRaised = true;
            fg.sound = "";
            fg.Apply();
            EditorUtility.SetDirty(fg);

            var shown = group.GetComponentsInChildren<Renderer>(true).ToList();
            Act1PlayFixes.Unhide(shown);
            return $"W8: {gone} pieces of the old bed, arms and cart out; the chair P114c with straps, the gantry P114e, two consoles P113b, NW and east ({consoleNote}), the stripe; the slot ({DeadText}); {scanNote}";
        }

        /// <summary>The gantry's own table stood off the middle of its bounds (the P114e file): the step that puts that place on the chair.</summary>
        private static Vector3 GantryTableOffset(GameObject gantry)
        {
            // In the source (Blender units): the table's middle (1.19, 1.13), the middle of the kept parts (0.13, -1.31), the scale
            // x0.15338 (props_manifest). Blender -y is Unity +z; Blender x is Unity -x (the FBX import mirrors x).
            const float k = 0.15338f;
            Vector3 local = new Vector3(-(1.19f - 0.13f) * k, 0f, -(1.13f + 1.31f) * k);
            return -(gantry.transform.rotation * local);
        }

        /// <summary>The bounds of the mesh points under a height (the column of the gantry, which stands on the floor).</summary>
        private static Bounds LowPart(GameObject obj, float under, out bool any)
        {
            any = false;
            var b = new Bounds();
            foreach (MeshFilter mf in obj.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                foreach (Vector3 v in mf.sharedMesh.vertices)
                {
                    Vector3 w = mf.transform.TransformPoint(v);
                    if (w.y > under || w.y < obj.transform.position.y + 0.15f) continue; // the cables on the floor stay out
                    if (!any) { b = new Bounds(w, Vector3.zero); any = true; }
                    else b.Encapsulate(w);
                }
            }
            return b;
        }

        /// <summary>A box collider of the bounds on a child with no turn, and a carve: she and the figures walk round it.</summary>
        private static void Solid(GameObject owner, string name, Bounds b)
        {
            Transform old = owner.transform.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var solid = new GameObject(name);
            solid.transform.SetParent(owner.transform, false);
            solid.transform.SetPositionAndRotation(b.center, Quaternion.identity);
            Vector3 ls = solid.transform.lossyScale;
            BoxCollider c = solid.AddComponent<BoxCollider>();
            c.size = new Vector3(b.size.x / ls.x, Mathf.Max(0.1f, b.size.y) / ls.y, b.size.z / ls.z);
            NavMeshObstacle ob = solid.AddComponent<NavMeshObstacle>();
            ob.shape = NavMeshObstacleShape.Box;
            ob.size = c.size;
            ob.carving = true;
            solid.layer = LayerMask.NameToLayer("Default");
        }

        /// <summary>Simple leather straps on the chair (local to the chair model: its pivot on the floor at its middle, +z to the feet).</summary>
        private static void Straps(Transform chair)
        {
            Material leather = Act1Art.LitColour("w8_strap_leather", new Color(0.16f, 0.1f, 0.06f), 0.35f);
            Material buckle = Act1Art.Surface("chrome");
            var straps = new GameObject("Straps");
            straps.transform.SetParent(chair, false);
            void Strap(string name, Vector3 at, Vector3 size, float pitch)
            {
                GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(s.GetComponent<Collider>());
                s.name = name;
                s.transform.SetParent(straps.transform, false);
                s.transform.localPosition = at;
                s.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                s.transform.localScale = size;
                s.GetComponent<Renderer>().sharedMaterial = leather;
                GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(b.GetComponent<Collider>());
                b.name = name + "_Buckle";
                b.transform.SetParent(s.transform, false);
                b.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                b.transform.localScale = new Vector3(Mathf.Min(1f, 0.05f / size.x), 0.4f, 1.15f);
                b.GetComponent<Renderer>().sharedMaterial = buckle;
            }
            // The wrists: a band round each arm pad; the ankles: one band over the leg rest (45 degrees); the chest: one band over the back (40).
            Strap("Strap_Wrist_L", new Vector3(-0.35f, 0.894f, 0.12f), new Vector3(0.1f, 0.095f, 0.06f), 0f);
            Strap("Strap_Wrist_R", new Vector3(0.35f, 0.894f, 0.12f), new Vector3(0.1f, 0.095f, 0.06f), 0f);
            Strap("Strap_Ankles", new Vector3(0f, 0.31f, 0.78f), new Vector3(0.6f, 0.025f, 0.07f), 45f);
            Strap("Strap_Chest", new Vector3(0f, 0.95f, -0.46f), new Vector3(0.66f, 0.025f, 0.08f), 40f);
        }

        /// <summary>The hazard stripe: four flat bands in a ring round the chair, red and grey diagonals in metres (RoomFace, no collider).</summary>
        private static void Stripe(Transform group)
        {
            Material m = StripeMaterial();
            var ring = new GameObject("Hazard_Stripe");
            ring.transform.SetParent(group, false);
            const float hx = 0.85f, hz = 1.3f, band = 0.25f, y = 0.004f;
            void Band(string name, Vector3 at, float width, float depth)
            {
                var f = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                f.transform.SetParent(ring.transform, false);
                f.transform.SetPositionAndRotation(at, Quaternion.Euler(90f, 0f, 0f));
                RoomFace face = f.AddComponent<RoomFace>();
                face.width = width;
                face.height = depth;
                face.tileMetres = 0.5f;
                face.colliderDepth = 0f;
                face.Build();
                MeshRenderer r = f.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Vector3 c = ChairAt + Vector3.up * y;
            Band("Band_S", c + new Vector3(0f, 0f, -(hz + band * 0.5f)), 2f * (hx + band), band);
            Band("Band_N", c + new Vector3(0f, 0f, hz + band * 0.5f), 2f * (hx + band), band);
            Band("Band_W", c + new Vector3(-(hx + band * 0.5f), 0f, 0f), band, 2f * hz);
            Band("Band_E", c + new Vector3(hx + band * 0.5f, 0f, 0f), band, 2f * hz);
        }

        public const string StripeTexture = "Assets/_Game/Art/Rooms/Act1_Greybox/T_Act1_w8_hazard_stripe.png";

        /// <summary>The stripe's material: a seamless 45 degree red and grey pattern (0.5 m a tile), painted clean.</summary>
        private static Material StripeMaterial()
        {
            if (!File.Exists(StripeTexture))
            {
                const int n = 128, period = 32;
                var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
                Color red = new Color(0.66f, 0.09f, 0.07f), grey = new Color(0.62f, 0.63f, 0.64f);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        tex.SetPixel(x, y, ((x + y) % period) < period / 2 ? red : grey);
                tex.Apply();
                File.WriteAllBytes(StripeTexture, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(StripeTexture);
            }
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(StripeTexture);
            Material m = Act1Art.LitColour("w8_hazard_stripe", Color.white, 0.3f);
            m.SetTexture("_BaseMap", t);
            m.mainTexture = t;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ── 2. The cutscene 04b ──────────────────────────────────────

        public static string CutscenePath => ScriptTestSetup.CutscenesFolder + "/cutscene_" + CutsceneId + ".asset";

        /// <summary>Cutscene 04b: the twelve picked stills of game/cutscenes/04b_the_induction.md (round 577, T74), the lines of
        /// round 577 and the nurse's line of round 138 as subtitles (no voice yet). The stills: Assets/_Game/Cutscenes/cs04b_s1..12.jpg.</summary>
        public static CutsceneAsset Cutscene()
        {
            Directory.CreateDirectory(ScriptTestSetup.CutscenesFolder);
            var asset = AssetDatabase.LoadAssetAtPath<CutsceneAsset>(CutscenePath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<CutsceneAsset>();
                AssetDatabase.CreateAsset(asset, CutscenePath);
            }
            asset.cutsceneId = CutsceneId;
            asset.music = null;
            asset.doneFlag = "";
            // The stills: the picks of round 577 (T74), cs04b_s1..12.jpg. S9 is a still until the animated cut of the hand is made (T74: not made).
            Texture2D S(int k) => DemoV2.Still("cs04b_s" + k);
            // A shot lasts its seconds, or the reading time of its line when longer (the pace of DemoScripts.Fmv).
            CutsceneAsset.Shot Shot(Texture2D still, float seconds, string speaker = "", string lineId = "", string text = "") => new CutsceneAsset.Shot
            {
                still = still, seconds = string.IsNullOrEmpty(text) ? seconds : Mathf.Max(seconds, Mathf.Clamp(1.2f + text.Length * 0.055f, 2f, 6.5f)),
                panFrom = new Vector3(0f, 0f, 1f), panTo = new Vector3(0.02f, 0.01f, 1.04f),
                speaker = speaker, lineId = lineId, text = text,
            };
            // The lines: B1, B2 and B3 of round 577 (CANON, no word changed), the nurse of round 138.
            asset.shots = new[]
            {
                Shot(S(1), 4f),
                Shot(S(2), 4f, "TECHNICIAN", "cs04b_tech1", "That's not too snug on you there, is it, you'd tell me if it was?"),
                Shot(S(3), 3.5f), Shot(S(4), 3.5f), Shot(S(5), 4f), Shot(S(6), 4f),
                Shot(S(7), 4f, "PROGRAM", "cs04b_program1", "You can let the hand get heavy now, heavier and heavier, and there is nothing it has to hold."),
                Shot(S(8), 4.5f, "PROGRAM", "cs04b_program2", "Just let it go, and let it lie wherever it wants to lie."),
                Shot(S(9), 5f, "PROGRAM", "cs04b_program3", "That's good, and there is nothing at all you have to do."),
                Shot(S(10), 5f, "NURSE", "cs04b_nurse", "You're doing so well. I'm right here."),
                Shot(S(11), 6f, "TECHNICIAN", "cs04b_tech2", "That one went well, you can chart it as a clean session."),
                Shot(S(12), 3.5f),
            };
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        // ── 3. The door to W9 and its keypad ─────────────────────────

        private static string DoorToW9(Room w8)
        {
            Transform props = w8.transform.Find("[Props]");
            for (Transform t = props.Find(DoorGate); t != null; t = props.Find(DoorGate)) Object.DestroyImmediate(t.gameObject);
            for (Transform t = props.Find(KeypadName); t != null; t = props.Find(KeypadName)) Object.DestroyImmediate(t.gameObject);
            Room.Exit door = w8.exits.FirstOrDefault(e => e.to == "W9");
            Vector3 mouth = w8.transform.position + door.mouth;
            float width = door.width > 0f ? door.width : 1.6f;

            var gate = new GameObject(DoorGate);
            gate.transform.SetParent(props, false);
            gate.transform.position = mouth;
            GameObject leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leaf.name = LeafName;
            leaf.transform.SetParent(gate.transform, false);
            leaf.transform.position = mouth + new Vector3(0f, DoorHead * 0.5f, 0f);
            leaf.transform.localScale = new Vector3(width, DoorHead, 0.06f);
            leaf.layer = LayerMask.NameToLayer("Default");
            leaf.GetComponent<Renderer>().sharedMaterial = Act1Art.LitColour("w8_door_steel", new Color(0.6f, 0.62f, 0.64f), 0.4f, 0.3f);
            DemoRoom.Carve(leaf);
            GameObject kick = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(kick.GetComponent<Collider>());
            kick.name = "Kick_Plate";
            kick.transform.SetParent(leaf.transform, false);
            kick.transform.localPosition = new Vector3(0f, -0.43f, 0f);
            kick.transform.localScale = new Vector3(0.96f, 0.12f, 1.15f);
            kick.GetComponent<Renderer>().sharedMaterial = Act1Art.Surface("chrome");
            FlagGate fg = gate.AddComponent<FlagGate>();
            fg.flag = DoorFlag;
            fg.showWhenRaised = false;
            fg.sound = GlorifiedBody.Audio.Sfx.DoorOpen;
            fg.Apply();
            EditorUtility.SetDirty(fg);

            // The keypad on the W8 face of the wall, right of the doorway (the stock keypad of the card readers, no LED: it has no card).
            float face = mouth.z + Wall * 0.5f;
            var pad = new GameObject(KeypadName);
            pad.transform.SetParent(props, false);
            pad.transform.SetPositionAndRotation(new Vector3(mouth.x + width * 0.5f + 0.35f, 1.25f, face + 0.03f), Quaternion.identity);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Act1Art.PropsFolder}/door_keypad/PF_Shared_door_keypad.prefab");
            if (prefab != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                model.name = KeypadName + "_Model";
                model.transform.SetParent(pad.transform, false);
                model.transform.SetPositionAndRotation(new Vector3(pad.transform.position.x, 1.14f, face + 0.002f), Quaternion.identity);
                foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            }
            CodeTerminal term = pad.AddComponent<CodeTerminal>();
            term.cardItemId = "";
            term.code = Code;
            term.rotatedFlag = "";
            term.enrolledFlag = DoorFlag;
            term.enterText = EnterText;
            term.rightText = RightText;
            term.wrongText = WrongText;
            term.hint = "use the keypad";
            term.range = 1.4f;
            EditorUtility.SetDirty(term);
            Act1PlayFixes.Unhide(gate.GetComponentsInChildren<Renderer>(true).Concat(pad.GetComponentsInChildren<Renderer>(true)));
            return $"the door to W9: a leaf {width:0.0} m at {mouth}, gone on {DoorFlag}; the keypad (code {Code})";
        }

        // ── 4. The computer room W8b ─────────────────────────────────

        private static string ComputerRoom(Room w8, Room old)
        {
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform worldRoot = w8.transform.parent;
            var root = new GameObject("[" + RoomId + "]");
            root.transform.SetParent(worldRoot, false);
            root.transform.position = w8.transform.position;
            Room room = root.AddComponent<Room>();
            room.id = RoomId;
            room.title = RoomTitle;
            room.floor = w8.floor;
            room.rect = Rect;
            room.height = Height;
            room.below = w8.below;
            room.neighbours = new[] { "W8" };
            room.exits = new[] { new Room.Exit { mouth = new Vector3(DoorX, 0f, Rect.y), outward = Vector3.back, width = DoorWidth, to = "W8" } };
            EditorUtility.SetDirty(room);
            // W8 gets the doorway.
            if (!w8.neighbours.Contains(RoomId)) w8.neighbours = w8.neighbours.Concat(new[] { RoomId }).ToArray();
            w8.exits = w8.exits.Where(e => e.to != RoomId).Concat(new[] { new Room.Exit { mouth = new Vector3(DoorX, 0f, Rect.y), outward = Vector3.forward, width = DoorWidth, to = RoomId } }).ToArray();
            EditorUtility.SetDirty(w8);

            GameObject shell = MenuLoopSetup.EnsureChild(root, "[Room]");
            GameObject surfaces = MenuLoopSetup.EnsureChild(shell, "[Surfaces]");
            foreach (string g in new[] { "[Props]", "[Figures]", "[Story]", "[Music]", "[Cameras]", "[Lights]" }) MenuLoopSetup.EnsureChild(root, g);
            Transform w8Room = w8.transform.Find("[Room]"), w8Surf = w8Room.Find("[Surfaces]");
            GameObject T(Transform parent, string name) { Transform t = parent.Find(name); return t != null ? t.gameObject : null; }

            // The north wall of W8 opens: the wall box, its face and its skirting in two, a lintel, the casings.
            float x0 = Rect.x, z0 = Rect.y, x1 = Rect.z, z1 = Rect.w;
            float d0 = DoorX - DoorWidth * 0.5f, d1 = DoorX + DoorWidth * 0.5f;
            GameObject wallN = T(w8Room, "Wall_N_0");
            // A patch again (another door width): the old cut goes first, and the whole wall, face and skirting come back.
            string lintel = "Lintel_N_" + DoorX.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            foreach ((Transform parent, string name) in new[] { (w8Room, "Wall_N_0a"), (w8Room, "Wall_N_0b"), (w8Room, lintel),
                         (w8Surf, "Face_Wall_N_00_A"), (w8Surf, "Face_Wall_N_00_B"), (w8Surf, "Face_Over_N_01"), (w8Surf, "Skirting_N_00_A"), (w8Surf, "Skirting_N_00_B") })
                for (Transform t = parent.Find(name); t != null; t = parent.Find(name)) Object.DestroyImmediate(t.gameObject);
            foreach ((Transform parent, string name) in new[] { (w8Room, "Wall_N_0"), (w8Surf, "Face_Wall_N_00"), (w8Surf, "Skirting_N_00") })
                if (parent.Find(name) != null) parent.Find(name).gameObject.SetActive(true);
            if (wallN != null && wallN.activeSelf)
            {
                Bounds wb = wallN.GetComponent<Renderer>() != null ? wallN.GetComponent<Renderer>().bounds : new Bounds(wallN.transform.position, wallN.transform.lossyScale);
                Cut(wallN, "Wall_N", wb.min.x, d0, d1, wb.max.x, 0f, Height, DoorHead);
            }
            GameObject faceN = T(w8Surf, "Face_Wall_N_00"), skirtN = T(w8Surf, "Skirting_N_00");
            if (faceN != null && faceN.activeSelf) CutFace(faceN, "Face_Wall_N", "Face_Over_N", d0, d1, DoorHead, Height);
            if (skirtN != null && skirtN.activeSelf) CutFace(skirtN, "Skirting_N", null, d0, d1, 0f, 0f);
            GameObject casL = T(w8Surf, "Casing_S_14,0_L"), casR = T(w8Surf, "Casing_S_14,0_R"), casH = T(w8Surf, "Casing_S_14,0_Head");
            foreach ((GameObject src, string name, Vector3 at, float wide) in new[]
            {
                (casL, "Casing_N_16,0_L", new Vector3(d0 - 0.04f, 1.15f, z0), 0f), (casR, "Casing_N_16,0_R", new Vector3(d1 + 0.04f, 1.15f, z0), 0f),
                (casH, "Casing_N_16,0_Head", new Vector3(DoorX, DoorHead + 0.04f, z0), DoorWidth + 0.16f),
            })
            {
                if (src == null) continue;
                Transform was = w8Surf.Find(name);
                if (was != null) Object.DestroyImmediate(was.gameObject);
                GameObject c = Object.Instantiate(src, w8Surf);
                c.name = name;
                c.transform.position = at;
                if (wide > 0f) { Vector3 s = c.transform.localScale; c.transform.localScale = new Vector3(wide, s.y, s.z); }
            }

            // W8b's shell: the floor, the ceiling, three walls and the south wall's face (W8's north wall is the wall between).
            GameObject floor = T(w8Room, "Floor"), ceiling = T(w8Room, "Ceiling"), wallE = T(w8Room, "Wall_E_0");
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            Copy(floor, shell.transform, "Floor", new Vector3(cx, -0.05f, cz), new Vector3(x1 - x0, 0.1f, z1 - z0));
            Copy(ceiling, shell.transform, "Ceiling", new Vector3(cx, Height + 0.05f, cz), new Vector3(x1 - x0 + Wall, 0.1f, z1 - z0 + Wall));
            Copy(wallE, shell.transform, "Wall_N_0", new Vector3(cx, Height * 0.5f, z1), new Vector3(x1 - x0 + Wall, Height, Wall));
            Copy(wallE, shell.transform, "Wall_W_0", new Vector3(x0, Height * 0.5f, cz), new Vector3(Wall, Height, z1 - z0 + Wall));
            Copy(wallE, shell.transform, "Wall_E_0", new Vector3(x1, Height * 0.5f, cz), new Vector3(Wall, Height, z1 - z0 + Wall));
            float ix0 = x0 + Wall * 0.5f, ix1 = x1 - Wall * 0.5f, iz0 = z0 + Wall * 0.5f, iz1 = z1 - Wall * 0.5f;
            GameObject fFloor = T(w8Surf, "Face_Floor"), fCeil = T(w8Surf, "Face_Ceiling");
            GameObject fN = T(w8Surf, "Face_Wall_N_00") ?? T(w8Surf, "Face_Wall_N_00_A"), fS = T(w8Surf, "Face_Wall_S_00"), fE = T(w8Surf, "Face_Wall_E_00"), fW = T(w8Surf, "Face_Wall_W_00");
            GameObject sN = T(w8Surf, "Skirting_N_00_A") ?? T(w8Surf, "Skirting_N_00"), sS = T(w8Surf, "Skirting_S_00"), sE = T(w8Surf, "Skirting_E_00"), sW = T(w8Surf, "Skirting_W_00");
            Face(fFloor, surfaces.transform, "Face_Floor", new Vector3(cx, 0f, cz), ix1 - ix0, iz1 - iz0);
            Face(fCeil, surfaces.transform, "Face_Ceiling", new Vector3(cx, Height, cz), ix1 - ix0, iz1 - iz0);
            Face(fN, surfaces.transform, "Face_Wall_N_00", new Vector3(cx, Height * 0.5f, iz1), ix1 - ix0, Height);
            Face(fE, surfaces.transform, "Face_Wall_E_00", new Vector3(ix1, Height * 0.5f, cz), iz1 - iz0, Height);
            Face(fW, surfaces.transform, "Face_Wall_W_00", new Vector3(ix0, Height * 0.5f, cz), iz1 - iz0, Height);
            Face(fS, surfaces.transform, "Face_Wall_S_00", new Vector3((ix0 + d0) * 0.5f, Height * 0.5f, iz0), d0 - ix0, Height);
            Face(fS, surfaces.transform, "Face_Over_S_01", new Vector3(DoorX, (DoorHead + Height) * 0.5f, iz0), DoorWidth, Height - DoorHead);
            Face(fS, surfaces.transform, "Face_Wall_S_02", new Vector3((d1 + ix1) * 0.5f, Height * 0.5f, iz0), ix1 - d1, Height);
            const float sk = 0.12f;
            Face(sN, surfaces.transform, "Skirting_N_00", new Vector3(cx, sk * 0.5f, iz1 - 0.01f), ix1 - ix0, sk);
            Face(sE, surfaces.transform, "Skirting_E_00", new Vector3(ix1 - 0.01f, sk * 0.5f, cz), iz1 - iz0, sk);
            Face(sW, surfaces.transform, "Skirting_W_00", new Vector3(ix0 + 0.01f, sk * 0.5f, cz), iz1 - iz0, sk);
            Face(sS, surfaces.transform, "Skirting_S_00", new Vector3((ix0 + d0) * 0.5f, sk * 0.5f, iz0 + 0.01f), d0 - ix0, sk);
            Face(sS, surfaces.transform, "Skirting_S_02", new Vector3((d1 + ix1) * 0.5f, sk * 0.5f, iz0 + 0.01f), ix1 - d1, sk);

            // The lamp: a copy of W8's north lamp, in the middle of W8b, a realtime light (no light bake here).
            Transform w8Lights = w8.transform.Find("[Lights]");
            Transform lamp = w8Lights != null ? w8Lights.Cast<Transform>().FirstOrDefault(t => t.name == "Lamp_W8_0_1") ?? w8Lights.Cast<Transform>().FirstOrDefault() : null;
            if (lamp != null)
            {
                GameObject l = Object.Instantiate(lamp.gameObject, root.transform.Find("[Lights]"));
                l.name = "Lamp_W8b_0_0";
                l.transform.position = new Vector3(cx, lamp.position.y, cz);
                foreach (Light li in l.GetComponentsInChildren<Light>(true)) li.lightmapBakeType = LightmapBakeType.Realtime;
            }

            string props = Furnish(root.transform.Find("[Props]"), root.transform.Find("[Story]"), ix0, iz0, ix1, iz1);

            // The cameras: from the two south corners, both looking north (no flip at the cut), each with the zone of the far half.
            GameObject cams = root.transform.Find("[Cameras]").gameObject;
            FixedCamera like = w8.GetComponentsInChildren<FixedCamera>(true).FirstOrDefault();
            FixedCamera c0 = MenuLoopSetup.EnsureFixedCamera(cams, "Cam_W8b_00", new Vector3(ix0 + 0.3f, 2.65f, iz0 + 0.3f), new Vector3(15.9f, 0.8f, 8.3f), 70f);
            FixedCamera c1 = MenuLoopSetup.EnsureFixedCamera(cams, "Cam_W8b_01", new Vector3(ix1 - 0.3f, 2.65f, iz0 + 0.3f), new Vector3(13.9f, 0.8f, 8.3f), 70f);
            // Cam_W8b_00 from a search of the poses round its first place (the frame rule of a small room, 35 %: it had 36 %; 30 % here).
            c0.transform.SetPositionAndRotation(new Vector3(ix0 + 0.8f, 2.65f, iz0 + 0.8f), Quaternion.Euler(34f, 49f, 0f));
            c0.fieldOfView = 78f;
            foreach (FixedCamera c in new[] { c0, c1 })
            {
                c.sees = new[] { RoomId, "W8" };
                if (like != null) c.shadowDistance = like.shadowDistance;
                MenuLoopSetup.EnsureComponent<CameraSight>(c.gameObject);
                EditorUtility.SetDirty(c);
            }
            MenuLoopSetup.EnsureCameraZone(cams, "Zone_W8b_00", new Vector3((cx + ix1) * 0.5f, 1.5f, cz), new Vector3(ix1 - cx, 3f, iz1 - iz0), c0, 1);
            MenuLoopSetup.EnsureCameraZone(cams, "Zone_W8b_01", new Vector3((ix0 + cx) * 0.5f, 1.5f, cz), new Vector3(cx - ix0, 3f, iz1 - iz0), c1, 1);
            // W8's cameras see into W8b through the new doorway.
            foreach (FixedCamera c in w8.GetComponentsInChildren<FixedCamera>(true))
                if (c.sees != null && c.sees.Length > 0 && !c.sees.Contains(RoomId)) { c.sees = c.sees.Concat(new[] { RoomId }).ToArray(); EditorUtility.SetDirty(c); }

            return $"W8b: {RoomTitle} {x1 - x0:0} x {z1 - z0:0} m north of W8, the doorway at x {DoorX} ({DoorWidth} m); {props}; two cameras";
        }

        /// <summary>A box of W8's shell, copied (its look, its collider) to a place and a size.</summary>
        private static void Copy(GameObject src, Transform parent, string name, Vector3 at, Vector3 size)
        {
            if (src == null) return;
            GameObject c = Object.Instantiate(src, parent);
            c.name = name;
            c.transform.position = at;
            c.transform.rotation = Quaternion.identity;
            c.transform.localScale = size;
            c.SetActive(true);
        }

        /// <summary>A face of W8 (its material, its turn, its tile), copied to a place and a size.</summary>
        private static void Face(GameObject src, Transform parent, string name, Vector3 at, float width, float height)
        {
            if (src == null || width <= 0.01f || height <= 0.01f) return;
            GameObject c = Object.Instantiate(src, parent);
            c.name = name;
            c.transform.position = at;
            c.SetActive(true);
            RoomFace f = c.GetComponent<RoomFace>();
            if (f != null) { f.width = width; f.height = height; f.uvOffset = Vector2.zero; f.Build(); EditorUtility.SetDirty(f); }
        }

        /// <summary>A wall box in two round a doorway, and a lintel over it (all along x; the old box is hidden).</summary>
        private static void Cut(GameObject wall, string name, float a, float d0, float d1, float b, float y0, float y1, float head)
        {
            Transform parent = wall.transform.parent;
            Vector3 p = wall.transform.position, s = wall.transform.lossyScale;
            foreach ((string n, float u0, float u1, float v0, float v1) in new[] { (name + "_0a", a, d0, y0, y1), (name + "_0b", d1, b, y0, y1), ("Lintel_N_" + DoorX.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), d0, d1, head, y1) })
            {
                if (u1 - u0 < 0.01f) continue;
                GameObject c = Object.Instantiate(wall, parent);
                c.name = n;
                c.transform.position = new Vector3((u0 + u1) * 0.5f, (v0 + v1) * 0.5f, p.z);
                c.transform.localScale = new Vector3(u1 - u0, v1 - v0, s.z);
            }
            wall.SetActive(false);
        }

        /// <summary>A face in two round a doorway (and the face over it), along x; the old face is hidden.</summary>
        private static void CutFace(GameObject face, string name, string over, float d0, float d1, float head, float top)
        {
            RoomFace f = face.GetComponent<RoomFace>();
            if (f == null) return;
            Vector3 p = face.transform.position;
            float a = p.x - f.width * 0.5f, b = p.x + f.width * 0.5f;
            foreach ((string n, float u0, float u1) in new[] { (name + "_00_A", a, d0), (name + "_00_B", d1, b) })
            {
                if (u1 - u0 < 0.01f) continue;
                GameObject c = Object.Instantiate(face, face.transform.parent);
                c.name = n;
                c.transform.position = new Vector3((u0 + u1) * 0.5f, p.y, p.z);
                RoomFace g = c.GetComponent<RoomFace>();
                g.width = u1 - u0;
                g.uvOffset = new Vector2(u0 - a, 0f);
                g.Build();
            }
            if (over != null)
            {
                GameObject o = Object.Instantiate(face, face.transform.parent);
                o.name = over + "_01";
                o.transform.position = new Vector3((d0 + d1) * 0.5f, (head + top) * 0.5f, p.z);
                RoomFace g = o.GetComponent<RoomFace>();
                g.width = d1 - d0;
                g.height = top - head;
                g.uvOffset = new Vector2(d0 - a, head);
                g.Build();
            }
            face.SetActive(false);
        }

        /// <summary>W8b's things: the rack, the desk with the computer and the disc, the chair, the shelf of disc cases (one gap).</summary>
        private static string Furnish(Transform props, Transform story, float ix0, float iz0, float ix1, float iz1)
        {
            int n = 0;
            GameObject Put(string thing, string name, Vector3 foot, float yaw, bool solid = true)
            {
                GameObject m = Act1Details.Stock(props.gameObject, thing, name, foot, Quaternion.Euler(0f, yaw, 0f), 0f);
                if (m == null) return null;
                n++;
                if (solid) Solid(m, "Solid", Act1Audit.Bounds(m));
                return m;
            }
            // The rack in the north-west corner, its front to the east.
            GameObject rack = Put("server_rack", "Look_Server_Rack", new Vector3(ix0 + 0.8f, 0f, iz1 - 0.8f), 90f);
            if (rack != null) Snap(rack, west: ix0, north: iz1);
            // The desk on the north wall, east of the rack; the computer and the disc on it; the chair in front.
            GameObject desk = Put("plain_desk", "Look_Desk", new Vector3(ix1 - 1.0f, 0f, iz1 - 0.31f), 0f);
            float top = 0.757f;
            if (desk != null)
            {
                Snap(desk, west: float.NaN, north: iz1);
                Bounds db = Act1Audit.Bounds(desk);
                top = db.max.y;
                GameObject pc = Put("desktop_computer", "Look_Desktop_Computer", new Vector3(db.center.x - 0.25f, top, db.center.z + 0.05f), 180f, solid: false);
            }
            Put("office_chair", "Look_Office_Chair", new Vector3(ix1 - 1.25f, 0f, iz1 - 1.05f), 0f, solid: false);
            // The shelf on the east wall, its front to the west, with the disc cases.
            GameObject shelf = Put("steel_shelves", "Look_Disc_Shelf", new Vector3(ix1 - 0.25f, 0f, (iz0 + iz1) * 0.5f - 0.2f), 270f);
            if (shelf != null)
            {
                Snap(shelf, west: float.NaN, north: float.NaN, east: ix1);
                Bounds sb = Act1Audit.Bounds(shelf);
                Material cas = Act1Art.LitColour("w8b_disc_case", new Color(0.12f, 0.16f, 0.24f), 0.6f);
                var cases = new GameObject("Disc_Cases");
                cases.transform.SetParent(props, false);
                foreach (float y in new[] { 0.42f, 0.86f, 1.3f })
                    for (int i = 0; i < 9; i++)
                    {
                        if (y > 1f && i == 4) continue; // the gap: the disc on the desk is the one from here
                        GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Object.DestroyImmediate(c.GetComponent<Collider>());
                        c.name = $"Case_{y:0.0}_{i}".Replace(',', '.');
                        c.transform.SetParent(cases.transform, false);
                        c.transform.position = new Vector3(sb.center.x, sb.min.y + y + 0.075f, sb.min.z + 0.12f + i * 0.09f);
                        c.transform.localScale = new Vector3(0.14f, 0.15f, 0.02f);
                        c.GetComponent<Renderer>().sharedMaterial = cas;
                    }
            }
            // The disc on the desk (a key item: no slot, no drop, it cannot be lost).
            ItemDefinition disc = ItemAssets.Item(DiscId, DiscName_, ItemKind.Key, new Color(0.78f, 0.82f, 0.9f), DiscWords, "", GlorifiedBody.Player.DrugType.Nalcon);
            Vector3 at = desk != null ? Act1Audit.Bounds(desk).center + new Vector3(0.35f, 0f, -0.05f) : new Vector3(ix1 - 0.8f, 0f, iz1 - 0.35f);
            at.y = top + 0.008f;
            ItemAssets.Pickup(story.gameObject, DiscName, disc, PrimitiveType.Cube, at, new Vector3(0.14f, 0.012f, 0.125f), Quaternion.Euler(0f, 15f, 0f));
            Act1PlayFixes.Unhide(props.GetComponentsInChildren<Renderer>(true).Concat(story.GetComponentsInChildren<Renderer>(true)));
            return $"{n} things, the disc on the desk at {at}";
        }

        /// <summary>A model against its walls: its back to the north (or east, or west) face.</summary>
        private static void Snap(GameObject m, float west = float.NaN, float north = float.NaN, float east = float.NaN)
        {
            Bounds b = Act1Audit.Bounds(m);
            Vector3 d = Vector3.zero;
            if (!float.IsNaN(west)) d.x = west + 0.02f - b.min.x;
            if (!float.IsNaN(east)) d.x = east - 0.02f - b.max.x;
            if (!float.IsNaN(north)) d.z = north - 0.02f - b.max.z;
            m.transform.position += d;
        }

        // ── The map ──────────────────────────────────────────────────

        /// <summary>The map rows (Act1World.ExportLayout): W8 gets its doorway to W8b, and W8b its row, in the format of the file.</summary>
        public static void Layout(List<string> rows, System.Func<float, string> F)
        {
            string door = $"{{\"side\": \"N\", \"at\": {F(DoorX)}, \"x\": {F(DoorX)}, \"z\": {F(Rect.y)}, \"to\": \"{RoomId}\", \"width\": {F(DoorWidth)}, \"fire\": false}}";
            for (int i = 0; i < rows.Count; i++)
            {
                if (!rows[i].Contains("{\"id\": \"W8\",") || rows[i].Contains($"\"to\": \"{RoomId}\"")) continue;
                int end = rows[i].LastIndexOf("]");
                rows[i] = rows[i].Substring(0, end) + ", " + door + rows[i].Substring(end);
            }
            string back = $"{{\"side\": \"S\", \"at\": {F(DoorX)}, \"x\": {F(DoorX)}, \"z\": {F(Rect.y)}, \"to\": \"W8\", \"width\": {F(DoorWidth)}, \"fire\": false}}";
            rows.RemoveAll(r => r.Contains($"{{\"id\": \"{RoomId}\","));
            rows.Add($"    {{\"id\": \"{RoomId}\", \"title\": \"{RoomTitle}\", \"x0\": {F(Rect.x)}, \"z0\": {F(Rect.y)}, \"x1\": {F(Rect.z)}, \"z1\": {F(Rect.w)}, " +
                     $"\"width\": {F(Rect.z - Rect.x)}, \"depth\": {F(Rect.w - Rect.y)}, \"height\": {F(Height)}, \"greybox\": [{F(Rect.x)}, {F(Rect.y)}, {F(Rect.z)}, {F(Rect.w)}], \"doors\": [{back}]}}");
        }

        // ── The build and the patch ──────────────────────────────────

        /// <summary>The build (Act1World.Build, in the art pass before the last NavMesh bake).</summary>
        public static void World(GameObject world) => Debug.Log("[Act1InductionRoom] " + Apply(world));

        /// <summary>The saved scenes (Act1, then the ward slice), then the NavMesh of each again (W8b's floor, the chair, the door leaf).</summary>
        /// <summary>
        /// The frame passes of the world build on W8 and W8b only (the build runs them after its hooks; a patch must run them itself): the
        /// nearest clean pose for each camera that the consoles fill (Act1Cameras.Reframe), then the 180 rule on those rooms (keep every point).
        /// </summary>
        private static List<string> Reframe()
        {
            GameObject world = GameObject.Find("[World]");
            Room[] all = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var owners = all.Where(r => r.id == "W8" || r.id == RoomId).Select(r => (r.gameObject, r.id)).ToList();
            var lines = new List<string>();
            bool had8 = DemoRoom.FrameRule.Contains("W8"), hadB = DemoRoom.FrameRule.Contains(RoomId);
            DemoRoom.FrameRule.Add("W8");
            DemoRoom.FrameRule.Add(RoomId);
            GlorifiedBody.Automation.CameraCoverage.MakeSightProxies();
            try
            {
                lines.AddRange(Act1Cameras.Reframe(owners, "W8 consoles").Select(l => "reframed " + l));
                if (world != null) lines.AddRange(Act1Cameras.FixFlips(world, owners, "W8 consoles", keepAll: true).Select(l => "180 rule " + l));
                // The exits and the floor of W8 and W8b (the last camera pass of the build, on these two rooms only): the reframe left the
                // exit W8 to W7 out of the frame of Cam_W8_00, and the rebuilt W8b its exit out of Cam_W8b_00 (DemoTests.EveryExit).
                if (world != null) lines.AddRange(Act1Cameras.ExitsAndFrames(Wrap(all.Where(r => r.id == "W8" || r.id == RoomId)), world).Select(l => "exits " + l));
            }
            finally
            {
                GlorifiedBody.Automation.CameraCoverage.DropSightProxies();
                if (!had8) DemoRoom.FrameRule.Remove("W8");
                if (!hadB) DemoRoom.FrameRule.Remove(RoomId);
            }
            foreach (FixedCamera c in owners.SelectMany(o => o.Item1.GetComponentsInChildren<FixedCamera>(true)))
                lines.Add($"{c.name} {DemoRoom.PoseText(c)} fill {DemoRoom.Fill(c.GetComponentInParent<Room>(true).id, c.transform.position, c.transform.rotation, c.fieldOfView, 1 << LayerMask.NameToLayer("Default")):P0}");
            return lines;
        }

        /// <summary>A room builder made from each saved room, for the camera passes of the build (as Act1CoverageFix).</summary>
        private static Dictionary<string, DemoRoom> Wrap(IEnumerable<Room> rooms)
        {
            var map = new Dictionary<string, DemoRoom>();
            System.Reflection.ConstructorInfo ctor = typeof(DemoRoom).GetConstructor(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null,
                new[] { typeof(RoomSpec), typeof(GameObject), typeof(GlorifiedBody.Characters.CharacterCatalog), typeof(WallLedger) }, null);
            foreach (Room r in rooms)
            {
                var spec = new RoomSpec { Id = r.id, Title = r.title, Floor = r.floor, X0 = r.rect.x, Z0 = r.rect.y, X1 = r.rect.z, Z1 = r.rect.w, Height = r.height };
                var room = (DemoRoom)ctor.Invoke(new object[] { spec, r.gameObject, null, null });
                room.Cameras.AddRange(r.GetComponentsInChildren<FixedCamera>(true));
                map[r.id] = room;
            }
            return map;
        }

        public static void Patch()
        {
            Cutscene();
            foreach ((string path, string nav) in new[] { (Act1World.ScenePath, Act1World.NavPath), (Act1World.WardScenePath, Act1World.WardNavPath) })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<Unity.AI.Navigation.NavMeshSurface>() != null);
                Debug.Log($"[Act1InductionRoom] {scene.name}: {Apply(null)}");
                foreach (string line in Reframe()) Debug.Log("[Act1InductionRoom] " + line);
                if (navRoot != null)
                {
                    Act1NavProps.OutOfTheBake(navRoot);
                    Physics.SyncTransforms();
                    RoomKit.BakeNavMesh(navRoot, nav);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
