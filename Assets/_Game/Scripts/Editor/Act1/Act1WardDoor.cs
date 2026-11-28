using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The double door of the patient room W3 and the ward beyond it (Bruno, 2026-11-27; the runtime: WardDoor). A double door 2.4 m wide
    /// in the north wall, at its west end (the bed, the cabinet and the curtain rail keep their places). Behind it a short dark vestibule,
    /// seen when the leaves are open. The wall collider stays, so she never walks through. The ward beyond is a set 140 m under the map,
    /// on only for the shot: a landing with a rail over a hall of glass patient rooms, 4 blocks of 2 by 18, empty beds, lamps that run
    /// into the far dark (no child: LORE §8 rule 4). Her line: game/lines/W3_ward_door.md. The place, the sizes and the look are PROPOSED.
    /// Run in the pipeline (Act1World, after Act1Rooms399.Upper) or on the saved scene:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1WardDoor.Patch
    /// </summary>
    public static class Act1WardDoor
    {
        public const string Flag = "w3_ward_door_seen";
        // The door in the room's frame (the greybox spec of W3: x 9 to 17, z 14 to 19, 3 m high).
        public const float DoorX0 = 9.6f, DoorX1 = 12.0f, DoorTop = 2.5f;
        private const float BeyondDepth = 140f;

        /// <summary>The saved Act1 scene: the door on W3, then the scene saved.</summary>
        public static void Patch()
        {
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath);
            Room w3 = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Room>(true)).FirstOrDefault(r => r.id == "W3");
            if (w3 == null) { Debug.LogError("[Act1WardDoor] no W3 in " + Act1World.ScenePath); return; }
            Build(w3.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        public static void Build(GameObject root)
        {
            Room room = root.GetComponent<Room>();
            if (room == null) { Debug.LogError("[Act1WardDoor] W3 has no Room"); return; }
            Vector3 o = root.transform.position;
            float face = room.rect.w - DemoRoom.Wall * 0.5f, back = room.rect.w + DemoRoom.Wall * 0.5f, mid = room.rect.w;
            float x0 = room.rect.x + DemoRoom.Wall * 0.5f, x1 = room.rect.z - DemoRoom.Wall * 0.5f, h = room.height;
            Transform props = root.transform.Find("[Props]");
            Transform story = root.transform.Find("[Story]");
            if (props == null || story == null) { Debug.LogError("[Act1WardDoor] W3 has no [Props] or [Story]"); return; }
            // A build again: every old part goes (the door's mind under [Story], its leaves under [Props], the ward under the root).
            foreach (Transform parent in new[] { props, story, root.transform })
                foreach (string old in new[] { "[WardDoor]", "[WardBeyond]" })
                    for (Transform t = parent.Find(old); t != null; t = parent.Find(old)) Object.DestroyImmediate(t.gameObject);
            Vector3 W(float x, float y, float z) => o + new Vector3(x, y, z);

            // 1. The north face with the hole. The art faces of that wall go; their material and the skirting's come back round the hole.
            Transform surfaces = root.transform.Find("[Room]/[Surfaces]");
            Material wall = null, skirt = null;
            if (surfaces != null)
            {
                foreach (Transform t in surfaces.Cast<Transform>().ToList())
                {
                    bool isFace = t.name.StartsWith("Face_Wall_N"), isSkirt = t.name.StartsWith("Skirting_N"), mine = t.name.StartsWith("R399_W3door_face") || t.name.StartsWith("R399_W3door_skirt");
                    if (!isFace && !isSkirt && !mine) continue;
                    Renderer r = t.GetComponentInChildren<Renderer>();
                    if (r != null && (isFace || t.name.StartsWith("R399_W3door_face"))) wall = wall ?? r.sharedMaterial;
                    if (r != null && (isSkirt || t.name.StartsWith("R399_W3door_skirt"))) skirt = skirt ?? r.sharedMaterial;
                    Object.DestroyImmediate(t.gameObject);
                }
            }
            if (wall == null) { Debug.LogWarning("[Act1WardDoor] no north face found in W3 [Surfaces]: the look of W3"); wall = Act1Art.Surface("wall_sheet", "W3", new Color(0.8f, 0.95f, 0.86f)); }
            GameObject faceParent = surfaces != null ? surfaces.gameObject : props.gameObject;
            var f = new Mesh399(2f);
            float z = o.z + face - 0.002f;
            f.Quad(W(x0, 0f, 0f) + Vector3.forward * (z - o.z), W(DoorX0, 0f, 0f) + Vector3.forward * (z - o.z), W(DoorX0, h, 0f) + Vector3.forward * (z - o.z), W(x0, h, 0f) + Vector3.forward * (z - o.z), Vector3.back);
            f.Quad(W(DoorX1, 0f, 0f) + Vector3.forward * (z - o.z), W(x1, 0f, 0f) + Vector3.forward * (z - o.z), W(x1, h, 0f) + Vector3.forward * (z - o.z), W(DoorX1, h, 0f) + Vector3.forward * (z - o.z), Vector3.back);
            f.Quad(W(DoorX0, DoorTop, 0f) + Vector3.forward * (z - o.z), W(DoorX1, DoorTop, 0f) + Vector3.forward * (z - o.z), W(DoorX1, h, 0f) + Vector3.forward * (z - o.z), W(DoorX0, h, 0f) + Vector3.forward * (z - o.z), Vector3.back);
            f.Put(faceParent, "W3door_face", wall).name = "R399_W3door_face";
            if (skirt != null)
            {
                var s = new Mesh399(1f);
                s.Box(W((x0 + DoorX0) * 0.5f, 0.06f, face - 0.01f), new Vector3(DoorX0 - x0, 0.12f, 0.02f));
                s.Box(W((DoorX1 + x1) * 0.5f, 0.06f, face - 0.01f), new Vector3(x1 - DoorX1, 0.12f, 0.02f));
                s.Put(faceParent, "W3door_skirt", skirt, false).name = "R399_W3door_skirt";
            }

            // 2. The frame, the leaves on their hinges, the vestibule.
            var holder = new GameObject("[WardDoor]");
            holder.transform.SetParent(props, false);
            MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(holder).ignoreFromBuild = true;
            // Plain paint, not metal: a metal leaf with no reflection to show drew near black (the first stills).
            Material steel = Act1Art.LitColour("w3door_frame", new Color(0.66f, 0.7f, 0.71f), 0.35f);
            Material leafPaint = Act1Art.LitColour("w3door_leaf", new Color(0.74f, 0.84f, 0.79f), 0.3f);
            Material chrome = Act1Art.Surface("chrome");
            var frame = new Mesh399(1f);
            frame.Box(W(DoorX0 - 0.05f, DoorTop * 0.5f, face - 0.03f), new Vector3(0.1f, DoorTop, 0.06f));
            frame.Box(W(DoorX1 + 0.05f, DoorTop * 0.5f, face - 0.03f), new Vector3(0.1f, DoorTop, 0.06f));
            frame.Box(W((DoorX0 + DoorX1) * 0.5f, DoorTop + 0.05f, face - 0.03f), new Vector3(DoorX1 - DoorX0 + 0.2f, 0.1f, 0.06f));
            frame.Box(W(DoorX0 + 0.02f, DoorTop * 0.5f, mid), new Vector3(0.04f, DoorTop, DemoRoom.Wall)); // the reveals in the wall
            frame.Box(W(DoorX1 - 0.02f, DoorTop * 0.5f, mid), new Vector3(0.04f, DoorTop, DemoRoom.Wall));
            frame.Box(W((DoorX0 + DoorX1) * 0.5f, DoorTop - 0.02f, mid), new Vector3(DoorX1 - DoorX0, 0.04f, DemoRoom.Wall));
            frame.Put(holder, "W3door_frame", steel);
            float leafW = (DoorX1 - DoorX0) * 0.5f - 0.01f;
            Transform left = Leaf(holder, "Leaf_W", W(DoorX0 + 0.02f, 0f, mid), +1f, leafW, leafPaint, chrome);
            Transform right = Leaf(holder, "Leaf_E", W(DoorX1 - 0.02f, 0f, mid), -1f, leafW, leafPaint, chrome);
            var vest = new Mesh399(2f);
            float vz0 = back, vz1 = back + 3.0f, vx0 = DoorX0 - 0.2f, vx1 = DoorX1 + 0.2f, vh = 2.8f;
            vest.Quad(W(vx0, 0f, vz0), W(vx1, 0f, vz0), W(vx1, 0f, vz1), W(vx0, 0f, vz1), Vector3.up);
            vest.Quad(W(vx0, vh, vz0), W(vx1, vh, vz0), W(vx1, vh, vz1), W(vx0, vh, vz1), Vector3.down);
            vest.Quad(W(vx0, 0f, vz0), W(vx0, 0f, vz1), W(vx0, vh, vz1), W(vx0, vh, vz0), Vector3.right);
            vest.Quad(W(vx1, 0f, vz0), W(vx1, 0f, vz1), W(vx1, vh, vz1), W(vx1, vh, vz0), Vector3.left);
            vest.Put(holder, "W3door_vestibule", Act1Art.Surface("wall_sheet", "W3", new Color(0.42f, 0.5f, 0.46f), null, "vestibule"));
            var end = new Mesh399(2f);
            end.Quad(W(vx0, 0f, vz1), W(vx1, 0f, vz1), W(vx1, vh, vz1), W(vx0, vh, vz1), Vector3.back);
            end.Put(holder, "W3door_vestibule_end", Act1Art.LitColour("w3door_dark", new Color(0.03f, 0.035f, 0.04f), 0.1f), false);

            // 3. The ward beyond, far under the map.
            Vector3 a = W((DoorX0 + DoorX1) * 0.5f, -BeyondDepth, back);
            GameObject beyond = Beyond(root, a);

            // 4. The door's mind.
            var doorObj = new GameObject("[WardDoor]");
            doorObj.transform.SetParent(story, false);
            doorObj.transform.position = W((DoorX0 + DoorX1) * 0.5f, 1.2f, face - 0.7f);
            WardDoor door = doorObj.AddComponent<WardDoor>();
            door.range = 1.8f;
            door.leftHinge = left;
            door.rightHinge = right;
            door.leftOpen = -100f;
            door.rightOpen = 100f;
            door.beyond = beyond;
            door.shotFrom = beyond.transform.Find("Shot_From");
            door.shotTo = beyond.transform.Find("Shot_To");
            door.seenFlag = Flag;
            var doorShot = new GameObject("Door_Shot");
            doorShot.transform.SetParent(doorObj.transform, false);
            doorShot.transform.position = W((DoorX0 + DoorX1) * 0.5f + 0.6f, 2.05f, face - 3.6f);
            doorShot.transform.rotation = Quaternion.LookRotation(W((DoorX0 + DoorX1) * 0.5f, 1.15f, face) - doorShot.transform.position);
            door.doorShot = doorShot.transform;
            var lines = DemoScripts.Lines("lines/W3_ward_door.md", "The door, after the cinematic", "*");
            door.line = lines.Count > 0 ? lines[0].text : "";
            if (lines.Count == 0) Debug.LogWarning("[Act1WardDoor] no line in game/lines/W3_ward_door.md: the door is silent after the shot");
            EditorUtility.SetDirty(door);
            Act1Art.Changes.Add("W3\t[WardDoor]\ta double door in the north wall, the ward beyond as a shot (Bruno, 2026-11-27)");
            Debug.Log($"[Act1WardDoor] W3: the door x {DoorX0}..{DoorX1} on the north wall (face z {face}), the line \"{door.line}\", the ward beyond at {a}");
        }

        /// <summary>A leaf on its hinge: side +1 runs east from the hinge, -1 west. A vision panel, a kick plate, a push plate.</summary>
        private static Transform Leaf(GameObject holder, string name, Vector3 hinge, float side, float width, Material paint, Material chrome)
        {
            var pivot = new GameObject(name);
            pivot.transform.SetParent(holder.transform, false);
            pivot.transform.position = hinge;
            Vector3 X(float along, float y, float out_) => hinge + new Vector3(side * along, y, out_);
            float t = 0.05f, top = DoorTop - 0.04f, wx0 = width * 0.35f, wx1 = width * 0.65f, wy0 = 1.15f, wy1 = 1.85f;
            var body = new Mesh399(1f);
            Vector3 C(float a0, float a1, float y0, float y1) => X((a0 + a1) * 0.5f, (y0 + y1) * 0.5f, 0f);
            Vector3 S(float a0, float a1, float y0, float y1) => new Vector3(a1 - a0, y1 - y0, t);
            body.Box(C(0f, width, 0.01f, wy0), S(0f, width, 0.01f, wy0));
            body.Box(C(0f, width, wy1, top), S(0f, width, wy1, top));
            body.Box(C(0f, wx0, wy0, wy1), S(0f, wx0, wy0, wy1));
            body.Box(C(wx1, width, wy0, wy1), S(wx1, width, wy0, wy1));
            Leafy(body.Put(pivot, "W3door_" + name, paint));
            var plates = new Mesh399(1f);
            foreach (float o in new[] { -1f, 1f })
            {
                plates.Box(X(width * 0.5f, 0.15f, o * (t * 0.5f + 0.003f)), new Vector3(width - 0.06f, 0.26f, 0.004f));
                plates.Box(X(width - 0.2f, 1.2f, o * (t * 0.5f + 0.003f)), new Vector3(0.1f, 0.3f, 0.004f));
            }
            Leafy(plates.Put(pivot, "W3door_" + name + "_plates", chrome, false));
            var pane = new Mesh399(1f);
            pane.Box(X((wx0 + wx1) * 0.5f, (wy0 + wy1) * 0.5f, 0f), new Vector3(wx1 - wx0, wy1 - wy0, 0.01f));
            Leafy(GlorifiedBody.Editor.Destruction.GlassPanes.VisionPanel(pane.Put(pivot, "W3door_" + name + "_glass", Act1Art.GlassMaterial(), false))); // round 492: on the window helper
            return pivot.transform;
        }

        private static void Leafy(GameObject g)
        {
            GameObjectUtility.SetStaticEditorFlags(g, 0); // the leaf turns: no static batch (it drew shut, DemoRoom.LockedLeaf)
            g.isStatic = false;
        }

        /// <summary>The ward beyond: a landing with a rail over a hall of glass patient rooms. Anchor a: the threshold, the hall runs to +z.</summary>
        private static GameObject Beyond(GameObject root, Vector3 a)
        {
            var set = new GameObject("[WardBeyond]");
            set.transform.SetParent(root.transform, false);
            set.transform.position = a;
            MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(set).ignoreFromBuild = true;
            Vector3 P(float x, float y, float z) => a + new Vector3(x, y, z);
            const float drop = -12f, top = 4f, hx = 21.5f, near = 3f, far = 92f, depth = 4.6f, wide = 3.6f, wallTop = drop + 2.2f;
            const int rows = 18;
            Material floorM = Act1Art.Surface("vinyl_speckle", "W3", new Color(0.78f, 0.84f, 0.86f), null, "beyond");
            Material wallM = Act1Art.Surface("wall_sheet", "W3", new Color(0.8f, 0.95f, 0.86f));
            Material ceil = Act1Art.Surface("ceiling_tile");
            Material steel = Act1Art.LitColour("w3door_frame", new Color(0.66f, 0.7f, 0.71f), 0.35f);
            Material roomFloor = Act1Art.LitColour("w3beyond_room_floor", new Color(0.36f, 0.42f, 0.4f), 0.3f);

            // The landing and its rail.
            var land = new Mesh399(1.5f);
            land.Box(P(0f, -0.1f, 0.6f), new Vector3(3.4f, 0.2f, 4.8f));
            land.Put(set, "W3beyond_landing", floorM, false);
            var landWalls = new Mesh399(2f);
            foreach (float sx in new[] { -1f, 1f }) landWalls.Box(P(sx * 1.75f, 1.5f, 0.6f), new Vector3(0.1f, 3f, 4.8f));
            landWalls.Box(P(0f, 3.05f, 0.6f), new Vector3(3.6f, 0.1f, 4.8f));
            landWalls.Put(set, "W3beyond_landing_walls", wallM, false);
            var rail = new Mesh399(1f);
            rail.Box(P(0f, 1.05f, 2.95f), new Vector3(3.4f, 0.05f, 0.06f));
            rail.Box(P(0f, 0.55f, 2.95f), new Vector3(3.4f, 0.03f, 0.03f));
            for (float x = -1.6f; x <= 1.61f; x += 0.8f) rail.Box(P(x, 0.52f, 2.95f), new Vector3(0.04f, 1.05f, 0.04f));
            rail.Put(set, "W3beyond_rail", steel, false);

            // The hall.
            var floor = new Mesh399(2f);
            floor.Quad(P(-hx, drop, near), P(hx, drop, near), P(hx, drop, far), P(-hx, drop, far), Vector3.up);
            floor.Put(set, "W3beyond_floor", floorM, false);
            var shell = new Mesh399(3f);
            shell.Quad(P(-hx, drop, near), P(-hx, drop, far), P(-hx, top, far), P(-hx, top, near), Vector3.right);
            shell.Quad(P(hx, drop, near), P(hx, drop, far), P(hx, top, far), P(hx, top, near), Vector3.left);
            shell.Quad(P(-hx, drop, far), P(hx, drop, far), P(hx, top, far), P(-hx, top, far), Vector3.back);
            shell.Quad(P(-hx, drop, near), P(-1.7f, drop, near), P(-1.7f, top, near), P(-hx, top, near), Vector3.forward);
            shell.Quad(P(1.7f, drop, near), P(hx, drop, near), P(hx, top, near), P(1.7f, top, near), Vector3.forward);
            shell.Quad(P(-1.7f, drop, near), P(1.7f, drop, near), P(1.7f, -0.2f, near), P(-1.7f, -0.2f, near), Vector3.forward);
            shell.Put(set, "W3beyond_shell", wallM, false);
            var ceiling = new Mesh399(1.2f);
            ceiling.Quad(P(-hx, top, near), P(hx, top, near), P(hx, top, far), P(-hx, top, far), Vector3.down);
            ceiling.Put(set, "W3beyond_ceiling", ceil, false);

            // The patient rooms: 4 blocks, each two rooms back to back, 20 deep. Glass fronts to the aisles, no roof.
            var walls = new Mesh399(2f); var glass = new Mesh399(1f); var frames = new Mesh399(1f);
            var bedFrame = new Mesh399(1f); var sheet = new Mesh399(1f); var blanket = new Mesh399(1f); var lamp = new Mesh399(1f); var strip = new Mesh399(1f);
            var random = new System.Random(3);
            int rooms = 0;
            float z0 = near + 3.2f;
            foreach (float c in new[] { -14.7f, -4.9f, 4.9f, 14.7f })
            {
                walls.Box(P(c, (drop + wallTop) * 0.5f, z0 + rows * 0.5f * depth), new Vector3(0.12f, wallTop - drop, rows * depth)); // the shared back wall
                for (int k = 0; k <= rows; k++) walls.Box(P(c, (drop + wallTop) * 0.5f, z0 + k * depth), new Vector3(2f * wide, wallTop - drop, 0.1f));
                foreach (float s in new[] { -1f, 1f })
                {
                    float fx = c + s * wide; // the front
                    walls.Box(P(fx, drop + 0.45f, z0 + rows * 0.5f * depth), new Vector3(0.1f, 0.9f, rows * depth));
                    float rx0 = Mathf.Min(c, fx), rx1 = Mathf.Max(c, fx);
                    glass.Quad(P(rx0, drop + 0.005f, z0), P(rx1, drop + 0.005f, z0), P(rx1, drop + 0.005f, z0 + rows * depth), P(rx0, drop + 0.005f, z0 + rows * depth), Vector3.up);
                    frames.Box(P(fx, wallTop - 0.05f, z0 + rows * 0.5f * depth), new Vector3(0.12f, 0.1f, rows * depth));
                    for (int k = 0; k < rows; k++)
                    {
                        float rz = z0 + (k + 0.5f) * depth;
                        frames.Box(P(fx, (drop + 0.9f + wallTop) * 0.5f, z0 + k * depth), new Vector3(0.08f, wallTop - drop - 0.9f, 0.08f));
                        // The bed, its head at the back wall.
                        float bx = c + s * 1.2f;
                        bedFrame.Box(P(bx, drop + 0.3f, rz), new Vector3(2.0f, 0.08f, 0.95f));
                        foreach (float e in new[] { -1f, 1f }) bedFrame.Box(P(c + s * (0.2f + (e > 0 ? 1.95f : 0f)), drop + 0.45f, rz), new Vector3(0.05f, 0.9f, 0.95f));
                        sheet.Box(P(bx, drop + 0.43f, rz), new Vector3(1.9f, 0.18f, 0.9f));
                        sheet.Box(P(c + s * 0.45f, drop + 0.57f, rz), new Vector3(0.35f, 0.1f, 0.6f)); // the pillow
                        if (random.Next(3) > 0) blanket.Box(P(c + s * (1.55f + 0.2f * (float)random.NextDouble()), drop + 0.54f, rz), new Vector3(0.6f, 0.06f, 0.92f));
                        bedFrame.Box(P(c + s * 0.35f, drop + 0.3f, rz + 0.75f), new Vector3(0.45f, 0.6f, 0.4f)); // the bedside cabinet
                        lamp.Box(P(c + s * 0.08f, drop + 1.7f, rz), new Vector3(0.04f, 0.12f, 0.5f)); // the bedhead lamp
                        rooms++;
                    }
                }
            }
            walls.Put(set, "W3beyond_room_walls", wallM, false);
            glass.Put(set, "W3beyond_room_floors", roomFloor, false);
            frames.Put(set, "W3beyond_frames", steel, false);
            bedFrame.Put(set, "W3beyond_beds", Act1Art.LitColour("w3beyond_bed", new Color(0.7f, 0.72f, 0.74f), 0.45f, 0.5f), false);
            sheet.Put(set, "W3beyond_sheets", Act1Art.LitColour("w3beyond_sheet", new Color(0.93f, 0.94f, 0.95f), 0.15f), false);
            blanket.Put(set, "W3beyond_blankets", Act1Art.LitColour("w3beyond_blanket", new Color(0.55f, 0.7f, 0.72f), 0.2f), false);
            lamp.Put(set, "W3beyond_lamps", Act1Art.Emissive("w3beyond_lamp", new Color(1f, 0.86f, 0.62f), 2.2f), false);
            // The ceiling strips over the aisles, and the lights of the near half (no shadows; the far rows fall into the dark).
            foreach (float x in new[] { -19.6f, -9.8f, 0f, 9.8f, 19.6f })
                for (float z = near + 2f; z < far; z += 3.2f) strip.Box(P(x, top - 0.04f, z), new Vector3(0.18f, 0.05f, 1.3f));
            strip.Put(set, "W3beyond_strips", Act1Art.Emissive("w3beyond_strip", new Color(0.95f, 0.97f, 1f), 2.6f), false);
            int n = 0;
            foreach (float z in new[] { 7f, 17f, 29f, 43f })
                foreach (float x in new[] { -9.8f, 0f, 9.8f })
                {
                    var go = new GameObject($"W3beyond_light_{n++}");
                    go.transform.SetParent(set.transform, false);
                    go.transform.position = P(x, drop + 5f, z);
                    Light l = go.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1f, 0.96f, 0.9f);
                    l.intensity = z < 20f ? 4.2f : z < 35f ? 3f : 2f;
                    l.range = 17f;
                    l.shadows = LightShadows.None;
                    l.lightmapBakeType = LightmapBakeType.Realtime;
                }
            foreach (Renderer r in set.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; // far from every probe: the ambient of the scene
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
            }

            // The shot: from the threshold to the rail, the eye on the far rows.
            var from = new GameObject("Shot_From");
            from.transform.SetParent(set.transform, false);
            from.transform.position = P(0f, 1.62f, -0.4f);
            from.transform.rotation = Quaternion.LookRotation(P(0f, -7f, 46f) - from.transform.position);
            var to = new GameObject("Shot_To");
            to.transform.SetParent(set.transform, false);
            to.transform.position = P(0f, 1.7f, 2.5f);
            to.transform.rotation = Quaternion.LookRotation(P(0f, -12f, 14f) - to.transform.position);
            set.SetActive(false);
            Debug.Log($"[Act1WardDoor] the ward beyond: {rooms} rooms, {n} lights");
            return set;
        }
    }
}
