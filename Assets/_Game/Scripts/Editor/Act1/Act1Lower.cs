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
            foreach (string id in new[] { "U1", "G14" })
                if (rooms.TryGetValue(id, out DemoRoom r))
                    foreach (Renderer x in r.Props.GetComponentsInChildren<Renderer>(true).Where(x => x.name.StartsWith("Sheeting")))
                    { x.sharedMaterial = sheet; n++; }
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
            // round 295 found no way through): it goes to the east end of the table, facing it.
            if (rooms.TryGetValue("G11", out DemoRoom g11))
            {
                Vector3 move = new Vector3(0.55f, 0f, 0.5f);
                foreach (string name in new[] { "Chair_B", "Chair_B_Model" })
                {
                    Transform c = g11.Props.transform.Find(name);
                    if (c == null) continue;
                    c.position += move;
                    if (name.EndsWith("_Model")) c.rotation = Quaternion.Euler(0f, -90f, 0f);
                    n++;
                }
                Act1Art.Changes.Add("G11\tChair_B\tmoved to the east end of the table: it blocked the lane to the door of G15 (round 295 walk)");
            }
            Debug.Log($"[Act1Lower] the rooms below the stair: {n} details ({rooms.Count} rooms)");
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
