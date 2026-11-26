#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rooms;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The growth of the brain room B1 (rounds 301, 303, 304 and 321; Bruno: "I want to have the impression that this is an out of control
    /// growth"; "it looks awesome"; "not into blender, unity"). The Blender model of production/tests/T_r301_b1_growth (s7_export.py):
    /// the growth mesh with its four map sets, the leaf of the exit, the steel (columns, beams, the door frame, the L6 stand), the tubes,
    /// a collision mesh and the markers of the gameplay places, in the room's own metres (x east and z north from the south-west corner
    /// of the room's rect, y up from its floor). Act1World builds it into B1 every time (Build), after the art and before the camera passes.
    /// The old flat brain faces are gone: the room's own shell is the concrete behind the growth (Act1Art.LookOf), seen only where the
    /// growth leaves a hole.
    /// </summary>
    public static class Act1Growth
    {
        public const string RoomId = "B1";
        public const string Folder = "Assets/_Game/Art/Rooms/B1/Growth";
        public const string TextureFolder = Folder + "/Textures";
        public const string ModelPath = Folder + "/B1_Growth.fbx";

        /// <summary>The four parts of the growth mesh, one material and one map set each (T_B1_Growth_&lt;part&gt;_&lt;map&gt;.png).</summary>
        public static readonly string[] Parts = { "Floor", "LongWalls", "EndWalls", "Ceiling" };

        // The gameplay places of the Blender model (fields.py), in the room's own metres.
        /// <summary>The six work lights on their stands (round 303, PROPOSED): the stand's place, the head 0.35 m toward the room (b1scene.tripod_heads).</summary>
        private static readonly Vector2[] Tripods = { new Vector2(1.45f, 4f), new Vector2(1.45f, 8f), new Vector2(16.55f, 4f), new Vector2(16.55f, 8f), new Vector2(4.2f, 10.75f), new Vector2(15.4f, 10.75f) };
        /// <summary>The middle of the tilted plate of the L6 stand (it leans back 20 degrees), and the two posts.</summary>
        private static readonly Vector3 L6Plate = new Vector3(13f, 1.2f, 11.45f);
        private const float L6Tilt = 20f;
        /// <summary>The camera of the south half (round 303, PROPOSED): moved from x 0.7 so the west wall can bulge.</summary>
        private static readonly Vector3 Add0At = new Vector3(1.8f, 3.4f, 9.7f), Add0Forward = new Vector3(0.78f, -0.253f, -0.572f);
        private const float Add0Fov = 84f;
        /// <summary>The zone of that camera, as the coverage rule made it (Zone_B1_add0 of 846e2ca): the south half of the room.</summary>
        private static readonly Vector3 Add0ZoneMin = new Vector3(0.35f, 0f, 0.35f), Add0ZoneMax = new Vector3(17.7f, 3f, 6.85f);
        /// <summary>The doorway to B2 in the north wall (x0, x1, top).</summary>
        private const float DoorX0 = 8.1f, DoorX1 = 9.9f, DoorTop = 2.4f;
        /// <summary>The lamps of the room's grid hang this far under the growth of the ceiling (as in the approved Blender sheet).</summary>
        private const float LampDrop = 0.25f;

        /// <summary>
        /// Builds the growth into B1 at its place now (the plan place, before the move under the stair). Returns the lines of what it did.
        /// </summary>
        public static List<string> Build(Dictionary<string, DemoRoom> rooms)
        {
            var log = new List<string>();
            if (!rooms.TryGetValue(RoomId, out DemoRoom r)) return log;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) { Debug.LogError("[Act1Growth] no model " + ModelPath); return log; }
            Transform root = r.Root.transform;
            Vector3 corner = root.TransformPoint(new Vector3(r.Spec.X0, 0f, r.Spec.Z0));

            var old = r.Room.transform.Find("[Growth]");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var growth = (GameObject)Object.Instantiate(model);
            growth.name = "[Growth]";
            growth.transform.SetParent(r.Room.transform, true);
            // The import turns the model half a turn about y (s7_export.py: forward +Z; the markers land at minus x and minus z): the root turns
            // it back, so the room's own metres come out (M_Origin_SW at the corner, M_Corner_NE_Top at 18, 6, 12; checked below).
            growth.transform.SetPositionAndRotation(corner, Quaternion.Euler(0f, 180f, 0f));
            growth.transform.localScale = Vector3.one;

            // The markers: the import's axes and scale, and the gameplay places of the model against the room's own.
            Dictionary<string, Vector3> markers = growth.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("M_")).ToDictionary(t => t.name, t => t.position - corner);
            void Expect(string marker, Vector3 local, float tolerance, bool error)
            {
                if (!markers.TryGetValue(marker, out Vector3 at)) { log.Add($"{marker}: not in the model"); return; }
                float d = Vector3.Distance(at, local);
                string line = $"{marker}: model {at.x:0.00} {at.y:0.00} {at.z:0.00}, room {local.x:0.00} {local.y:0.00} {local.z:0.00}, {d:0.00} m apart";
                log.Add(line);
                if (d > tolerance && error) Debug.LogError("[Act1Growth] the import is off: " + line);
            }
            Expect("M_Origin_SW", Vector3.zero, 0.02f, true);
            Expect("M_Corner_NE_Top", new Vector3(18f, 6f, 12f), 0.02f, true);
            for (int i = 0; i < 6; i++)
            {
                Transform mouth = r.Props.transform.Find("Grabber_Mouth_" + i);
                if (mouth != null) Expect("M_Grabber_Mouth_" + i, mouth.position - corner, 0.05f, false);
            }
            Transform brain = r.Props.transform.Find("The_Brain");
            if (brain != null)
            {
                Expect("M_The_Brain", brain.position - corner, 0.05f, false);
                // The brain is the growth round its eye now: its box (its life, its lock, its collider) stays, and no longer draws. Its flat
                // face 0.15 m from the lens of the eye filled the turned frames of the eye with a dark plate.
                Renderer br = brain.GetComponent<Renderer>();
                if (br != null) { br.enabled = false; log.Add("The_Brain: its box draws no more (its Health, lock and collider stay)"); }
            }
            Transform leafBox = r.Props.transform.Find("Exit_Leaf");
            if (leafBox != null) Expect("M_Exit_Leaf", leafBox.position - corner, 0.05f, false);
            foreach (FixedCamera fc in r.Root.GetComponentsInChildren<FixedCamera>(true))
            {
                string key = "M_" + fc.name;
                if (markers.ContainsKey(key)) Expect(key, fc.transform.position - corner, 0.05f, false);
            }
            foreach (Transform t in growth.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("M_")).ToList()) Object.DestroyImmediate(t.gameObject);

            // The growth mesh: it renders, with no collider.
            GameObject skin = growth.transform.Find("B1_Growth").gameObject;
            MeshRenderer skinRenderer = skin.GetComponent<MeshRenderer>();
            skinRenderer.sharedMaterials = skinRenderer.sharedMaterials.Select(m => GrowthMaterial(PartOf(m))).ToArray();
            skinRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            foreach (Collider c in skin.GetComponents<Collider>()) Object.DestroyImmediate(c);
            skin.isStatic = true;
            Mesh skinMesh = skin.GetComponent<MeshFilter>().sharedMesh;
            log.Add($"B1_Growth: {skinMesh.triangles.Length / 3} triangles, {skinMesh.vertexCount} vertices, {skinMesh.subMeshCount} parts ({string.Join(", ", skinRenderer.sharedMaterials.Select(m => m.name))}), tangents {(skinMesh.tangents.Length > 0 ? "yes" : "NO")}");

            // The collision mesh: the floor (and the walls and the ceiling) she walks on and the NavMesh bakes over. It does not render.
            GameObject col = growth.transform.Find("B1_Collision").gameObject;
            Mesh colMesh = col.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(col.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(col.GetComponent<MeshFilter>());
            colMesh = OpenDoorway(colMesh, corner, col.transform, log);
            MeshCollider mc = col.AddComponent<MeshCollider>();
            mc.sharedMesh = colMesh;
            mc.convex = false;
            col.AddComponent<RaisedFloor>();
            col.layer = LayerMask.NameToLayer("Default");
            col.isStatic = true;
            col.name = "B1_Growth_Collision";
            log.Add($"B1_Collision: {colMesh.triangles.Length / 3} triangles, a MeshCollider (RaisedFloor), no renderer");

            // A collider on the drawn mesh, only for this build: the floor and ceiling heights of the props that stand on it.
            var probe = new GameObject("[GrowthProbe]") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            probe.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            probe.transform.localScale = skin.transform.lossyScale;
            MeshCollider skinCollider = probe.AddComponent<MeshCollider>();
            skinCollider.sharedMesh = skinMesh;
            Physics.SyncTransforms();
            try
            {
                // The leaf of the exit: it goes with the leaf box when the brain dies (BrainFight.exitLeaf). The box keeps its collider and its
                // NavMesh carve, and no longer draws.
                Transform leaf = growth.transform.Find("B1_ExitLeaf");
                if (leaf != null && leafBox != null)
                {
                    leaf.SetParent(leafBox, true);
                    leaf.gameObject.isStatic = false;
                    MeshRenderer lr = leaf.GetComponent<MeshRenderer>();
                    lr.sharedMaterials = lr.sharedMaterials.Select(m => GrowthMaterial(PartOf(m))).ToArray();
                    foreach (Collider c in leaf.GetComponents<Collider>()) Object.DestroyImmediate(c);
                    leafBox.GetComponent<Renderer>().enabled = false;
                    log.Add("B1_ExitLeaf: under Exit_Leaf (it goes at the brain's death), the leaf box draws no more");
                }

                // The steel and the tubes.
                Transform steel = growth.transform.Find("B1_Steel");
                if (steel != null)
                {
                    steel.GetComponent<MeshRenderer>().sharedMaterial = Act1Art.Surface("painted_steel", RoomId, new Color(0.55f, 0.57f, 0.6f), null, "growth");
                    steel.gameObject.isStatic = true;
                }
                Transform tubes = growth.transform.Find("B1_Tubes");
                if (tubes != null)
                {
                    tubes.GetComponent<MeshRenderer>().sharedMaterial = Act1Art.LitColour("b1_growth_tube", new Color(0.8f, 0.82f, 0.85f), 0.8f);
                    tubes.gameObject.isStatic = true;
                }

                // The L6 stand stands on the growth floor: the label on its plate.
                LabelOnStand(r, steel, corner, skinCollider, log);

                // Lucy's entry on the growth floor.
                Transform entry = r.Room.transform.Find(DemoBrain.EntryB1);
                if (entry != null)
                {
                    float y = FloorAt(skinCollider, entry.position);
                    Vector3 before = entry.position;
                    entry.position = new Vector3(before.x, y + 0.05f, before.z);
                    log.Add($"Entry_B1: on the growth floor, {before.y:0.00} to {entry.position.y:0.00} m");
                }

                // The work lights on their stands (the stock work_light), on the growth floor; the fight's lamp faces and glows on their heads.
                WorkLights(r, corner, skinCollider, log);

                // The lamps of the room's grid hang under the growth of the ceiling.
                Transform lights = r.Root.transform.Find("[Lights]");
                if (lights != null)
                    foreach (Transform lamp in lights.Cast<Transform>().Where(t => t.name.StartsWith("Lamp_" + RoomId + "_")).ToList())
                    {
                        float under = CeilingAt(skinCollider, lamp.position, corner.y + 6f);
                        float y = Mathf.Min(lamp.position.y, under - LampDrop);
                        log.Add($"{lamp.name}: {lamp.position.y - corner.y:0.00} to {y - corner.y:0.00} m (the growth of the ceiling at {under - corner.y:0.00} m), its panel hidden");
                        lamp.position = new Vector3(lamp.position.x, y, lamp.position.z);
                        // Its fake bounce stays 0.7 m over the floor under it: now the growth floor (it came down with the lamp).
                        Transform bounce = lamp.Find("Bounce");
                        if (bounce != null) bounce.position = new Vector3(bounce.position.x, FloorAt(skinCollider, bounce.position) + 0.7f, bounce.position.z);
                        // The flesh hides the fixture (as in the approved Blender sheet: the light, no panel): a white panel hung under the
                        // folds read as a flat card. The housing keeps its collider; the light and its break stay.
                        foreach (Renderer lr in lamp.GetComponentsInChildren<Renderer>(true)) lr.enabled = false;
                    }

                // Anything else of the room on the old floor stands on the growth floor (no pickup under the flesh).
                foreach (Transform t in r.Props.transform.Cast<Transform>().Concat(r.Story.transform.Cast<Transform>()).ToList())
                {
                    if (t.name.StartsWith("Work_Light") || t.name.StartsWith("Grabber_Mouth") || t.name == "The_Brain" || t.name == "Exit_Leaf" || t.name == "Label_L6" || t.name == "Brain") continue;
                    Renderer[] rends = t.GetComponentsInChildren<Renderer>(true);
                    if (rends.Length == 0) continue;
                    Bounds b = rends[0].bounds;
                    foreach (Renderer x in rends) b.Encapsulate(x.bounds);
                    if (b.min.y - corner.y > 0.3f) continue;
                    float floor = FloorAt(skinCollider, b.center);
                    if (floor <= b.min.y + 0.005f) continue;
                    t.position += Vector3.up * (floor - b.min.y);
                    log.Add($"{t.name}: raised {floor - b.min.y:0.00} m onto the growth floor");
                }
            }
            finally { Object.DestroyImmediate(probe); }

            // The cameras: the brain's eye turns up to EyeYaw degrees (round 321, PROPOSED); the camera of the south half at x 1.8.
            FixedCamera eye = r.Root.GetComponentsInChildren<FixedCamera>(true).FirstOrDefault(c => c.name == "Cam_B1_eye");
            if (eye != null) { eye.followMaxYaw = DemoRoom.EyeYaw; EditorUtility.SetDirty(eye); log.Add($"Cam_B1_eye: it turns up to {eye.followMaxYaw:0} degrees"); }
            Add0(r, corner, log);

            foreach (string line in log) Debug.Log("[Act1Growth] " + line);
            Act1Art.Changes.Add($"{RoomId}\t[Growth]\tthe growth of rounds 301 and 321 (B1_Growth.fbx): the flat brain faces are gone");
            return log;
        }

        /// <summary>The part of a material slot of the model (M_B1_Growth_&lt;part&gt;).</summary>
        private static string PartOf(Material m)
        {
            string n = m != null ? m.name : "";
            foreach (string p in Parts) if (n.EndsWith("_" + p) || n.Contains("_" + p + " ")) return p;
            Debug.LogError("[Act1Growth] a material slot of no part: " + n);
            return "EndWalls";
        }

        /// <summary>
        /// The URP Lit material of one part: its colour, normal, metallic-smoothness (R metal 0, A smoothness: wet is glossy) and AO maps.
        /// The height and mask maps stay out (URP Lit reads neither): they stay in the export folder of the Blender job.
        /// </summary>
        public static Material GrowthMaterial(string part)
        {
            string path = $"{Folder}/M_B1_Growth_{part}.mat";
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = lit;
            m.shaderKeywords = new string[0];
            Texture2D Map(string map)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/T_B1_Growth_{part}_{map}.png");
                if (t == null) Debug.LogError($"[Act1Growth] no map T_B1_Growth_{part}_{map}.png");
                return t;
            }
            m.SetFloat("_WorkflowMode", 1f);
            m.SetTexture("_BaseMap", Map("BaseColor"));
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_MetallicGlossMap", Map("MetallicSmoothness"));
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Metallic", 1f);
            m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.SetTexture("_BumpMap", Map("Normal"));
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_OcclusionMap", Map("AO"));
            m.SetFloat("_OcclusionStrength", 1f);
            m.EnableKeyword("_OCCLUSIONMAP");
            m.SetFloat("_EnvironmentReflections", 1f);
            m.SetFloat("_SpecularHighlights", 1f);
            m.SetFloat("_ReceiveShadows", 1f);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The collision mesh is the growth's macro shape, and it may close the doorway to B2 with the leaf's bulge. Its faces in the doorway
        /// go (the leaf box blocks it until the brain dies), as a mesh asset of this scene (Act1Details.MeshFolder).
        /// </summary>
        private static Mesh OpenDoorway(Mesh mesh, Vector3 corner, Transform t, List<string> log)
        {
            Vector3[] v = mesh.vertices;
            int[] tris = mesh.triangles;
            var keep = new List<int>(tris.Length);
            int cut = 0;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 c = (t.TransformPoint(v[tris[i]]) + t.TransformPoint(v[tris[i + 1]]) + t.TransformPoint(v[tris[i + 2]])) / 3f - corner;
                bool inDoor = c.x > DoorX0 && c.x < DoorX1 && c.y < DoorTop && c.z > 11.2f;
                if (inDoor) { cut++; continue; }
                keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
            }
            log.Add($"B1_Collision: {cut} faces in the doorway to B2 cut out");
            if (cut == 0) return mesh;
            var open = new Mesh { name = "SM_B1_Growth_Collision_open", indexFormat = v.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            open.vertices = v;
            open.triangles = keep.ToArray();
            open.RecalculateNormals();
            open.RecalculateBounds();
            Directory.CreateDirectory(Act1Details.MeshFolder);
            string path = $"{Act1Details.MeshFolder}/SM_B1_Growth_Collision_open.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(open, path);
            return open;
        }

        /// <summary>The lowest face that looks up under a point (the growth floor, not a bulge of the wall over it), in world metres.</summary>
        public static float FloorAt(Collider skin, Vector3 at)
        {
            float top = at.y + 2.6f, floor = float.NaN;
            Vector3 from = new Vector3(at.x, top, at.z);
            for (int k = 0; k < 8; k++)
            {
                if (!skin.Raycast(new Ray(from, Vector3.down), out RaycastHit hit, 6f)) break;
                if (hit.normal.y > 0f) floor = hit.point.y;
                from = hit.point + Vector3.down * 0.01f;
            }
            return float.IsNaN(floor) ? at.y : floor;
        }

        /// <summary>The underside of the growth of the ceiling over a point (the first face that looks down, up from 3 m), or the ceiling.</summary>
        private static float CeilingAt(Collider skin, Vector3 at, float ceiling)
        {
            Vector3 from = new Vector3(at.x, ceiling - 3f, at.z);
            for (int k = 0; k < 8; k++)
            {
                if (!skin.Raycast(new Ray(from, Vector3.up), out RaycastHit hit, 6f)) break;
                if (hit.normal.y < 0f) return hit.point.y;
                from = hit.point + Vector3.up * 0.01f;
            }
            return ceiling;
        }

        /// <summary>A point is in the flesh: a ray from it meets the inside of the growth first (with back faces on).</summary>
        private static bool InFlesh(Collider skin, Vector3 p, float clear)
        {
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            try
            {
                foreach (Vector3 d in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                {
                    if (!skin.Raycast(new Ray(p, d), out RaycastHit hit, 8f)) continue;
                    if (Vector3.Dot(hit.normal, d) > 0f) return true; // the back of a face: the point is inside
                    if (hit.distance < clear) return true;          // a face nearer than the clearance
                }
                return false;
            }
            finally { Physics.queriesHitBackfaces = backfaces; }
        }

        /// <summary>
        /// The six work lights: the stock work_light on its three legs, its feet on the growth floor (the lowest of its feet: no foot in the
        /// air), turned to the middle of the room. A head in the flesh moves the stand toward the room, 0.1 m at a time. The fight's lamp
        /// face (Work_Light_&lt;i&gt;, BrainFight.workLights) sits on the head, its glow in front.
        /// </summary>
        private static void WorkLights(DemoRoom r, Vector3 corner, Collider skin, List<string> log)
        {
            Vector3 middle = corner + new Vector3(9f, 0f, 6f);
            for (int i = 0; i < Tripods.Length; i++)
            {
                Transform face = r.Props.transform.Find("Work_Light_" + i);
                if (face == null) { log.Add($"Work_Light_{i}: not in the room"); continue; }
                Vector2 t = Tripods[i];
                Vector3 head = corner + new Vector3(t.x + (t.x < 9f ? 0.35f : -0.35f), 0f, t.y - (t.y > 10f ? 0.35f : 0f));
                Vector3 toRoom = middle - head; toRoom.y = 0f; toRoom.Normalize();
                Vector3 start = head;
                float foot = 0f;
                GameObject model = null;
                for (int step = 0; step <= 12; step++)
                {
                    Vector3 at = start + toRoom * (0.1f * step);
                    foot = FloorAt(skin, at);
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * Mathf.PI / 4f;
                        foot = Mathf.Min(foot, FloorAt(skin, at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.35f));
                    }
                    head = new Vector3(at.x, foot, at.z);
                    if (model != null) Object.DestroyImmediate(model);
                    model = Act1Details.Stock(r.Props, "work_light", $"Work_Light_{i}_Model", head, Quaternion.LookRotation(toRoom, Vector3.up), 0f);
                    if (model == null) break;
                    Bounds b = BoundsOf(model);
                    Vector3 lamp = new Vector3(head.x, b.max.y - 0.2f, head.z);
                    if (!InFlesh(skin, lamp, 0.3f)) { if (step > 0) log.Add($"Work_Light_{i}: the stand moved {0.1f * step:0.0} m toward the room (its head was in the flesh)"); break; }
                    if (step == 12) log.Add($"Work_Light_{i}: its head stays in the flesh 1.2 m in");
                }
                if (model == null) continue;
                model.isStatic = false;
                Bounds mb = BoundsOf(model);
                Vector3 front = new Vector3(head.x, mb.max.y - 0.22f, head.z) + toRoom * 0.18f;
                face.SetPositionAndRotation(front, Quaternion.LookRotation(-toRoom, Vector3.up));
                face.localScale = new Vector3(0.34f, 0.22f, 0.03f);
                Light glow = face.GetComponentInChildren<Light>(true);
                if (glow != null) glow.transform.position = front + toRoom * 0.6f;
                log.Add($"Work_Light_{i}: the stand at {head.x - corner.x:0.00} {foot - corner.y:0.00} {head.z - corner.z:0.00} (feet on the growth floor), its head at {mb.max.y - corner.y:0.00} m");
            }
        }

        private static Bounds BoundsOf(GameObject g)
        {
            Renderer[] rends = g.GetComponentsInChildren<Renderer>(true);
            Bounds b = rends.Length > 0 ? rends[0].bounds : new Bounds(g.transform.position, Vector3.zero);
            foreach (Renderer x in rends) b.Encapsulate(x.bounds);
            return b;
        }

        /// <summary>
        /// The L6 label (DEMO_PLAN: "The label on a stand, half swallowed, read") on the tilted plate of the stand of the model, its face to
        /// the room; and the stand's feet against the growth floor (logged: the stand is part of the steel mesh).
        /// </summary>
        private static void LabelOnStand(DemoRoom r, Transform steel, Vector3 corner, Collider skin, List<string> log)
        {
            Transform oldSign = r.Props.transform.Find("Label_L6");
            if (oldSign == null) { log.Add("Label_L6: not in the room"); return; }
            GlorifiedBody.Rooms.SignWords old = oldSign.GetComponent<GlorifiedBody.Rooms.SignWords>();
            string words = old != null ? old.words : "";
            int font = old != null && old.codeFontSize > 0 ? old.codeFontSize : 26;
            // The plate leans back: its face looks south and up.
            Vector3 facing = Quaternion.AngleAxis(-L6Tilt, Vector3.right) * Vector3.back;
            Vector3 at = corner + L6Plate + facing * 0.02f;
            GameObject sign = RoomKit.Sign(r.Props, "Label_L6", words, at, facing, new Vector2(0.94f, 0.54f), Mathf.Min(font, 24));
            sign.isStatic = false;
            foreach (float x in new[] { 12.62f, 13.38f })
            {
                float floor = FloorAt(skin, corner + new Vector3(x, 0f, 11.55f)) - corner.y;
                log.Add($"the L6 stand post at x {x:0.00}: the growth floor at {floor:0.00} m (the post stands from 0 m: {floor:0.00} m in the flesh)");
            }
            log.Add($"Label_L6: on the plate of the stand at {L6Plate.x:0.00} {L6Plate.y:0.00} {L6Plate.z:0.00}, leaning back {L6Tilt:0} degrees");
        }

        /// <summary>
        /// The camera of the south half of the room, at x 1.8 (round 303, PROPOSED: from x 0.7, so the west wall can bulge), with the zone
        /// the coverage rule gave it (priority 3, over the eye's zone). The frame passes and the coverage rule of the build then check it.
        /// </summary>
        private static void Add0(DemoRoom r, Vector3 corner, List<string> log)
        {
            GameObject camRoot = MenuLoopSetup.EnsureChild(r.Root, "[Cameras]");
            string name = "Cam_" + RoomId + "_add0";
            Transform old = camRoot.transform.Find(name);
            if (old != null) { r.Cameras.Remove(old.GetComponent<FixedCamera>()); Object.DestroyImmediate(old.gameObject); }
            Transform oldZone = camRoot.transform.Find("Zone_" + RoomId + "_add0");
            if (oldZone != null) Object.DestroyImmediate(oldZone.gameObject);
            Vector3 pos = corner + Add0At;
            FixedCamera fc = MenuLoopSetup.EnsureFixedCamera(camRoot, name, pos, pos + Add0Forward.normalized, Add0Fov);
            fc.transform.rotation = Quaternion.LookRotation(Add0Forward.normalized, Vector3.up);
            r.Cameras.Add(fc);
            Vector3 zMin = corner + Add0ZoneMin, zMax = corner + Add0ZoneMax;
            MenuLoopSetup.EnsureCameraZone(camRoot, "Zone_" + RoomId + "_add0", (zMin + zMax) * 0.5f, zMax - zMin, fc, 3);
            Act1Cameras.ShotPointFor(fc, r.Root);
            log.Add($"{name}: at {Add0At.x:0.00} {Add0At.y:0.00} {Add0At.z:0.00}, yaw {fc.transform.eulerAngles.y:0}, the south half of the room (priority 3)");
            // Her first step into the sector is the brain's eye (Bruno, 2026-11-08: "we're seeing it from the brain's pov"; the Act1 faults of
            // 2026-11-21, item 7): a zone of the eye over the add0 zone from Entry_B1 (9, 1.5) straight north to the eye's main zone. Its floor
            // starts 0.4 m in front of the eye: the floor under the lens (z 0.95) stays with add0, where the eye turned straight down would show
            // mostly the wall behind it.
            FixedCamera eyeCam = r.Root.GetComponentsInChildren<FixedCamera>(true).FirstOrDefault(c => c.name == "Cam_B1_eye");
            if (eyeCam != null)
            {
                Vector3 eMin = corner + EyeEntryMin, eMax = corner + EyeEntryMax;
                MenuLoopSetup.EnsureCameraZone(camRoot, "Zone_" + RoomId + "_eye_entry", (eMin + eMax) * 0.5f, eMax - eMin, eyeCam, 4);
                log.Add($"Zone_{RoomId}_eye_entry: Cam_B1_eye from {EyeEntryMin.x:0.00} {EyeEntryMin.z:0.00} to {EyeEntryMax.x:0.00} {EyeEntryMax.z:0.00} (priority 4, over add0)");
            }
        }

        /// <summary>
        /// For a scene built before the Missed fix of 2026-11-21: the add0 patches that a coverage pass laid inside the eye's entry zone go,
        /// and the entry zone stands over every zone it overlaps, as a new build makes it. Saves Act1.unity.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Growth.RaiseEyeEntry
        /// </summary>
        public static void RaiseEyeEntry()
        {
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            CameraZone entry = Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None).FirstOrDefault(q => q.name == "Zone_" + RoomId + "_eye_entry");
            if (entry == null) { Debug.LogError("[Act1Growth] no Zone_B1_eye_entry"); return; }
            // Its box as Add0 makes it now (EyeEntryMin, EyeEntryMax).
            Room b1 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(x => x.id == RoomId);
            Vector3 corner = b1.transform.position + new Vector3(b1.rect.x, 0f, b1.rect.y);
            Vector3 eMin = corner + EyeEntryMin, eMax = corner + EyeEntryMax;
            MenuLoopSetup.EnsureCameraZone(entry.transform.parent.gameObject, entry.name, (eMin + eMax) * 0.5f, eMax - eMin, entry.fixedCamera, entry.priority);
            Physics.SyncTransforms();
            Bounds eb = entry.GetComponent<BoxCollider>().bounds;
            eb.Expand(0.02f);
            foreach (CameraZone z in Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None).Where(q => q != entry && q.name.StartsWith("Zone_" + RoomId + "_add0_patch")).ToList())
            {
                Bounds zb = z.GetComponent<BoxCollider>().bounds;
                if (!eb.Contains(new Vector3(zb.min.x, eb.center.y, zb.min.z)) || !eb.Contains(new Vector3(zb.max.x, eb.center.y, zb.max.z))) continue;
                Debug.Log($"[Act1Growth] {z.name} ({z.fixedCamera?.name}, priority {z.priority}) lay inside the eye's entry zone: it goes");
                Object.DestroyImmediate(z.gameObject);
            }
            Physics.SyncTransforms();
            int priority = 4;
            foreach (CameraZone other in Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None))
            {
                BoxCollider ob = other.GetComponent<BoxCollider>();
                if (other != entry && ob != null && other.priority >= priority && ob.bounds.Intersects(entry.GetComponent<BoxCollider>().bounds)) priority = other.priority + 1;
            }
            entry.priority = priority;
            EditorUtility.SetDirty(entry);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Act1Growth] Zone_B1_eye_entry: priority {priority}; {Act1World.ScenePath} saved");
        }

        /// <summary>The zone of the brain's eye round Entry_B1 (local metres of the room, the entry at 9, 1.5; the eye at 9, 5.4, 0.8).</summary>
        /// Only the middle column in front of the eye, up to its main zone: a floor point to the side, close under the lens, turned the eye
        /// 69 degrees (yaw and pitch) and the near walls filled 40 % of its frame (the eye's limit is 35 %, Act1FrameRuleTests).
        private static readonly Vector3 EyeEntryMin = new Vector3(8.7f, 0f, 1.2f), EyeEntryMax = new Vector3(9.25f, 3f, 6.9f);

        /// <summary>
        /// A check of the model with no build: it opens Act1.unity, puts the model in B1 as Build does (not saved), and logs the markers, the
        /// heights and what else of B1 stands on its old floor. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Growth.Inspect
        /// </summary>
        public static void Inspect()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room b1 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(x => x.id == RoomId);
            Vector3 corner = b1.transform.position + new Vector3(b1.rect.x, 0f, b1.rect.y);
            Debug.Log($"[Act1Growth] B1 at {b1.transform.position}, rect {b1.rect}, corner {corner}");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var g = (GameObject)Object.Instantiate(model);
            g.transform.SetPositionAndRotation(corner, Quaternion.Euler(0f, 180f, 0f));
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
            {
                MeshFilter mf = t.GetComponent<MeshFilter>();
                MeshRenderer mr = t.GetComponent<MeshRenderer>();
                string mesh = mf != null ? $"{mf.sharedMesh.triangles.Length / 3} tris, {mf.sharedMesh.vertexCount} verts, tangents {mf.sharedMesh.tangents.Length > 0}, normals {mf.sharedMesh.normals.Length > 0}, uv {mf.sharedMesh.uv.Length > 0}, bounds {mf.sharedMesh.bounds}" : "";
                string mats = mr != null ? string.Join(", ", mr.sharedMaterials.Select(m => m != null ? m.name : "null")) : "";
                Vector3 p = t.position - corner;
                Debug.Log($"[Act1Growth] node {t.name}: local {p.x:0.000} {p.y:0.000} {p.z:0.000} rot {t.rotation.eulerAngles} scale {t.lossyScale} {mesh} {mats}");
            }
            foreach (Transform t in b1.GetComponentsInChildren<Transform>(true).Where(t => t.parent != null && (t.parent.name == "[Props]" || t.parent.name == "[Story]" || t.parent.name == "[Room]" || t.parent.name == "[Lights]" || t.parent.name == "[Cameras]")))
            {
                Vector3 p = t.position - corner;
                Debug.Log($"[Act1Growth] B1 {t.parent.name}/{t.name}: {p.x:0.00} {p.y:0.00} {p.z:0.00}");
            }
            foreach (string path in Directory.GetFiles(TextureFolder, "*.png"))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path.Replace('\\', '/'));
                TextureImporterPlatformSettings s = ti.GetPlatformTextureSettings("Standalone");
                Debug.Log($"[Act1Growth] map {Path.GetFileName(path)}: {tex.width} px, {tex.format}, type {ti.textureType}, sRGB {ti.sRGBTexture}, standalone {s.overridden} {s.format} {s.maxTextureSize}, memory {UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex) / 1048576f:0.0} MB");
            }
            Object.DestroyImmediate(g);
        }
    }

    /// <summary>
    /// The import settings of the B1 growth from the first import on (round 304, Bruno: "Yes, compress"): the colour, the AO and the
    /// metallic-smoothness maps BC7, the normal maps BC5 (normal map type), 4096 at most for now (round 306: the size pass comes later).
    /// The model in the room's own metres (s7_export.py: forward +Z, up +Y, the unit scale applied), its normals and tangents as Blender
    /// baked the maps on them, no materials of its own, readable (the build cuts the doorway out of the collision mesh).
    /// </summary>
    public sealed class B1GrowthImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Act1Growth.TextureFolder + "/") || !assetPath.EndsWith(".png")) return;
            var ti = (TextureImporter)assetImporter;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            bool normal = name.EndsWith("_Normal"), colour = name.EndsWith("_BaseColor"), gloss = name.EndsWith("_MetallicSmoothness");
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.textureShape = TextureImporterShape.Texture2D;
            ti.sRGBTexture = colour;
            ti.alphaSource = gloss ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = false;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 2048; // 2026-11-26: 4096 took 683 MB for 16 maps; a fixed camera at 1080p shows no more than 2048 across a wall (round 305)
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.crunchedCompression = false;
            ti.streamingMipmaps = true; // 2026-11-26: on. Off, every texture of the whole level stayed at full size in video memory (1477 MB of a 2 GB card): the frames went 4x slower
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Standalone",
                overridden = true,
                maxTextureSize = 2048,
                format = normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7,
                textureCompression = TextureImporterCompression.CompressedHQ,
            });
        }

        private void OnPreprocessModel()
        {
            if (assetPath != Act1Growth.ModelPath) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.Import;
            mi.isReadable = true;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.weldVertices = true;
            mi.indexFormat = ModelImporterIndexFormat.Auto;
            mi.generateSecondaryUV = false;
            mi.addCollider = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }
    }

    /// <summary>
    /// The faces of the B1 growth model look out of the room after the FBX import (the first import, runs/20261121-070533: every ray from
    /// the room down to the floor passed through it, and a ray from inside a bulge met a face): the import keeps the normals but turns the
    /// order of the corners. This puts it right on the import: the floor of the growth and its collision mesh look up into the room (else
    /// their normals and tangents turn round), and the corners of each face go round its normals. A class of its own, so the texture imports stay.
    /// </summary>
    public sealed class B1GrowthFaces : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        private void OnPostprocessModel(GameObject root)
        {
            if (assetPath != Act1Growth.ModelPath) return;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh m = mf.sharedMesh;
                if (m == null) continue;
                Vector3[] v = m.vertices, n = m.normals;
                if (n == null || n.Length != v.Length) { m.RecalculateNormals(); n = m.normals; }
                bool turned = false;
                if (mf.name == "B1_Growth" || mf.name == "B1_Collision")
                {
                    // The floor faces (their middle under 0.6 m, lying flat): their normals must look up.
                    int up = 0, down = 0;
                    for (int s = 0; s < m.subMeshCount; s++)
                    {
                        int[] t = m.GetTriangles(s);
                        for (int i = 0; i < t.Length; i += 3)
                        {
                            Vector3 c = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                            Vector3 nn = n[t[i]] + n[t[i + 1]] + n[t[i + 2]];
                            if (c.y > 0.6f || Mathf.Abs(nn.normalized.y) < 0.7f) continue;
                            if (nn.y > 0f) up++; else down++;
                        }
                    }
                    if (down > up)
                    {
                        // The whole mesh was inside out in Blender, and its maps were baked on it as it was: the normal and the tangent frame
                        // turn round together (the tangent and its sign too), so the baked folds keep their relief on the faces that look out.
                        for (int i = 0; i < n.Length; i++) n[i] = -n[i];
                        m.normals = n;
                        Vector4[] tan = m.tangents;
                        for (int i = 0; i < tan.Length; i++) tan[i] = -tan[i];
                        if (tan.Length == n.Length) m.tangents = tan;
                        turned = true;
                    }
                    Debug.Log($"[B1GrowthFaces] {mf.name}: floor normals {up} up, {down} down{(turned ? ": turned round" : "")}");
                }
                int flipped = 0, faces = 0;
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    int[] t = m.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        faces++;
                        Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                        if (Vector3.Dot(Vector3.Cross(b - a, c - a), n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) >= 0f) continue;
                        (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                        flipped++;
                    }
                    m.SetTriangles(t, s);
                }
                m.RecalculateBounds();
                Debug.Log($"[B1GrowthFaces] {mf.name}: {flipped} of {faces} faces turned to their normals");
            }
        }
    }
}
#endif
