#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The rooms below the stair in the real level (round 295, CANON: "act1 dot unity to point towards the whole level"): floor 1,
    /// sector C, the brain, the car park and the coda. Act1World builds them with the greybox room code at their plan place, then
    /// Act1Art dresses them (the T52 surfaces of the level manifest, the stock props at their true size, the lamps), then this
    /// class adds what the per-room pass cannot: the fixtures that keep working (the kitchens, the toilets), the gear panels,
    /// the sheeting, the columns, the dark room's lamps. Then the rooms move down under the stair (DemoWorld.Floor1Offset).
    /// Every piece is placed in world metres of the plan place, so this runs BEFORE the move.
    /// </summary>
    public static class Act1Lower
    {
        /// <summary>The G2 planter troughs (round 383): terrazzo, and three low ferns on each, out of the solid (no collider).</summary>
        private static int Troughs(DemoRoom r)
        {
            int n = 0;
            Material stone = Act1Art.Surface("terrazzo", "G2");
            string[] ferns = { "PF_Shared_fern_a", "PF_Shared_fern_b", "PF_Shared_fern_c" };
            foreach (Transform t in r.Room.transform.Cast<Transform>().Where(x => x.name.StartsWith("Planter_Trough_")).ToList())
            {
                Renderer tr = t.GetComponent<Renderer>();
                if (tr == null) continue;
                tr.sharedMaterial = stone;
                Bounds b = tr.bounds;
                bool alongZ = b.size.z >= b.size.x;
                float length = alongZ ? b.size.z : b.size.x, width = alongZ ? b.size.x : b.size.z;
                for (int i = 0; i < 3; i++)
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Act1Art.PropsFolder}/fern/{ferns[i]}.prefab");
                    if (asset == null) continue;
                    var fern = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                    fern.name = $"Look_{t.name}_Fern_{i}";
                    fern.transform.SetParent(r.Props.transform, true);
                    float f = (i + 0.5f) / 3f - 0.5f;
                    Vector3 at = new Vector3(b.center.x, b.max.y, b.center.z) + (alongZ ? Vector3.forward : Vector3.right) * f * length;
                    fern.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, i * 70f, 0f));
                    Renderer[] rs = fern.GetComponentsInChildren<Renderer>(true);
                    if (rs.Length > 0)
                    {
                        Bounds fb = rs[0].bounds;
                        foreach (Renderer x in rs) fb.Encapsulate(x.bounds);
                        float k = Mathf.Min(1f, width * 0.9f / Mathf.Max(0.01f, Mathf.Max(fb.size.x, fb.size.z)), 0.35f / Mathf.Max(0.01f, fb.size.y));
                        fern.transform.localScale *= k;
                        // Its foot on the trough's top.
                        fb = rs[0].bounds;
                        foreach (Renderer x in rs) fb.Encapsulate(x.bounds);
                        fern.transform.position += Vector3.up * (b.max.y - fb.min.y);
                    }
                    foreach (Collider c in fern.GetComponentsInChildren<Collider>(true)) c.enabled = false; // the look only
                    n++;
                }
            }
            Act1Art.Changes.Add($"G2\tPlanter_Trough_*\tthe troughs in terrazzo with three low ferns each, no collider (round 387, PROPOSED)");
            return n;
        }

        /// <summary>The renderers of the sheeted door of the foyer: the sheet of Gate_Sheeting (round 593: the plastic_sheeting texture).</summary>
        public static IEnumerable<Renderer> G5Sheeting(GameObject story)
        {
            Transform gate = story != null ? story.transform.Find("Gate_Sheeting") : null;
            return gate == null ? Enumerable.Empty<Renderer>() : gate.GetComponentsInChildren<Renderer>(true).Where(x => x.name.StartsWith("Sheeting"));
        }

        public static void Build(Dictionary<string, DemoRoom> rooms, Dictionary<string, RoomSpec> specs)
        {
            int n = 0;
            // The kitchens (the fixtures keep working: the lit window, the cup).
            foreach (string id in new[] { "G10", "G11" })
                if (rooms.TryGetValue(id, out DemoRoom k)) { Act1Details.Kitchen(k); n++; }
            // The toilets of the public and staff bathrooms (P27c): the fixture keeps its water.
            foreach (string id in new[] { "G6", "G15" })
                foreach (string name in new[] { "Toilet", "Toilet_B" }) n += Swap(rooms, id, name, "toilet", keepWater: true);
            // The gear panel of G1 and the gear of the chapel (the T54 sign_gear).
            n += Gear(rooms, "G1", "Gear_Panel") + Gear(rooms, "G4", "Gear");
            // The sheeting of sector C and the builders' storage: the wrinkled clear plastic (T52 N17).
            Material sheet = Act1Art.Surface("plastic_sheeting");
            foreach (string id in new[] { "U1", "G14", "U0" })
                if (rooms.TryGetValue(id, out DemoRoom r))
                    foreach (Renderer x in r.Props.GetComponentsInChildren<Renderer>(true).Where(x => x.name.StartsWith("Sheeting")))
                    { x.sharedMaterial = sheet; n++; }
            // Round 593: the sheeted door of sector C in the foyer (a flag gate under [Story], not [Props]) gets the same plastic.
            if (rooms.TryGetValue("G5", out DemoRoom g5s))
                foreach (Renderer x in G5Sheeting(g5s.Story)) { x.sharedMaterial = sheet; n++; }
            // Round 387 (PROPOSED, for Bruno's pick): the planter troughs of the concourse in terrazzo, low ferns on top (no collider: the solid
            // height stays 1.1 m).
            if (rooms.TryGetValue("G2", out DemoRoom g2t)) n += Troughs(g2t);
            // The columns: the fluted chrome of the concourse and the foyer ring, the round black columns of the Dining Hall.
            n += Recolour(rooms, "G2", "Column_", Act1Art.Surface("chrome"));
            n += Recolour(rooms, "G5", "Foyer_Column_", Act1Art.Surface("chrome"));
            n += Recolour(rooms, "G18", "Column_", Act1Art.Surface("black_panel", "G18"));
            // The conference room: the banker's lamp P98b stands whole at each lamp base; the greybox post and shade go.
            if (rooms.TryGetValue("G12", out DemoRoom g12))
                foreach (Renderer x in g12.Props.GetComponentsInChildren<Renderer>(true).Where(x => x.name.StartsWith("Lamp_Post") || x.name.StartsWith("Lamp_Shade")))
                    x.enabled = false;
            // The service bay: the car lift P78a under the car.
            if (rooms.TryGetValue("R2", out DemoRoom r2))
            {
                Transform car = r2.Props.transform.Find("Car_On_Lift");
                Renderer box = car != null ? car.GetComponentInChildren<Renderer>(true) : null;
                if (box != null && Act1Details.Stock(r2.Props, "car_lift", "Car_Lift_Model", new Vector3(box.bounds.center.x, 0f, box.bounds.center.z), Quaternion.Euler(0f, box.bounds.size.x >= box.bounds.size.z ? 90f : 0f, 0f), 0f) != null) n++;
            }
            // The dark room (DemoDark: G9 and G9b go dark together): their lamps light the lit layer only, so the dark renderers stay
            // dark; DarkRoom puts the lamps out while the room is dark.
            foreach (string id in new[] { "G9", "G9b" })
                if (rooms.TryGetValue(id, out DemoRoom d))
                    foreach (Light l in d.Root.GetComponentsInChildren<Light>(true).Where(l => l.GetComponentInParent<GlorifiedBody.Destruction.BreakableLight>(true) != null))
                    { l.renderingLayerMask = (int)GlorifiedBody.Rendering.Darkness.LitLayer; n++; }
            // The sheeted door of sector C (G5 to U1): a flag gate hides the sheet at the release, so the NavMesh runs under it from the start
            // (the figures and the walk then find the way when it opens; a baked sheet blocked the way for good).
            if (rooms.TryGetValue("G5", out DemoRoom g5))
            {
                Transform sheetGate = g5.Story.transform.Find("Gate_Sheeting");
                if (sheetGate != null)
                {
                    var mod = MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(sheetGate.gameObject);
                    mod.ignoreFromBuild = true;
                    n++;
                }
            }
            // The shutter of R2 (a flag gate, the switch behind the rail): the NavMesh runs under it; its obstacle carves while it is down.
            if (rooms.TryGetValue("R2", out DemoRoom r2s))
            {
                Transform gate = r2s.Story.transform.Find("Gate_Shutter");
                if (gate != null)
                {
                    MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(gate.gameObject).ignoreFromBuild = true;
                    foreach (Unity.AI.Navigation.NavMeshModifier m in gate.GetComponentsInChildren<Unity.AI.Navigation.NavMeshModifier>(true)) m.ignoreFromBuild = true; // a child's own modifier wins
                    n++;
                }
            }
            // The wall that tears open at the brain's death (B1 Exit_Leaf): the NavMesh runs under it, as under the sheet of G5.
            if (rooms.TryGetValue("B1", out DemoRoom b1))
            {
                Transform leaf = b1.Props.transform.Find("Exit_Leaf");
                if (leaf != null) { MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(leaf.gameObject).ignoreFromBuild = true; n++; }
            }
            // G11: the stacking chair on the south side of the table stood in the lane to the door of G15 at its true size (the walk of
            // round 295 found no way through): it goes to the east end of the table, facing it (ChairAtTableEnd).
            if (rooms.TryGetValue("G11", out DemoRoom g11))
            {
                Transform model = g11.Props.transform.Find("Chair_B_Model");
                if (model != null) model.rotation = Quaternion.Euler(0f, -90f, 0f);
                string moved = ChairAtTableEnd(g11.Props.transform);
                Debug.Log("[Act1Lower] G11: " + moved);
                n++;
                Act1Art.Changes.Add("G11\tChair_B\tmoved to the east end of the table: it blocked the lane to the door of G15 (round 295 walk)");
                n += BreakRoomSink(g11, specs["G11"]);
            }
            // Round 303: the mirrors over the basins of the toilets: a mirror glass in a chrome frame (the greybox mirror was a flat grey box).
            foreach (string id in new[] { "G6", "G15" })
                if (rooms.TryGetValue(id, out DemoRoom t)) n += PlainMirror(t);
            Debug.Log($"[Act1Lower] the rooms below the stair: {n} details ({rooms.Count} rooms)");
        }

        /// <summary>The gap between the chair Chair_B and the east end of the G11 table (metres).</summary>
        public const float ChairGap = 0.05f;

        /// <summary>
        /// The stacking chair Chair_B of G11 at the east end of the table, its middle on the table's long axis, ChairGap clear of the
        /// table's box (2026-12-06, Bruno: "Yes, check it"). The fixed move of round 295 (0.55, 0.5 m) was right for the greybox table
        /// (1.6 m long); the true-size table is 3.68 m long, so the chair stood 0.43 m inside the table's box. The chair is a body (a
        /// movable prop, Act1Finish.Movable): at the load the physics pushed it 0.43 m south, and 0.47 m of it stood in the lane of the
        /// G15 doorway. Works on the greybox box and its model (the build) and on the movable root (the saved scene). Run again, it moves
        /// nothing.
        /// </summary>
        public static string ChairAtTableEnd(Transform props)
        {
            Transform table = props.Find("Table"), chair = props.Find("Chair_B");
            Collider tableBox = table != null ? table.GetComponentsInChildren<Collider>(true).FirstOrDefault(k => !k.isTrigger) : null; // the box, or the box of its Intact part
            if (tableBox == null || chair == null) return "no table or no chair here";
            Transform model = props.Find("Chair_B_Model");
            if (model == null) model = chair.Find("Chair_B_Model");
            Renderer[] shown = (model != null ? model : chair).GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
            if (shown.Length == 0) return "the chair shows nothing";
            Physics.SyncTransforms();
            Bounds t = tableBox.bounds, c = shown[0].bounds;
            foreach (Renderer r in shown) c.Encapsulate(r.bounds);
            Vector3 delta = new Vector3(t.max.x + ChairGap + c.extents.x - c.center.x, 0f, t.center.z - c.center.z);
            if (delta.sqrMagnitude > 1e-6f)
            {
                Undo.RecordObject(chair, "chair at the table end");
                chair.position += delta;
                EditorUtility.SetDirty(chair);
                if (model != null && !model.IsChildOf(chair))
                {
                    Undo.RecordObject(model, "chair at the table end");
                    model.position += delta;
                    EditorUtility.SetDirty(model);
                }
            }
            return $"Chair_B moved {delta.magnitude:0.00} m to x {c.min.x + delta.x:0.00}..{c.max.x + delta.x:0.00}, z {c.min.z + delta.z:0.00}..{c.max.z + delta.z:0.00} (the table x {t.min.x:0.00}..{t.max.x:0.00}, z {t.min.z:0.00}..{t.max.z:0.00})";
        }

        /// <summary>ChairAtTableEnd in the saved Act1 and Act1_Ward scenes. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Lower.PatchChair</summary>
        public static void PatchChair()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                GlorifiedBody.Rooms.Room g11 = Object.FindObjectsByType<GlorifiedBody.Rooms.Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "G11");
                Transform props = g11 != null ? g11.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "[Props]") : null;
                string done = props != null ? ChairAtTableEnd(props) : "no G11 here";
                Debug.Log($"[Act1Lower] {scene.name}: {done}");
                if (props == null) continue;
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            }
        }

        /// <summary>
        /// The sink of the staff break room G11 (round 303, Bruno: "adjust the sinks and/or the room to make it look good"). The
        /// greybox sink was a flat plate on the steel bench. Now the stock sink P28a (a sink cabinet with a trough and a swan-neck
        /// tap, 1.82 x 0.85 m, the rim at 0.89 m) stands at its true size in the north-west corner, along the west wall, beside the
        /// west end of the bench: the bench, the microwave and the coffee machine do not move. The faucet fixture moves onto it: its
        /// stream falls from the swan neck into the trough. The cabinet is made solid by Act1Art.SolidProps.
        /// </summary>
        private static int BreakRoomSink(DemoRoom r, RoomSpec s)
        {
            const float w = DemoRoom.Wall * 0.5f;
            GameObject unit = Act1Details.Stock(r.Props, "sink", "Sink_Unit", new Vector3(s.X0 + w + 0.45f, 0f, s.Z1 - w - 0.95f), Quaternion.Euler(0f, 90f, 0f), 0f);
            if (unit == null) return 0;
            Bounds b = Act1Audit.Bounds(unit);
            Vector3 shift = new Vector3(s.X0 + w + 0.01f - b.min.x, 0f, s.Z1 - w - 0.01f - b.max.z);
            // Clear of the bench: if a bench model reaches the corner, the unit goes south of it.
            foreach (Transform c in r.Props.transform.Cast<Transform>().Where(x => x.name.StartsWith("Counter_Model")))
            {
                Bounds cb = Act1Audit.Bounds(c.gameObject);
                Bounds nb = b; nb.center += shift;
                if (cb.min.x < nb.max.x + 0.02f && cb.max.x > nb.min.x && cb.min.z < nb.max.z) shift.z -= nb.max.z - (cb.min.z - 0.02f);
            }
            unit.transform.position += shift;
            b.center += shift;
            Act1Art.Changes.Add($"G11\tSink_Unit\tthe flat greybox basin on the bench -> the stock sink P28a at scale 1 ({b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m) in the north-west corner, along the west wall (round 303)".Replace(',', '.'));
            // The parts of the model (one mesh, a sub-mesh for each material): the swan neck, the top, the trough.
            Bounds? neck = null, top = null, trough = null;
            foreach (MeshRenderer mr in unit.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Material[] ms = mr.sharedMaterials;
                for (int i = 0; i < ms.Length && i < mf.sharedMesh.subMeshCount; i++)
                {
                    if (ms[i] == null) continue;
                    Bounds wb = World(mr.transform, mf.sharedMesh.GetSubMesh(i).bounds);
                    if (ms[i].name.EndsWith("material_001")) neck = neck == null ? wb : Grow(neck.Value, wb);
                    else if (ms[i].name.EndsWith("sink_top")) top = wb;
                    else if (ms[i].name.EndsWith("sink_inside")) trough = wb;
                }
            }
            GlorifiedBody.Interaction.Fixture faucet = r.Props.GetComponentsInChildren<GlorifiedBody.Interaction.Fixture>(true).FirstOrDefault(f => f.kind == GlorifiedBody.Interaction.Fixture.Kind.Faucet);
            if (faucet == null || neck == null || top == null) { Debug.LogWarning("[Act1Lower] G11: the sink's faucet or its parts were not found"); return 1; }
            // The swan neck bends out over the trough: its end is the part of it furthest into the room (+x), about 0.14 m under its top.
            Vector3 spout = new Vector3(neck.Value.max.x - 0.015f, neck.Value.max.y - 0.14f, neck.Value.center.z);
            float rim = top.Value.max.y, bottom = trough != null ? trough.Value.min.y + 0.03f : rim - 0.3f;
            faucet.transform.SetPositionAndRotation(new Vector3(spout.x, rim, spout.z), Quaternion.LookRotation(Vector3.right, Vector3.up));
            foreach (string part in new[] { "Basin", "Tap", "Spout", "Handle" })
            {
                Transform pt = faucet.transform.Find(part);
                if (pt != null && pt.GetComponent<Renderer>() != null) pt.GetComponent<Renderer>().enabled = false;
            }
            Act1Art.StreamBetween(faucet, spout, bottom);
            Act1Art.Changes.Add($"G11\tFaucet\tmoved from the bench onto the sink P28a: the stream from the swan neck ({spout.y:0.00} m) into the trough ({bottom:0.00} m) (round 303)".Replace(',', '.'));
            return 2;
        }

        private static Bounds World(Transform t, Bounds local)
        {
            var wb = new Bounds(t.TransformPoint(local.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                wb.Encapsulate(t.TransformPoint(local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return wb;
        }

        private static Bounds Grow(Bounds a, Bounds b) { a.Encapsulate(b); return a; }

        /// <summary>
        /// The mirror over the basins of a toilet (round 303): the greybox box (a flat grey, unlit) takes a lit mirror glass (a bright
        /// metal of high gloss: it shows the room's reflection probe) and a thin chrome frame round it, as the long mirror of the W4
        /// concept. Not the mirrored room of W4 (round 290): these mirrors are seen from high cameras only.
        /// </summary>
        private static int PlainMirror(DemoRoom r)
        {
            Transform m = r.Props.transform.Find("Mirror");
            Renderer mr = m != null ? m.GetComponent<Renderer>() : null;
            if (mr == null) return 0;
            mr.sharedMaterial = Act1Art.LitColour("mirror_plain", new Color(0.78f, 0.8f, 0.82f), 0.96f, 1f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Bounds b = mr.bounds;
            bool alongX = b.size.x >= b.size.z;
            Material chrome = Act1Art.LitColour("fixture_chrome", new Color(0.8f, 0.81f, 0.83f), 0.9f, 1f);
            const float t = 0.025f; // the frame: 2.5 cm wide, 3 cm out from the wall
            float thin = alongX ? b.size.z : b.size.x, len = alongX ? b.size.x : b.size.z;
            Vector3 along = alongX ? Vector3.right : Vector3.forward, across = alongX ? Vector3.forward : Vector3.right;
            Vector3 deep = across * (thin + 0.01f);
            void Strip(string name, Vector3 centre, float l, bool horizontal)
            {
                GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.name = name;
                g.transform.SetParent(r.Props.transform, true);
                g.transform.position = centre;
                g.transform.localScale = horizontal ? along * l + Vector3.up * t + deep : along * t + Vector3.up * l + deep;
                g.GetComponent<Renderer>().sharedMaterial = chrome;
            }
            Strip("Mirror_Frame_Top", b.center + Vector3.up * (b.extents.y + t * 0.5f), len + 2f * t, true);
            Strip("Mirror_Frame_Bottom", b.center - Vector3.up * (b.extents.y + t * 0.5f), len + 2f * t, true);
            Strip("Mirror_Frame_A", b.center + along * (len * 0.5f + t * 0.5f), b.size.y, false);
            Strip("Mirror_Frame_B", b.center - along * (len * 0.5f + t * 0.5f), b.size.y, false);
            Act1Art.Changes.Add($"{r.Spec.Id}\tMirror\tthe flat grey box -> a mirror glass in a chrome frame, {len:0.00} x {b.size.y:0.00} m (round 303)".Replace(',', '.'));
            return 1;
        }

        /// <summary>A greybox fixture shows a stock model at scale 1 (Act1Details.ReadyModels): the fixture keeps its collider and its part.</summary>
        private static int Swap(Dictionary<string, DemoRoom> rooms, string room, string name, string thing, bool keepWater = false)
        {
            if (!rooms.TryGetValue(room, out DemoRoom r)) return 0;
            int n = 0;
            foreach (Transform t in r.Root.GetComponentsInChildren<Transform>(true).Where(x => x.name == name).ToList())
            {
                Renderer[] shown = t.GetComponentsInChildren<Renderer>(true).Where(x => x.enabled).ToArray();
                if (shown.Length == 0) continue;
                Bounds b = shown[0].bounds;
                foreach (Renderer x in shown) b.Encapsulate(x.bounds);
                foreach (Renderer x in shown) if (!(keepWater && x.name == "Water")) x.enabled = false;
                if (Act1Details.Stock(t.gameObject, thing, thing + "_Model", new Vector3(b.center.x, b.min.y, b.center.z), t.rotation, 0f) == null) continue;
                Act1Art.Changes.Add($"{room}\t{name}\tthe greybox shape -> the stock {thing} at scale 1 (round 295)");
                n++;
            }
            return n;
        }

        /// <summary>The T54 gear plate on the face of a greybox gear box, its face to the room.</summary>
        private static int Gear(Dictionary<string, DemoRoom> rooms, string room, string name)
        {
            if (!rooms.TryGetValue(room, out DemoRoom r)) return 0;
            Transform t = r.Props.transform.Find(name);
            Renderer box = t != null ? t.GetComponentInChildren<Renderer>(true) : null;
            GameObject prefab = Prefab("sign_gear");
            if (box == null || prefab == null) return 0;
            Bounds b = box.bounds;
            RoomSpec s = r.Spec;
            // The wall it hangs on: the nearest wall to the box.
            Vector3 c = b.center;
            float dN = s.Z1 - c.z, dS = c.z - s.Z0, dE = s.X1 - c.x, dW = c.x - s.X0, m = Mathf.Min(dN, dS, dE, dW);
            Vector3 face = m == dN ? Vector3.back : m == dS ? Vector3.forward : m == dE ? Vector3.left : Vector3.right;
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            obj.name = name + "_Model";
            obj.transform.SetParent(r.Props.transform, true);
            obj.transform.rotation = Quaternion.LookRotation(-face); // its face (+z of the plate model looks back at -z) to the room
            obj.transform.position = c;
            Bounds ob = Act1Audit.Bounds(obj);
            float across = Mathf.Max(b.size.x * Mathf.Abs(face.z) + b.size.z * Mathf.Abs(face.x), b.size.y);
            float k = across / Mathf.Max(0.01f, Mathf.Max(ob.size.y, ob.size.x * Mathf.Abs(face.z) + ob.size.z * Mathf.Abs(face.x)));
            obj.transform.localScale *= k;
            ob = Act1Audit.Bounds(obj);
            obj.transform.position += c - ob.center;
            foreach (Collider col in obj.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            box.enabled = false;
            Act1Art.Changes.Add($"{room}\t{name}\tthe greybox gear -> the T54 sign_gear, fitted to the box (round 295)");
            return 1;
        }

        private static int Recolour(Dictionary<string, DemoRoom> rooms, string room, string prefix, Material m)
        {
            if (!rooms.TryGetValue(room, out DemoRoom r)) return 0;
            int n = 0;
            foreach (Renderer x in r.Props.GetComponentsInChildren<Renderer>(true).Where(x => x.name.StartsWith(prefix) || (x.transform.parent != null && x.transform.parent.name.StartsWith(prefix))))
            {
                x.sharedMaterial = m;
                n++;
            }
            return n;
        }

        internal static GameObject Prefab(string thing)
        {
            string guid = AssetDatabase.FindAssets("PF_Shared_" + thing + " t:Prefab").FirstOrDefault(g => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == "PF_Shared_" + thing);
            return guid != null ? AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)) : null;
        }
    }
}
#endif
