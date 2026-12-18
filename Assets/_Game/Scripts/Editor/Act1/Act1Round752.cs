#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Editor.Demo;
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
    /// Round 752 (Bruno, 2026-12-18, CANON), in the build (Act1World, after Act1Round732.World) and on the saved scenes with no rebuild:
    /// 1. No nurse walk: the tableau of the Theater (WakeTableau, round 647) is cut. The pull is open at once after the opening. The
    ///    Theater shows the end state of the old tableau: the tray laid out, the Font turned 44 degrees, the clipboard on the table.
    /// 2. Stevens' speech (take C) plays in the guard post H3 when both guards are dead, as an audio log: subtitles over play, her feet
    ///    never stop (DemoHold.StevensSteps). His note comes at the end of the speech, not at the wake.
    /// 3. The frame of H1: her back on the backboard (the frame model moves to her, the head pads move behind her head), and three straps
    ///    round her body (the wrists, the chest, the hips), built from her body in the idle pose (she has no held pose). The T54 straps
    ///    on the steel are gone. The straps still give one by one at the presses (UprightRestraint.straps).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round752.Patch (safe to run again).
    /// </summary>
    public static class Act1Round752
    {
        public const string ArtFolder = "Assets/_Game/Art/Rooms/Act1_Round752";
        public const string FrameFbx = "Assets/_Game/Art/Shared/Props/restraint_frame/SM_Shared_restraint_frame.fbx";
        public const string StrapsGroup = "Restraint_Body_Straps";
        public const float FontTurn = 44f; // the two settings of the arms in the old tableau (2 x 22 degrees)
        public static readonly List<string> Log = new List<string>();

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Apply();
                Debug.Log($"[Act1Round752] {scene.name}:\n  " + string.Join("\n  ", Log));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>The build (Act1World.Build, after Act1Round732.World).</summary>
        public static void World(GameObject world)
        {
            Apply();
            foreach (string line in Log) Debug.Log("[Act1Round752] " + line);
        }

        public static void Apply()
        {
            Log.Clear();
            Directory.CreateDirectory(ArtFolder);
            Log.Add(Wake());
            Log.Add(Theater());
            Log.Add(Stevens());
            Log.Add(Frame());
        }

        private static IEnumerable<T> All<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        private static Room RoomOf(string id) => All<Room>().FirstOrDefault(r => r.id == id);
        private static Transform Part(Room r, string part) => r != null ? r.transform.Find(part) : null;

        private static int Drop(Transform parent, string name)
        {
            int n = 0;
            if (parent == null) return 0;
            foreach (Transform t in parent.Cast<Transform>().Where(t => t.name == name).ToList()) { Object.DestroyImmediate(t.gameObject); n++; }
            return n;
        }

        private static GameObject Fresh(Transform parent, string name)
        {
            Drop(parent, name);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        // ── 1. The wake: no tableau, the pull open at once, no note at the wake ──

        private static string Wake()
        {
            Room h1 = RoomOf("H1");
            if (h1 == null) return "wake: no H1 in this scene";
            Transform story = Part(h1, "[Story]");
            UprightRestraint frame = h1.GetComponentInChildren<UprightRestraint>(true);
            if (story == null || frame == null) return "wake: no [Story] or frame in H1";
            int tableau = Drop(story, "H1_Tableau");
            int oldSpeech = Drop(story, "H1_Stevens");
            string ready = frame.readyFlag;
            frame.readyFlag = "";
            EditorUtility.SetDirty(frame);
            int gives = 0;
            ScriptedSequence wake = story.GetComponentsInChildren<ScriptedSequence>(true).FirstOrDefault(q => q.name == "H1_Wake");
            if (wake != null)
            {
                gives = wake.steps.RemoveAll(st => st != null && st.kind == StepKind.Give && st.id == DemoItems.StevensNote().itemId);
                EditorUtility.SetDirty(wake);
            }
            return $"wake: tableau removed {tableau}, the old speech in H1 removed {oldSpeech}, the frame ready flag '{ready}' -> '' (the pull at once), the note's give at the wake removed {gives}; H1_Wake steps {(wake != null ? string.Join(",", wake.steps.Select(s => s.kind)) : "none")}";
        }

        // ── 1b. The Theater as the tableau left it ──

        /// <summary>The laid-out tray on the tray stand, the Font turned about its column, the clipboard on the foot of the table (the end state of round 647's tableau).</summary>
        private static string Theater()
        {
            Transform props = Part(RoomOf("H4"), "[Props]");
            if (props == null) return "theater: no H4 props in this scene";
            Transform tray = props.Find("Tray"), table = props.Find("Surgery_Table"), font = props.Find("Font_Machine"), drapes = props.Find("Drapes");
            if (tray == null || table == null || font == null) return $"theater: missing tray {tray != null}, table {table != null}, Font {font != null}";
            int old = Drop(props, "Tableau_Tray") + Drop(props, "Tableau_Clipboard");

            Bounds tb = Act1Audit.Bounds(tray.gameObject);
            GameObject laid = Fresh(props, "Theater_Tray_Laid");
            laid.transform.position = new Vector3(tb.center.x, tb.max.y, tb.center.z);
            Material wrap = Act1Art.LitColour("h4_sterile_wrap", new Color(0.42f, 0.62f, 0.66f), 0.15f);
            Material chrome = Act1Art.LitColour("h4_instrument_steel", new Color(0.78f, 0.8f, 0.83f), 0.85f, 1f);
            Piece(laid, "Wrap", PrimitiveType.Cube, laid.transform.position + Vector3.up * 0.002f, Quaternion.identity, new Vector3(tb.size.x * 0.92f, 0.004f, tb.size.z * 0.9f), wrap, false);
            float[] lengths = { 0.16f, 0.14f, 0.18f, 0.13f, 0.15f, 0.12f };
            for (int i = 0; i < lengths.Length; i++)
            {
                float x = Mathf.Lerp(-tb.size.x * 0.36f, tb.size.x * 0.36f, i / (lengths.Length - 1f));
                Piece(laid, $"Instrument_{i}", PrimitiveType.Cube, laid.transform.position + new Vector3(x, 0.008f, 0f), Quaternion.identity, new Vector3(0.012f, 0.008f, lengths[i]), chrome, false);
            }

            // The arms, set: the Font turns about its column once (a marker keeps a second run from turning it again).
            string turned = "already set";
            if (font.Find("Set_r752") == null)
            {
                Transform column = font.Find("Column");
                Vector3 pivot = column != null ? column.position : Act1Audit.Bounds(font.gameObject).center;
                font.RotateAround(new Vector3(pivot.x, 0f, pivot.z), Vector3.up, FontTurn);
                var mark = new GameObject("Set_r752");
                mark.transform.SetParent(font, false);
                turned = $"turned {FontTurn} degrees about {pivot:F2}";
            }

            Bounds top = Act1Audit.Bounds((drapes ?? table).gameObject);
            Vector3 restAt = new Vector3(top.max.x - 0.25f, top.max.y + 0.006f, top.min.z + 0.2f);
            GameObject clip = Fresh(props, "Theater_Clipboard");
            clip.transform.SetPositionAndRotation(restAt, Quaternion.Euler(0f, 8f, 0f));
            Material board = Act1Art.LitColour("h4_clipboard_board", new Color(0.36f, 0.24f, 0.14f), 0.3f);
            Material sheet = Act1Art.LitColour("h4_clipboard_sheet", new Color(0.92f, 0.92f, 0.9f), 0.1f);
            Piece(clip, "Board", PrimitiveType.Cube, restAt, clip.transform.rotation, new Vector3(0.23f, 0.008f, 0.32f), board, false);
            Piece(clip, "Sheet", PrimitiveType.Cube, restAt + Vector3.up * 0.005f + clip.transform.rotation * new Vector3(0f, 0f, -0.01f), clip.transform.rotation, new Vector3(0.21f, 0.002f, 0.28f), sheet, false);
            Piece(clip, "Clip", PrimitiveType.Cube, restAt + Vector3.up * 0.008f + clip.transform.rotation * new Vector3(0f, 0f, 0.14f), clip.transform.rotation, new Vector3(0.1f, 0.01f, 0.03f), chrome, false);
            return $"theater: old tableau props removed {old}; the tray laid at {laid.transform.position:F2}; the Font {turned}; the clipboard at {restAt:F2}";
        }

        private static GameObject Piece(GameObject parent, string name, PrimitiveType type, Vector3 at, Quaternion rot, Vector3 size, Material m, bool shadow = true)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            g.name = name;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent.transform, true);
            g.transform.SetPositionAndRotation(at, rot);
            g.transform.localScale = size;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        // ── 2. Stevens in the guard post H3 ──

        private static string Stevens()
        {
            Room h3 = RoomOf("H3");
            Transform story = Part(h3, "[Story]"), figures = Part(h3, "[Figures]");
            Transform guards = figures != null ? figures.Find("Group_Guards") : null;
            if (story == null || guards == null) return "stevens: no H3 story or Group_Guards in this scene";
            Drop(story, DemoHold.StevensBeat);
            ScriptedSequence seq = RoomKit.Sequence(DemoHold.StevensBeat, DemoHold.StevensDone, DemoHold.StevensSteps(guards.gameObject).ToArray());
            seq.transform.SetParent(story, true);
            seq.runOnStart = true;
            EditorUtility.SetDirty(seq);
            int guardCount = guards.GetComponentsInChildren<GlorifiedBody.Enemy.EnemySpawn>(true).Length;
            return $"stevens: {seq.name} in H3, {seq.steps.Count} steps ({string.Join(",", seq.steps.Select(s => s.kind))}), waits for {guards.name} ({guardCount} spawns), lines {string.Join(" | ", seq.steps.Where(s => s.kind == StepKind.Say).Select(s => s.id))}, no lock";
        }

        // ── 3. The frame: her back on the backboard, the straps round her body ──

        /// <summary>The band of one strap: its name, the height on her body, its width.</summary>
        private struct Band { public string name; public float y, width; }

        private const float Press = 0.005f;      // her back presses into the backboard (the board is a plane; a body against it gives a little)
        private const float Clear = 0.012f;      // a part of the frame keeps this far from her body
        private const float StrapGap = 0.005f;   // the leather on her skin
        private const float StrapThick = 0.007f;
        private const float IntoBoard = 0.03f;   // the ends of a strap go into the backboard

        private static string Frame()
        {
            Room h1 = RoomOf("H1");
            UprightRestraint restraint = h1 != null ? h1.GetComponentInChildren<UprightRestraint>(true) : null;
            if (restraint == null) return "frame: no restraint in this scene";
            Transform frame = restraint.transform;
            Transform model = frame.Find("Restraint_Model");
            GameObject her = GameObject.FindWithTag("Player");
            if (model == null || her == null) return $"frame: no model {model == null}, no Lucy {her == null}";
            Transform bodyT = model.Find("Restraint_Frame_Model");
            MeshFilter frameMf = bodyT != null ? bodyT.GetComponentInChildren<MeshFilter>(true) : null;
            Mesh source = AssetDatabase.LoadAllAssetsAtPath(FrameFbx).OfType<Mesh>().FirstOrDefault();
            if (frameMf == null || source == null) return $"frame: no frame mesh filter {frameMf == null} or source mesh {source == null}";

            // In play her controller rests on its skin: her root stands skinWidth over the floor (the round 752 test measured 0.080 m on
            // the grating at y 0). The straps and the pads are fitted to her at that height, and the hold puts her root there.
            var herBody = her.GetComponent<CharacterController>();
            Vector3 saved = her.transform.position;
            Vector3 at = saved;
            Physics.SyncTransforms();
            RaycastHit[] floorHits = Physics.RaycastAll(saved + Vector3.up * 0.5f, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.transform.root != her.transform.root).OrderBy(h => h.distance).ToArray();
            if (herBody != null && floorHits.Length > 0) at.y = floorHits[0].point.y + herBody.skinWidth;
            Vector3 b = -her.transform.forward; b.y = 0f; b.Normalize(); // behind her
            Vector3 s = Vector3.Cross(Vector3.up, b).normalized;           // across her
            float A(Vector3 p) => Vector3.Dot(p - at, b);
            float C(Vector3 p) => Vector3.Dot(p - at, s);

            her.transform.position = at;
            List<Vector3> body;
            Dictionary<HumanBodyBones, Vector3> bones;
            try { body = BodyPoints(her, out bones); }
            finally { her.transform.position = saved; }
            if (body.Count == 0) return "frame: no body points (no humanoid animator on her)";
            var grid = new BodyGrid(body, 0.02f);
            float bodyBack = body.Where(p => p.y > 0.55f && p.y < 1.40f).Max(A);
            float headBack = body.Where(p => p.y >= 1.40f).Max(A);

            // The board: the plane of the panel behind her (the median of the nearest frame point in bands of 5 cm, between the knees and the shoulders).
            Vector3[] src = source.vertices;
            List<Vector3> World(Transform t) => src.Select(v => t.TransformPoint(v)).ToList();
            List<Vector3> fw = World(frameMf.transform);
            var bandFront = new List<float>();
            for (float y = 0.45f; y < 1.3f; y += 0.05f)
            {
                var row = fw.Where(p => Mathf.Abs(p.y - y) < 0.025f && Mathf.Abs(C(p)) < 0.15f).Select(A).ToList();
                if (row.Count > 0) bandFront.Add(row.Min());
            }
            bandFront.Sort();
            float board = bandFront.Count > 0 ? bandFront[bandFront.Count / 2] : bodyBack;
            float move = board - (bodyBack - Press);
            model.position -= b * move;
            float boardNow = board - move;

            // The head pads: the parts of the frame mesh above her shoulders in front of the board go back behind her head.
            fw = World(frameMf.transform);
            List<List<int>> parts = Islands(source);
            Vector3[] moved = (Vector3[])src.Clone();
            int pads = 0;
            float padMove = 0f;
            var touching = new List<string>();
            foreach (List<int> island in parts)
            {
                var pts = island.Select(i => fw[i]).ToList();
                float minY = pts.Min(p => p.y), minA = pts.Min(A), maxA = pts.Max(A), midC = pts.Average(C);
                if (minY < at.y + 1.30f || Mathf.Abs(midC) > 0.3f) continue;
                bool pad = minA <= boardNow - 0.03f && maxA <= boardNow + 0.05f;
                // A small part at the board plane that touches her head (the top of the board at her helmet, round 752 test) goes back too.
                Vector3 size = new Vector3(pts.Max(p => p.x) - pts.Min(p => p.x), pts.Max(p => p.y) - minY, pts.Max(p => p.z) - pts.Min(p => p.z));
                bool touch = pts.Any(p => grid.Near(p, Clear));
                if (touch) touching.Add($"{island.Count} verts {size.x:0.00}x{size.y:0.00}x{size.z:0.00} m at y {minY - at.y:0.00}{(pad || size.magnitude < 0.35f ? " (moved)" : " (kept)")}");
                if (!pad && !(touch && size.magnitude < 0.35f)) continue;
                float d = Mathf.Max(0f, headBack + Clear - minA);
                while (d < 0.4f && island.Any(i => grid.Near(fw[i] + b * d, Clear))) d += 0.005f;
                Vector3 local = frameMf.transform.InverseTransformVector(b * d);
                foreach (int i in island) moved[i] = src[i] + local;
                pads++;
                padMove = Mathf.Max(padMove, d);
            }
            if (pads == 0)
            {
                // The pads are welded to the frame: move their own vertices (above her shoulders, in front of the board, between the posts).
                var region = Enumerable.Range(0, src.Length).Where(i => fw[i].y > at.y + 1.33f && A(fw[i]) < boardNow - 0.02f && Mathf.Abs(C(fw[i])) < 0.3f).ToList();
                if (region.Count > 0)
                {
                    float d = Mathf.Max(0f, headBack + Clear - region.Min(i => A(fw[i])));
                    while (d < 0.4f && region.Any(i => grid.Near(fw[i] + b * d, Clear))) d += 0.005f;
                    Vector3 local = frameMf.transform.InverseTransformVector(b * d);
                    foreach (int i in region) moved[i] = src[i] + local;
                    pads = -region.Count;
                    padMove = d;
                }
            }
            Mesh mesh = Object.Instantiate(source);
            mesh.name = "SM_H1_restraint_frame_r752";
            mesh.vertices = moved;
            mesh.RecalculateBounds();
            frameMf.sharedMesh = SaveMesh(mesh, ArtFolder + "/SM_H1_restraint_frame_r752.asset");
            EditorUtility.SetDirty(frameMf);
            fw = moved.Select(v => frameMf.transform.TransformPoint(v)).ToList();
            int frameTouch = fw.Count(p => grid.Near(p, 0.005f));

            // The cage over the Crown: lifted until it clears her head. The drain line: out to her side until it clears her arm.
            Transform cage = model.Find("Restraint_Cage_Pivot");
            float lift = 0f;
            if (cage != null)
            {
                List<Vector3> cv = Verts(cage);
                while (lift < 0.2f && cv.Any(p => grid.Near(p + Vector3.up * lift, Clear))) lift += 0.005f;
                cage.position += Vector3.up * lift;
            }
            Transform drain = model.Find("Restraint_Drain_Model");
            float aside = 0f;
            if (drain != null)
            {
                List<Vector3> dv = Verts(drain);
                float side = Mathf.Sign(dv.Average(C));
                while (aside < 0.3f && dv.Any(p => grid.Near(p + s * side * aside, Clear))) aside += 0.005f;
                drain.position += s * side * aside;
            }

            // Her place: the frame puts her root here when it holds her (UprightRestraint.placeHer), where the straps fit her.
            restraint.placeHer = true;
            restraint.herPlace = at;
            restraint.herYaw = her.transform.eulerAngles.y;
            // The greybox backboard's collider (its renderer is off) stays behind her capsule and its skin: a collider inside the skin
            // pushed her 1 cm off her place, out of her straps (the round 752 test, first run).
            string backCollider = "none";
            Transform greyBack = frame.Find("Frame_Back");
            var cc = her.GetComponent<CharacterController>();
            BoxCollider box = greyBack != null ? greyBack.GetComponent<BoxCollider>() : null;
            if (box != null && cc != null)
            {
                Bounds bb = box.bounds;
                float front = new[] { bb.min, bb.max }.SelectMany(p0 => new[] { new Vector3(p0.x, 0f, bb.min.z), new Vector3(p0.x, 0f, bb.max.z) }).Min(p0 => A(new Vector3(p0.x, at.y, p0.z)));
                float want = cc.radius + cc.skinWidth + 0.03f;
                if (front < want) greyBack.position += b * (want - front);
                backCollider = $"front {Mathf.Max(front, want):0.000} m behind her root (radius {cc.radius:0.00}, skin {cc.skinWidth:0.00})";
            }

            // The old T54 straps on the steel: gone.
            int oldStraps = 0;
            foreach (string n in new[] { "Restraint_Strap_Wrists", "Restraint_Strap_Chest", "Restraint_Strap_Hips" })
                foreach (Transform t in model.Cast<Transform>().Where(t => t.name == n).ToList()) { Object.DestroyImmediate(t.gameObject); oldStraps++; }

            // The straps round her body (round 752): the wrists at her hands (her arms hang at her sides: she has no held pose), the chest
            // across the upper arms, the hips at the top of the pelvis.
            float hands = (bones[HumanBodyBones.LeftHand].y + bones[HumanBodyBones.RightHand].y) * 0.5f;
            float arms = (bones[HumanBodyBones.LeftUpperArm].y + bones[HumanBodyBones.RightUpperArm].y) * 0.5f;
            Band[] bands =
            {
                new Band { name = "Wrists", y = hands + 0.06f, width = 0.05f },   // the hand bone is at the heel of the hand: the wrist is 6 cm up
                new Band { name = "Chest", y = arms + 0.02f, width = 0.06f },     // above the bust, under the shoulder caps
                new Band { name = "Hips", y = bones[HumanBodyBones.Hips].y + 0.085f, width = 0.065f },
            };
            GameObject group = Fresh(frame, StrapsGroup);
            Material leather = Act1Art.LitColour("h1_strap_leather", new Color(0.075f, 0.052f, 0.04f), 0.32f);
            Material steel = Act1Art.LitColour("h1_strap_buckle", new Color(0.62f, 0.62f, 0.64f), 0.75f, 1f);
            var straps = new List<GameObject>();
            var report = new List<string>();
            foreach (Band band in bands)
            {
                GameObject strap = Strap(group.transform, band, body, at, b, s, boardNow, leather, steel, out string line);
                if (strap != null) straps.Add(strap);
                report.Add(line);
            }
            if (straps.Count == bands.Length)
            {
                restraint.straps = straps.ToArray();
                EditorUtility.SetDirty(restraint);
            }
            return $"frame: her back {bodyBack:0.000} m and head {headBack:0.000} m behind her root; the board was {board:0.000} m behind, moved {move:0.000} m to her (now {boardNow:0.000}); "
                + $"her place {at:F3} (in the scene {saved:F3}) yaw {restraint.herYaw:0}; the greybox back collider {backCollider}; head pads {pads} moved {padMove:0.000} m back (parts at her head: {(touching.Count == 0 ? "none" : string.Join("; ", touching))}); frame points within 5 mm of her {frameTouch}; cage lifted {lift:0.000} m; drain {aside:0.000} m aside; old T54 straps removed {oldStraps}; "
                + $"straps {straps.Count}: {string.Join("; ", report)}";
        }

        private static List<Vector3> Verts(Transform root)
        {
            var list = new List<Vector3>();
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) list.AddRange(mf.sharedMesh.vertices.Select(v => mf.transform.TransformPoint(v)));
            return list;
        }

        /// <summary>
        /// Her skin in the idle pose: a copy of her model plays its controller 6 s in edit mode and its skinned meshes are baked every 0.25 s
        /// (the idle sways a few centimetres: the union keeps every strap off her skin). The bones: their mean place.
        /// </summary>
        public static List<Vector3> BodyPoints(GameObject her, out Dictionary<HumanBodyBones, Vector3> bones)
        {
            bones = new Dictionary<HumanBodyBones, Vector3>();
            var pts = new List<Vector3>();
            Animator anim = her.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a.isHuman);
            if (anim == null) return pts;
            GameObject copy = Object.Instantiate(anim.gameObject, anim.transform.parent);
            copy.transform.SetLocalPositionAndRotation(anim.transform.localPosition, anim.transform.localRotation);
            copy.transform.localScale = anim.transform.localScale;
            try
            {
                Animator a = copy.GetComponent<Animator>();
                a.applyRootMotion = false;
                a.Rebind();
                a.Update(0f);
                var sums = new Dictionary<HumanBodyBones, (Vector3 sum, int n)>();
                for (int step = 0; step <= 24; step++)
                {
                    if (step > 0) a.Update(0.25f);
                    foreach (HumanBodyBones hb in new[] { HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.Head })
                    {
                        Transform t = a.GetBoneTransform(hb);
                        if (t == null) continue;
                        sums.TryGetValue(hb, out var cur);
                        sums[hb] = (cur.sum + t.position, cur.n + 1);
                    }
                    foreach (SkinnedMeshRenderer smr in copy.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        if (!smr.gameObject.activeInHierarchy || smr.sharedMesh == null) continue;
                        var m = new Mesh();
                        smr.BakeMesh(m, true);
                        Matrix4x4 w = smr.transform.localToWorldMatrix;
                        Vector3[] v = m.vertices;
                        for (int i = 0; i < v.Length; i += step == 0 ? 1 : 2) pts.Add(w.MultiplyPoint3x4(v[i]));
                        Object.DestroyImmediate(m);
                    }
                }
                foreach (var kv in sums) bones[kv.Key] = kv.Value.sum / kv.Value.n;
            }
            finally { Object.DestroyImmediate(copy); }
            return pts;
        }

        /// <summary>The connected parts of a mesh (triangles that share a vertex place, welded at 1 mm).</summary>
        private static List<List<int>> Islands(Mesh mesh)
        {
            Vector3[] v = mesh.vertices;
            int[] parent = Enumerable.Range(0, v.Length).ToArray();
            int Find(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
            void Join(int i, int j) { i = Find(i); j = Find(j); if (i != j) parent[i] = j; }
            var weld = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                var key = Vector3Int.RoundToInt(v[i] * 1000f);
                if (weld.TryGetValue(key, out int j)) Join(i, j); else weld[key] = i;
            }
            int[] tris = mesh.triangles;
            for (int t = 0; t < tris.Length; t += 3) { Join(tris[t], tris[t + 1]); Join(tris[t], tris[t + 2]); }
            return Enumerable.Range(0, v.Length).GroupBy(Find).Select(g => g.ToList()).ToList();
        }

        private static Mesh SaveMesh(Mesh mesh, string path)
        {
            // Readable: the play-mode tests measure the board and the straps from these meshes.
            var so = new SerializedObject(mesh);
            SerializedProperty readable = so.FindProperty("m_IsReadable");
            if (readable != null) { readable.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
            Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, old);
            old.name = Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(old);
            Object.DestroyImmediate(mesh);
            return old;
        }

        /// <summary>Her skin points in cells: is any point near this place?</summary>
        private sealed class BodyGrid
        {
            private readonly Dictionary<Vector3Int, List<Vector3>> cells = new Dictionary<Vector3Int, List<Vector3>>();
            private readonly float size;
            public BodyGrid(IEnumerable<Vector3> points, float cell)
            {
                size = cell;
                foreach (Vector3 p in points)
                {
                    Vector3Int k = Key(p);
                    if (!cells.TryGetValue(k, out var l)) cells[k] = l = new List<Vector3>();
                    l.Add(p);
                }
            }
            private Vector3Int Key(Vector3 p) => Vector3Int.FloorToInt(p / size);
            public bool Near(Vector3 p, float r)
            {
                Vector3Int k = Key(p);
                float r2 = r * r;
                for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
                    if (cells.TryGetValue(k + new Vector3Int(x, y, z), out var l))
                        foreach (Vector3 q in l) if ((q - p).sqrMagnitude < r2) return true;
                return false;
            }
        }

        /// <summary>
        /// One strap: the taut band round her front at the height of the band (the convex hull of her body slice, as a pulled strap lies),
        /// from the backboard at one side round her front to the backboard at the other side, the ends 3 cm into the board. Dark leather,
        /// a steel buckle on her front left. The mesh is saved as an asset (SM_H1_strap_NAME).
        /// </summary>
        private static GameObject Strap(Transform group, Band band, List<Vector3> body, Vector3 at, Vector3 b, Vector3 s, float board, Material leather, Material steel, out string line)
        {
            float half = band.width * 0.5f + 0.01f;
            var slice = body.Where(p => Mathf.Abs(p.y - band.y) <= half).Select(p => new Vector2(Vector3.Dot(p - at, b), Vector3.Dot(p - at, s))).ToList();
            if (slice.Count < 10) { line = $"{band.name}: no body at {band.y:0.00} m"; return null; }
            List<Vector2> hull = Hull(slice);
            // The front arc: the hull points well in front of the board, in hull order (a convex hull cut by a line is one run).
            // The front arc: the hull from her one side (the point farthest out) round her front to her other side. From each side point the
            // strap goes straight back into the board: the side points are the widest, so the band never cuts into her.
            int n = hull.Count, iL = 0, iR = 0;
            for (int i = 1; i < n; i++) { if (hull[i].y < hull[iL].y) iL = i; if (hull[i].y > hull[iR].y) iR = i; }
            List<Vector2> Chain(int from, int to) { var c = new List<Vector2>(); for (int i = from; ; i = (i + 1) % n) { c.Add(hull[i]); if (i == to) break; } return c; }
            List<Vector2> one = Chain(iL, iR), other = Chain(iR, iL);
            other.Reverse();
            List<Vector2> arc = one.Min(p => p.x) <= other.Min(p => p.x) ? one : other;
            if (arc.Count < 2 || arc.Min(p => p.x) > board - 0.05f) { line = $"{band.name}: the slice is not in front of the board"; return null; }
            // Weld points closer than 8 mm.
            var path = new List<Vector2>();
            foreach (Vector2 p in arc) if (path.Count == 0 || (p - path[path.Count - 1]).magnitude > 0.008f) path.Add(p);
            // The ends into the board, straight back.
            path.Insert(0, new Vector2(board + IntoBoard, path[0].y));
            path.Add(new Vector2(board + IntoBoard, path[path.Count - 1].y));
            Vector2 centre = new Vector2(slice.Average(p => p.x), slice.Average(p => p.y));

            // The band: the inner face on the hull 4 mm out, the outer face 7 mm further, the top and the bottom.
            var nrm = new Vector2[path.Count];
            for (int i = 0; i < path.Count; i++)
            {
                Vector2 t = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector2 o = new Vector2(t.y, -t.x);
                Vector2 mid = path[i];
                if (Vector2.Dot(o, mid - centre) < 0f) o = -o;
                nrm[i] = o;
            }
            Vector3 W(Vector2 p, float y) => at + b * p.x + s * p.y + Vector3.up * (y - at.y);
            Vector3 N(Vector2 o) => (b * o.x + s * o.y).normalized;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            float lo = band.y - band.width * 0.5f, hi = band.y + band.width * 0.5f;
            var len = new float[path.Count];
            for (int i = 1; i < path.Count; i++) len[i] = len[i - 1] + (path[i] - path[i - 1]).magnitude;
            void Face(System.Func<int, Vector3> a0, System.Func<int, Vector3> a1, System.Func<int, Vector3> normal)
            {
                int first = verts.Count;
                for (int i = 0; i < path.Count; i++)
                {
                    verts.Add(a0(i)); verts.Add(a1(i));
                    norms.Add(normal(i)); norms.Add(normal(i));
                    uvs.Add(new Vector2(len[i] / band.width, 0f)); uvs.Add(new Vector2(len[i] / band.width, 1f));
                }
                for (int i = 0; i < path.Count - 1; i++)
                {
                    int q = first + i * 2;
                    int[] quad = { q, q + 1, q + 3, q, q + 3, q + 2 };
                    Vector3 face = Vector3.Cross(verts[quad[1]] - verts[quad[0]], verts[quad[2]] - verts[quad[0]]);
                    if (Vector3.Dot(face, normal(i) + normal(i + 1)) < 0f) quad = new[] { q, q + 3, q + 1, q, q + 2, q + 3 };
                    tris.AddRange(quad);
                }
            }
            Vector3 In(int i, float y) => W(path[i] + nrm[i] * StrapGap, y);
            Vector3 Out(int i, float y) => W(path[i] + nrm[i] * (StrapGap + StrapThick), y);
            Face(i => Out(i, lo), i => Out(i, hi), i => N(nrm[i]));
            Face(i => In(i, lo), i => In(i, hi), i => -N(nrm[i]));
            Face(i => In(i, hi), i => Out(i, hi), i => Vector3.up);
            Face(i => In(i, lo), i => Out(i, lo), i => Vector3.down);
            var mesh = new Mesh { name = "SM_H1_strap_" + band.name.ToLowerInvariant() };
            var strap = new GameObject("Strap_Body_" + band.name);
            strap.transform.SetParent(group, false);
            mesh.SetVertices(verts.Select(v => strap.transform.InverseTransformPoint(v)).ToList());
            mesh.SetNormals(norms.Select(v => strap.transform.InverseTransformDirection(v)).ToList());
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh = SaveMesh(mesh, $"{ArtFolder}/SM_H1_strap_{band.name.ToLowerInvariant()}.asset");

            strap.AddComponent<MeshFilter>().sharedMesh = mesh;
            strap.AddComponent<MeshRenderer>().sharedMaterial = leather;

            // The buckle: a steel frame on the band, at 40 percent of its length (her front, to one side), 3 mm off the leather.
            float want = len[len.Length - 1] * 0.4f;
            int k0 = 1;
            while (k0 < path.Count - 1 && len[k0] < want) k0++;
            Vector2 bp = Vector2.Lerp(path[k0 - 1], path[k0], Mathf.InverseLerp(len[k0 - 1], len[k0], want));
            Vector2 bn = Vector2.Lerp(nrm[k0 - 1], nrm[k0], 0.5f).normalized;
            Vector3 face3 = N(bn), along = Vector3.Cross(Vector3.up, face3).normalized;
            Vector3 centreW = W(bp + bn * (StrapGap + StrapThick + 0.003f), band.y);
            GameObject buckle = new GameObject("Buckle");
            buckle.transform.SetParent(strap.transform, true);
            buckle.transform.SetPositionAndRotation(centreW, Quaternion.LookRotation(face3, Vector3.up));
            float bw = 0.045f, bh = band.width + 0.012f, bar = 0.006f, depth = 0.005f;
            Piece(buckle, "Bar_Top", PrimitiveType.Cube, centreW + Vector3.up * (bh - bar) * 0.5f, buckle.transform.rotation, new Vector3(bw, bar, depth), steel);
            Piece(buckle, "Bar_Bottom", PrimitiveType.Cube, centreW - Vector3.up * (bh - bar) * 0.5f, buckle.transform.rotation, new Vector3(bw, bar, depth), steel);
            Piece(buckle, "Bar_Left", PrimitiveType.Cube, centreW - along * (bw - bar) * 0.5f, buckle.transform.rotation, new Vector3(bar, bh, depth), steel);
            Piece(buckle, "Bar_Right", PrimitiveType.Cube, centreW + along * (bw - bar) * 0.5f, buckle.transform.rotation, new Vector3(bar, bh, depth), steel);
            Piece(buckle, "Prong", PrimitiveType.Cube, centreW, buckle.transform.rotation, new Vector3(bar * 0.6f, bh * 0.9f, depth * 0.6f), steel);

            float frontMost = path.Min(p => p.x), wide = path.Max(p => p.y) - path.Min(p => p.y);
            line = $"{band.name} at {band.y:0.000} m ({band.width * 100f:0} cm wide): {len[len.Length - 1]:0.00} m long, {path.Count} points, {wide:0.00} m across her, front {-frontMost:0.000} m before her root";
            return strap;
        }

        /// <summary>The convex hull of 2D points (monotone chain), counter-clockwise.</summary>
        private static List<Vector2> Hull(List<Vector2> pts)
        {
            var p = pts.Distinct().OrderBy(q => q.x).ThenBy(q => q.y).ToList();
            if (p.Count < 3) return p;
            float Cross(Vector2 o, Vector2 a, Vector2 c) => (a.x - o.x) * (c.y - o.y) - (a.y - o.y) * (c.x - o.x);
            var h = new Vector2[p.Count * 2];
            int k = 0;
            for (int i = 0; i < p.Count; i++) { while (k >= 2 && Cross(h[k - 2], h[k - 1], p[i]) <= 0f) k--; h[k++] = p[i]; }
            for (int i = p.Count - 2, t = k + 1; i >= 0; i--) { while (k >= t && Cross(h[k - 2], h[k - 1], p[i]) <= 0f) k--; h[k++] = p[i]; }
            return h.Take(k - 1).ToList();
        }
    }
}
#endif
