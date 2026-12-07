#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The signs and logs of the rooms below the stair that no code placed (sweep item 9 of 2026-11-20), with the words of
    /// DEMO_PLAN §7 (signs) and §8 (logs), read by DemoPlan; and the Machina Ex Deus cabinet in R1 (sweep item 10, round 274).
    /// It runs in the plan place, before the rooms move down (Act1World), so every place is in plan metres.
    /// </summary>
    public static class Act1Words
    {
        private const float W = DemoRoom.Wall * 0.5f;

        public static void Build(Dictionary<string, DemoRoom> rooms)
        {
            int n = 0;
            if (rooms.TryGetValue("G9", out DemoRoom g9)) n += Nominal(g9);
            if (rooms.TryGetValue("U1", out DemoRoom u1)) n += Rack(u1);
            if (rooms.TryGetValue("B2", out DemoRoom b2)) n += BuildersDoor(b2);
            if (rooms.TryGetValue("R1", out DemoRoom r1)) n += Till(r1) + Cabinet(r1);
            Debug.Log($"[Act1Words] the signs, the logs and the cabinet of sweep items 9 and 10: {n} placed");
        }

        /// <summary>A sign of words only, with no plate (Act1Unique puts a T54 plate on a sign that has one): on a screen or a label.</summary>
        private static GameObject Words(DemoRoom r, string name, string text, Vector3 at, Vector3 face, Vector2 size, int fontSize)
        {
            GameObject sign = RoomKit.Sign(r.Props, name, text, at, face, size, fontSize);
            Transform plate = sign.transform.Find("Plate");
            if (plate != null) plate.name = "Label"; // no T54 plate (Act1Unique looks for "Plate")
            return sign;
        }

        /// <summary>G9: one monitor of the wall says BUILDING SYSTEMS: AZOTH. ALL NOMINAL. (§7).</summary>
        private static int Nominal(DemoRoom r)
        {
            Transform wall = r.Props.transform.Find("Screen_Monitors");
            if (wall == null) { Debug.LogWarning("[Act1Words] G9: no Screen_Monitors"); return 0; }
            Renderer[] faces = wall.GetComponentsInChildren<Renderer>(true).Where(x => x.name.StartsWith("CrtFace_")).OrderBy(x => x.name).ToArray();
            if (faces.Length == 0) return 0;
            Renderer face = faces[faces.Length / 2];
            Bounds b = face.bounds;
            Vector3 normal = -face.transform.forward;
            // The face of a CRT looks into the room: the side of the room's middle.
            Vector3 middle = r.Root.GetComponent<GlorifiedBody.Rooms.Room>().Centre;
            if (Vector3.Dot(middle - b.center, normal) < 0f) normal = -normal;
            normal.y = 0f; normal.Normalize();
            float across = Mathf.Max(b.size.x * Mathf.Abs(normal.z) + b.size.z * Mathf.Abs(normal.x), 0.2f);
            GameObject sign = Words(r, "Sign_Azoth_Nominal", DemoPlan.Sign("G9, one monitor in the wall", "BUILDING SYSTEMS: AZOTH. ALL NOMINAL."),
                b.center + normal * 0.012f, normal, new Vector2(across * 0.96f, b.size.y * 0.9f), 14); // T59: the CRT plate covers the glass
            Transform label = sign.transform.Find("Label");
            if (label != null) label.GetComponent<Renderer>().enabled = false; // the screen is the plate
            return 1;
        }

        /// <summary>
        /// U1 (CANON round 58, the words PROPOSED in §7 and §8): an empty rack on wheels against the block, four old labels in a row and
        /// a fifth slot with its tape torn off; the growth study L23 on a clipboard hung on it. The rack is the stock steel shelving P3a
        /// (a STAND-IN: the rack on wheels has no model, the buy list).
        /// </summary>
        private static int Rack(DemoRoom r)
        {
            RoomSpec s = r.Spec;
            // The south wall, between the work light and the cement mixer, facing north into the wing (round 295 review: on the west wall it
            // stood at the lens of two cell cameras).
            Vector3 foot = new Vector3(20.5f, 0f, s.Z0 + W + 0.32f);
            GameObject rack = Act1Details.Stock(r.Props, "steel_shelves", "Look_Empty_Rack", foot, Quaternion.identity, 0f);
            if (rack == null) return 0;
            Bounds rb = Act1Audit.Bounds(rack);
            float front = rb.max.z + 0.01f;
            string[] labels = { "ROUTE COMPUTE SERIES. CULTURE 3. RETIRED.", "CULTURE 4. RETIRED.", "CULTURE 5. RETIRED.", "CULTURE 6. RETIRED." };
            float span = Mathf.Min(rb.size.x, 1.8f), step = span / 5f;
            for (int i = 0; i < labels.Length; i++)
                Words(r, $"Label_Rack_{i + 3}", labels[i], new Vector3(rb.center.x - span * 0.5f + step * (i + 0.5f), 1.05f, front), Vector3.forward, new Vector2(step * 0.9f, 0.09f), 10);
            // The fifth slot: the tape torn off, no label (a torn strip, dull).
            GameObject torn = RoomKit.Box(r.Props, "Label_Rack_Torn", new Vector3(rb.center.x - span * 0.5f + step * 4.5f, 1.05f, front), new Vector3(step * 0.35f, 0.05f, 0.004f));
            Object.DestroyImmediate(torn.GetComponent<Collider>());
            torn.GetComponent<Renderer>().sharedMaterial = Act1Art.LitColour("tape_torn", new Color(0.62f, 0.6f, 0.52f), 0.2f);
            Act1Details.Stock(r.Props, "clipboard", "Look_L23_Clipboard", new Vector3(rb.center.x, 1.3f, front + 0.02f), Quaternion.identity, 0f);
            r.Item("L23_Growth_Study", DemoItems.Log("l23_growth_study", "THE GROWTH STUDY", DemoPlan.Log("L23",
                "GROWTH STUDY. UNIT ONE. STOP SIGNAL OFF. THE DRIP ON SCHEDULE. DAY 40: DOUBLING TIME NINE DAYS. DAY 52: SEE INCIDENT FILE. SECTOR C CLOSED. AFTER: PERFUSION UNDER FACILITIES. THE PUMPS ARE THE CONTROL.")),
                new Vector3(rb.center.x, 1.42f, front + 0.04f), new Vector3(0.24f, 0.32f, 0.04f));
            Act1Art.Changes.Add("U1\tLook_Empty_Rack\tthe empty rack (STAND-IN P3a), four labels, the torn fifth slot, L23 on a clipboard (sweep item 9)");
            return 3;
        }

        /// <summary>B2, the builders' door: SITE ENTRANCE. HARD HATS BEYOND THIS POINT. (§7) over it, and the parking ticket with the car key (L10, §8) taped to it.</summary>
        private static int BuildersDoor(DemoRoom r)
        {
            RoomSpec s = r.Spec;
            float x = (s.X0 + s.X1) * 0.5f, z = s.Z1 - W - 0.012f;
            RoomKit.Sign(r.Props, "Sign_Site_Entrance", DemoPlan.Sign("X1, the builders' door", "SITE ENTRANCE. HARD HATS BEYOND THIS POINT."), new Vector3(x, 2.45f, z), Vector3.back, new Vector2(1.9f, 0.32f), 30);
            r.Item("L10_Parking_Ticket", DemoItems.Log("l10_parking_ticket", "A PARKING TICKET", DemoPlan.Log("L10", "BLACK. PRESS THE BUTTON.")),
                new Vector3(x + 0.35f, 1.35f, z - 0.01f), new Vector3(0.09f, 0.16f, 0.01f));
            Act1Art.Changes.Add("B2\tL10_Parking_Ticket\tthe parking ticket and the car key on the builders' door, the SITE ENTRANCE sign over it (sweep item 9)");
            return 2;
        }

        /// <summary>
        /// R1: the sheet on the till (L12). Its words are the bulletin's (game/lines/T11_bulletin.md, CANON rounds 137 to 165); the band by
        /// the body count is chosen in play (Bulletin), so the sheet here carries the middle band as a STAND-IN until the sheet reads the
        /// count (sweep item 14 has the flag uniform_worn).
        /// </summary>
        private static int Till(DemoRoom r)
        {
            Transform till = r.Props.transform.Find("Till");
            if (till == null) return 0;
            Bounds b = till.GetComponentInChildren<Renderer>(true).bounds;
            string words = string.Join(" ", GlorifiedBody.Story.Bulletin.Middle);
            if (string.IsNullOrEmpty(words) || words == "BE ON THE LOOKOUT.") words = DemoPlan.Log("L12", "BE ON THE LOOKOUT.");
            r.Item("L12_Till_Sheet", DemoItems.Log("l12_till_sheet", "A SHEET ON THE TILL", words), new Vector3(b.center.x + 0.4f, b.min.y + 0.005f, b.center.z), new Vector3(0.21f, 0.01f, 0.29f));
            Act1Art.Changes.Add("R1\tL12_Till_Sheet\tthe sheet on the till with the words of the bulletin's middle band (STAND-IN for the count; sweep item 9)");
            return 1;
        }

        /// <summary>
        /// R1: the Machina Ex Deus cabinet (round 274, CANON round 275: "far from the counter"): the prefab PF_Machina_cabinet against the
        /// south wall, west of the entry, its screen to the room (turned about up only, as the prefab's note says).
        /// </summary>
        private static int Cabinet(DemoRoom r)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArcadeCabinetSetup.PrefabPath);
            if (prefab == null) { Debug.LogWarning("[Act1Words] no " + ArcadeCabinetSetup.PrefabPath); return 0; }
            RoomSpec s = r.Spec;
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            obj.name = "Machina_Cabinet";
            obj.transform.SetParent(r.Props.transform, false);
            obj.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            // Its front: the way its screen face (ScreenFace, a quad: it shows to its -z) looks. Not the face from the middle of the body:
            // the control panel juts out, so the middle is in front of the screen and the cabinet faced the wall (Bruno, 2026-12-06).
            Transform face = obj.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == ArcadeCabinetSetup.FaceName);
            Bounds body;
            Vector3 front = face != null ? -face.forward : Vector3.forward;
            front.y = 0f;
            float native = Mathf.Atan2(front.x, front.z) * Mathf.Rad2Deg;
            obj.transform.rotation = Quaternion.Euler(0f, -native, 0f); // the screen to +z: north, into the shop
            body = Act1Audit.Bounds(obj);
            Vector3 want = new Vector3(s.X0 + 2.7f, 0f, s.Z0 + W + 0.02f + body.extents.z); // west of the entry, clear of the shelf and of the lane to R2 (the walk of round 295: by the east door it blocked the way)
            obj.transform.position += new Vector3(want.x - body.center.x, -body.min.y, want.z - body.center.z);
            Act1Art.Changes.Add($"R1\tMachina_Cabinet\tthe Machina Ex Deus cabinet against the south wall, {Vector3.Distance(want, new Vector3(63f, 0f, 24.6f)):0.0} m from the counter (sweep item 10)".Replace(',', '.'));
            return 1;
        }
    }
}
#endif
