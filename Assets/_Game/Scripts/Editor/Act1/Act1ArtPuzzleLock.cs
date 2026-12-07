#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The obligatory art puzzle (RULINGS rounds 583 to 586, DEMO_PLAN §10.5b item 2). The G9 release still lifts the sheeting of the
    /// G5 door. The dust tunnel U0 now ends at a steel builders' door to U1: Azoth holds it shut until the plinths are sorted
    /// (DemoPublic.PlinthsFlag, the flag that also brings the lift: the lift stays as a second reward, round 582).
    /// - U0: the shut leaf in the south doorway (FlagGate, shown while the flag is down; it carves the NavMesh), a mag lock and a red
    ///   lamp over it; the open leaf turned into U1 against its wall, and a green lamp (FlagGate, shown when the flag is up).
    /// - G5: PlinthReward on the puzzle (the PA static and the flicker of a wrong order; the warm tone, the warm lamps, cutscene 08b,
    ///   SHORT +10, the far clank of the right order), and the drawer in the base of Modesty: the brass plate Sign_Modesty is its
    ///   front, and it holds the second wind pill and one capsule of each power (mk_warspite, mk_erebus, mk_orzabal).
    /// In the build (Act1World, after Act1TollYard.World) and on the saved scene with no rebuild (safe to run again):
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1ArtPuzzleLock.Patch
    /// The frame sheet for Bruno: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1ArtPuzzleLock.Stills
    /// </summary>
    public static class Act1ArtPuzzleLock
    {
        public const string ShutGate = "Gate_U0_Steel_Door_Shut", OpenGate = "Gate_U0_Steel_Door_Open", DrawerName = "Modesty_Drawer";
        /// <summary>The look line of the shut door (PLACEHOLDER until the writer's line).</summary>
        public const string DoorComment = "A steel site door. No handle on this side, and the lamp over it is red.";
        public static readonly DrugType[] DrawerDrugs = { DrugType.DFelon, DrugType.Nalcon, DrugType.NalconFire, DrugType.NalconLift };

        public static string StillsFolder => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile),
            "MEGA/glorified/renders/game/art_puzzle_lock_20261206");

        public static void Patch()
        {
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            World(null);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The build and the patch: the U0 door, the drawer, the reward. Safe to run again.</summary>
        public static void World(GameObject world)
        {
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Room u0 = rooms.FirstOrDefault(r => r.id == "U0"), g5 = rooms.FirstOrDefault(r => r.id == "G5");
            if (u0 == null || g5 == null) { Debug.LogError("[Act1ArtPuzzleLock] no U0 or no G5 in the scene"); return; }
            string door = Door(u0);
            string drawer = Drawer(g5, out PlinthDrawer d);
            string reward = Reward(g5, d);
            Debug.Log($"[Act1ArtPuzzleLock] U0 door: {door}. G5 drawer: {drawer}. Reward: {reward}");
        }

        // ── U0: the steel builders' door ─────────────────────────────

        private static Material Steel => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Shared/Surfaces/M_Shared_painted_steel.mat") ?? DemoRoom.Grey(0.42f);

        private static GameObject Part(Transform parent, string name, Vector3 localPos, Vector3 size, Material m, bool collider = false)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localRotation = Quaternion.identity;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }

        private static string Door(Room u0)
        {
            Room.Exit exit = u0.exits.FirstOrDefault(e => e.to == "U1");
            if (string.IsNullOrEmpty(exit.to)) return "NO EXIT TO U1";
            Transform story = u0.transform.Find("[Story]") ?? u0.transform;
            foreach (string old in new[] { ShutGate, OpenGate })
            {
                Transform t = story.Find(old);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            Vector3 mouth = u0.transform.position + exit.mouth;
            Vector3 outward = exit.outward.normalized; // from U0 into U1
            float width = exit.width > 0.5f ? exit.width : 1.6f, h = DemoRoom.DoorHeight;
            Quaternion face = Quaternion.LookRotation(-outward); // the leaf's +z faces U0, where she stands

            // Shut: the leaf in the doorway, a mag lock at its head, a red lamp over the doorway on the U0 side.
            var shut = new GameObject(ShutGate);
            shut.transform.SetParent(story, true);
            shut.transform.SetPositionAndRotation(mouth, face);
            FlagGate sg = shut.AddComponent<FlagGate>();
            sg.flag = DemoPublic.PlinthsFlag;
            sg.showWhenRaised = false;
            var leafRoot = new GameObject("Steel_Door_Leaf");
            leafRoot.transform.SetParent(shut.transform, false);
            GameObject leaf = Part(leafRoot.transform, "Leaf", new Vector3(0f, h * 0.5f, 0f), new Vector3(width - 0.04f, h - 0.02f, 0.06f), Steel, collider: true);
            DemoRoom.Carve(leaf);
            Examinable look = leaf.AddComponent<Examinable>();
            look.comment = DoorComment;
            look.thing = "the steel door";
            Leaf(leafRoot.transform, width, h, 1f);
            Part(leafRoot.transform, "Mag_Lock", new Vector3(0f, h - 0.09f, 0.07f), new Vector3(0.36f, 0.08f, 0.07f), DemoRoom.Grey(0.2f));
            Part(leafRoot.transform, "Lamp_Red", new Vector3(width * 0.5f + 0.1f, h + 0.12f, 0.17f), new Vector3(0.09f, 0.09f, 0.04f), DemoRoom.Colour("u0_lamp_red", new Color(0.95f, 0.12f, 0.08f)));

            // Open: the leaf turned on its west hinge into U1, flat against the U1 face of the wall; a green lamp.
            var open = new GameObject(OpenGate);
            open.transform.SetParent(story, true);
            open.transform.SetPositionAndRotation(mouth, face);
            FlagGate og = open.AddComponent<FlagGate>();
            og.flag = DemoPublic.PlinthsFlag;
            og.showWhenRaised = true;
            var hinge = new GameObject("Steel_Door_Hinge");
            hinge.transform.SetParent(open.transform, false);
            hinge.transform.localPosition = new Vector3(-width * 0.5f, 0f, -0.2f); // the hinge on the U1 face of the wall
            hinge.transform.localRotation = Quaternion.Euler(0f, 95f, 0f);
            var openLeaf = new GameObject("Steel_Door_Leaf");
            openLeaf.transform.SetParent(hinge.transform, false);
            openLeaf.transform.localPosition = new Vector3(width * 0.5f, 0f, 0f);
            Part(openLeaf.transform, "Leaf", new Vector3(0f, h * 0.5f, 0f), new Vector3(width - 0.04f, h - 0.02f, 0.06f), Steel);
            Leaf(openLeaf.transform, width, h, -1f);
            Part(open.transform, "Mag_Lock", new Vector3(0f, h - 0.09f, -0.12f), new Vector3(0.36f, 0.08f, 0.07f), DemoRoom.Grey(0.2f));
            Part(open.transform, "Lamp_Green", new Vector3(width * 0.5f + 0.1f, h + 0.12f, 0.17f), new Vector3(0.09f, 0.09f, 0.04f), DemoRoom.Colour("u0_lamp_green", new Color(0.2f, 0.9f, 0.35f)));
            foreach (Renderer r in shut.GetComponentsInChildren<Renderer>(true).Concat(open.GetComponentsInChildren<Renderer>(true)))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return $"{width:0.00} x {h:0.00} m at {mouth:F2}, leaf faces {(-outward):F1}";
        }

        /// <summary>The face of a site door: three ribs, a pull plate on the far side only, a hazard band at the foot.</summary>
        private static void Leaf(Transform leaf, float width, float h, float side)
        {
            float w = width - 0.12f;
            for (int i = 0; i < 3; i++)
                Part(leaf, "Rib_" + i, new Vector3(0f, 0.55f + i * 0.62f, 0.04f * side), new Vector3(w, 0.06f, 0.025f), Steel);
            Part(leaf, "Hazard_Band", new Vector3(0f, 0.12f, 0.033f * side), new Vector3(w, 0.16f, 0.006f), DemoRoom.Colour("u0_hazard", new Color(0.86f, 0.68f, 0.12f)));
        }

        // ── G5: the drawer in the base of Modesty ───────────────────────

        private static Transform Named(Room room, string name) => room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static string Drawer(Room g5, out PlinthDrawer drawer)
        {
            drawer = null;
            Transform plinth = Named(g5, "Modesty_Plinth"), sign = Named(g5, "Sign_Modesty");
            if (plinth == null || sign == null) return "NO Modesty_Plinth OR Sign_Modesty";
            Transform old = Named(g5, DrawerName);
            if (old != null)
            {
                Transform keep = old.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Sign_Modesty");
                if (keep != null) { keep.SetParent(old.parent, true); sign = keep; }
                Object.DestroyImmediate(old.gameObject);
            }
            Bounds pb = plinth.GetComponent<Renderer>().bounds;
            Vector3 toSign = sign.position - pb.center;
            Vector3 outward = Mathf.Abs(toSign.x) > Mathf.Abs(toSign.z) ? new Vector3(Mathf.Sign(toSign.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(toSign.z));
            float half = Mathf.Abs(Vector3.Dot(pb.extents, outward));
            // The point of the plinth's face behind the plate, at the plinth's foot height (y: the plate's height is the drawer's y).
            Vector3 front = sign.position - outward * Vector3.Dot(sign.position - pb.center, outward) + outward * half;
            front.y = pb.min.y;

            var root = new GameObject(DrawerName);
            root.transform.SetParent(plinth.parent, true);
            root.transform.SetPositionAndRotation(front, Quaternion.LookRotation(outward));
            drawer = root.AddComponent<PlinthDrawer>();
            drawer.flag = DemoPublic.PlinthsFlag;
            drawer.slide = new Vector3(0f, 0f, 0.42f);
            var slider = new GameObject("Slider");
            slider.transform.SetParent(root.transform, false);
            drawer.slider = slider.transform;
            sign.SetParent(slider.transform, true); // the brass plate is the front of the drawer

            Material brass = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Shared/Surfaces/M_Shared_chrome.mat") ?? DemoRoom.Colour("brass", new Color(0.7f, 0.55f, 0.25f));
            Material inside = DemoRoom.Grey(0.16f);
            float y = sign.position.y - front.y; // the plate's height on the face
            float dw = 1.24f, dh = 0.24f, depth = 0.46f;
            Part(slider.transform, "Front", new Vector3(0f, y, -0.008f), new Vector3(dw, dh, 0.016f), brass);
            Part(slider.transform, "Tray", new Vector3(0f, y - dh * 0.5f + 0.01f, -depth * 0.5f), new Vector3(dw - 0.04f, 0.02f, depth), inside);
            Part(slider.transform, "Side_W", new Vector3(-dw * 0.5f + 0.02f, y, -depth * 0.5f), new Vector3(0.02f, dh - 0.02f, depth), inside);
            Part(slider.transform, "Side_E", new Vector3(dw * 0.5f - 0.02f, y, -depth * 0.5f), new Vector3(0.02f, dh - 0.02f, depth), inside);
            Part(slider.transform, "Back", new Vector3(0f, y, -depth + 0.01f), new Vector3(dw - 0.04f, dh - 0.02f, 0.02f), inside);
            var body = slider.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, y, -depth * 0.5f);
            body.size = new Vector3(dw, dh, depth);
            // The lens and the lamp: green, on when it is open (the drawer of a pharmacy robot).
            GameObject lens = Part(slider.transform, "Lens_Green", new Vector3(dw * 0.5f - 0.07f, y + 0.07f, 0.004f), new Vector3(0.035f, 0.035f, 0.01f),
                DemoRoom.Colour("drawer_green", new Color(0.25f, 1f, 0.45f)));
            drawer.lens = lens;
            var lampGo = new GameObject("Lamp_Green");
            lampGo.transform.SetParent(slider.transform, false);
            lampGo.transform.localPosition = new Vector3(0f, y + 0.18f, 0.1f);
            Light lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(0.35f, 1f, 0.5f);
            lamp.range = 1.4f;
            lamp.intensity = 1.1f;
            lamp.shadows = LightShadows.None;
            lamp.renderingLayerMask = (int)GlorifiedBody.Rendering.Darkness.LitLayer;
            drawer.lamp = lamp;

            // The contents: clones of a capsule of the level (its look, its unlit pickup material), one for each drug.
            var contents = new GameObject("Contents");
            contents.transform.SetParent(slider.transform, false);
            drawer.contents = contents;
            ItemPickup model = Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(p => p.name == "Capsule_G5" && p.transform.Find("Look") != null)
                ?? Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(p => p.transform.Find("Look") != null && p.item != null && p.item.itemId.StartsWith("drug"));
            var made = new List<string>();
            for (int i = 0; i < DrawerDrugs.Length; i++)
            {
                DrugType type = DrawerDrugs[i];
                ItemDefinition item = ItemAssets.Drug(type);
                Vector3 local = new Vector3(-0.39f + i * 0.26f, y - dh * 0.5f + 0.06f, -0.2f);
                GameObject pill;
                if (model != null)
                {
                    pill = Object.Instantiate(model.gameObject, contents.transform);
                    Vector3 rest = contents.transform.TransformPoint(local);
                    pill.transform.SetPositionAndRotation(rest + Vector3.up * 0.05f, model.transform.rotation);
                    Transform lookT = pill.transform.Find("Look");
                    if (lookT != null)
                    {
                        // The model's look with its own yaw taken out, turned across the drawer.
                        Transform modelLook = model.transform.Find("Look");
                        Vector3 f = Vector3.ProjectOnPlane(modelLook.forward, Vector3.up);
                        Quaternion yaw = f.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(f.normalized) : Quaternion.identity;
                        lookT.SetPositionAndRotation(rest, Quaternion.LookRotation(root.transform.right) * Quaternion.Inverse(yaw) * modelLook.rotation);
                        Material shell = Act1Logs.PickupMaterial(GlorifiedBody.Editor.Props.BuiltProps.CapsuleMaterial(item.itemId, item.colour));
                        foreach (MeshRenderer m in lookT.GetComponentsInChildren<MeshRenderer>(true))
                            m.sharedMaterials = m.sharedMaterials.Select(x => x != null && (x.name.Contains("shell_a") || x.name.StartsWith("M_Shared_pill_capsule_") && !x.name.Contains("shell_b") && !x.name.Contains("band")) ? shell : x).ToArray();
                    }
                }
                else pill = ItemAssets.Pickup(contents, "Pill", item, PrimitiveType.Capsule, contents.transform.TransformPoint(local), Vector3.one * 0.12f, root.transform.rotation * Quaternion.Euler(0f, 0f, 90f));
                pill.name = "Drawer_" + type;
                ItemPickup p = pill.GetComponent<ItemPickup>();
                p.item = item;
                p.range = 1.6f;
                made.Add(item.itemId);
            }
            contents.SetActive(false);
            lens.SetActive(false);
            lamp.enabled = false;
            return $"at {front:F2} facing {outward}, plate {y:0.00} m up, {string.Join(", ", made)} (look from {(model != null ? model.name : "none")})";
        }

        // ── G5: the reward ──────────────────────────────────────────────

        private static string Reward(Room g5, PlinthDrawer drawer)
        {
            PlinthPuzzle puzzle = g5.GetComponentsInChildren<PlinthPuzzle>(true).FirstOrDefault()
                ?? Object.FindObjectsByType<PlinthPuzzle>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (puzzle == null) return "NO PlinthPuzzle";
            PlinthReward reward = MenuLoopSetup.EnsureComponent<PlinthReward>(puzzle.gameObject);
            reward.puzzle = puzzle;
            reward.drawer = drawer;
            reward.memory = Act1Showcase.Cutscene();
            reward.lamps = g5.GetComponentsInChildren<Light>(true).Where(l => drawer == null || !l.transform.IsChildOf(drawer.transform)).ToArray();
            Transform pa = puzzle.transform.Find("PA_G5");
            if (pa == null)
            {
                pa = new GameObject("PA_G5").transform;
                pa.SetParent(puzzle.transform, false);
            }
            pa.position = new Vector3(g5.Centre.x, g5.BaseY + 3.6f, g5.Centre.z);
            EditorUtility.SetDirty(reward);
            return $"{reward.lamps.Length} lamps, memory {(reward.memory != null ? reward.memory.cutsceneId : "NONE")}, drawer {(drawer != null)}";
        }

        // ── The frame sheet ─────────────────────────────────────────────

        /// <summary>
        /// The fixed cameras of U0 and G5, as built (the door shut, the drawer shut) and solved (the door open, the warm lamps, the drawer
        /// out), and two close views of the drawer. Nothing is saved. PNGs in StillsFolder (tools/art_puzzle_sheet.py makes the sheets).
        /// </summary>
        public static void Stills()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(StillsFolder);
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Room u0 = rooms.First(r => r.id == "U0"), g5 = rooms.First(r => r.id == "G5");
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            var near = new HashSet<string> { "U0", "G5", "U1" };
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                Room lr = l.GetComponentInParent<Room>(true);
                if (lr != null && !near.Contains(lr.id)) l.enabled = false;
            }
            PlinthReward reward = g5.GetComponentsInChildren<PlinthReward>(true).First();
            PlinthDrawer drawer = reward.drawer;
            Transform plate = drawer.transform;
            Vector3 fwd = plate.forward;
            var close = new List<(string, Vector3, Vector3, float)>
            {
                ("drawer_close", plate.position + fwd * 1.6f + Vector3.up * 0.9f, plate.position + fwd * 0.2f, 45f),
                ("drawer_side", plate.position + fwd * 1.3f + plate.right * 1.1f + Vector3.up * 1.1f, plate.position + fwd * 0.2f, 45f),
            };
            Shots("a_built", u0, g5, close);
            // Solved: the gates as the flag says, the lamps warm, the drawer out.
            foreach (FlagGate gate in Object.FindObjectsByType<FlagGate>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g.flag == DemoPublic.PlinthsFlag))
                for (int i = 0; i < gate.transform.childCount; i++) gate.transform.GetChild(i).gameObject.SetActive(gate.showWhenRaised);
            foreach (Light l in reward.lamps) if (l != null) l.color = Color.Lerp(l.color, reward.warm, reward.warmShare);
            drawer.slider.localPosition += drawer.slide;
            drawer.contents.SetActive(true);
            drawer.lens.SetActive(true);
            drawer.lamp.enabled = true;
            Shots("b_solved", u0, g5, close);
            Debug.Log("[Act1ArtPuzzleLock] stills in " + StillsFolder);
        }

        private static void Shots(string state, Room u0, Room g5, List<(string name, Vector3 eye, Vector3 at, float fov)> close)
        {
            foreach (Room room in new[] { u0, g5 })
                foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true).OrderBy(c => c.name))
                    Shot(Path.Combine(StillsFolder, $"{state}_{fc.name}.png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView);
            // The U1 side of the door: the camera of U1 nearest to the doorway.
            Room u1 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "U1");
            Room.Exit exit = u0.exits.FirstOrDefault(e => e.to == "U1");
            if (u1 != null)
            {
                Vector3 mouth = u0.transform.position + exit.mouth;
                FixedCamera best = u1.GetComponentsInChildren<FixedCamera>(true).OrderBy(c => Vector3.Angle(c.transform.forward, mouth - c.transform.position)).FirstOrDefault();
                if (best != null) Shot(Path.Combine(StillsFolder, $"{state}_{best.name}.png"), best.transform.position, best.transform.rotation, best.fieldOfView);
            }
            foreach ((string name, Vector3 eye, Vector3 at, float fov) in close)
                Shot(Path.Combine(StillsFolder, $"{state}_{name}.png"), eye, Quaternion.LookRotation(at - eye), fov);
        }

        /// <summary>One 1280 x 720 PNG from a pose (Act1RoundStills uses it too).</summary>
        internal static void Shot(string file, Vector3 at, Quaternion rot, float fov)
        {
            const int w = 1280, h = 720;
            var go = new GameObject("[Still]");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(at, rot);
            cam.fieldOfView = fov; cam.nearClipPlane = FixedCamera.NearClip; cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(tex); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        }
    }
}
#endif
