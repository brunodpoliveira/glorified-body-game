#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The T54 unique props in the slice (round 283, Bruno: "Yes, import them"), imported by tools/props_stock.sh into
    /// Art/Shared/Props: the restraint frame of H1 in parts (the frame, the cage, the drain line, three straps) wired to the
    /// break-free beat of the frame (UprightRestraint: the straps let go, the line tears out, the cage falls), the collar
    /// computer on the H2 bench, the security card (the item the H2 scientist drops), the save machine v2 at every save
    /// point (its LED glows red), and the sign plates under the words of every sign. Act1 only: the greybox keeps its boxes
    /// (wiring Demo would change Demo's output). The planter and the altar (floor 1) are prefabs only.
    /// </summary>
    public static class Act1Unique
    {
        public static readonly HashSet<string> Rooms = new HashSet<string>();

        public static void Build(Dictionary<string, DemoRoom> rooms)
        {
            Rooms.Clear();
            int placed = 0;
            if (rooms.TryGetValue("H1", out DemoRoom h1)) placed += Restraint(h1);
            if (rooms.TryGetValue("H2", out DemoRoom h2)) placed += Collar(h2);
            if (rooms.TryGetValue("H4", out DemoRoom h4)) placed += Card(h4); // the nurse of the booth has the card (round 633)
            foreach (DemoRoom r in rooms.Values) placed += SaveMachines(r) + Signs(r);
            Debug.Log($"[Act1Unique] {placed} unique props placed in {Rooms.Count} rooms: {string.Join(" ", Rooms.OrderBy(x => x, System.StringComparer.Ordinal))}");
        }

        private static GameObject Prefab(string thing)
        {
            string guid = AssetDatabase.FindAssets("PF_Shared_" + thing + " t:Prefab").FirstOrDefault(g => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == "PF_Shared_" + thing);
            return guid != null ? AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)) : null;
        }

        private static GameObject Spawn(string thing, Transform parent, string name)
        {
            GameObject prefab = Prefab(thing);
            if (prefab == null) { Debug.LogWarning("[Act1Unique] no prefab PF_Shared_" + thing); return null; }
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            foreach (Collider c in obj.GetComponentsInChildren<Collider>(true)) c.enabled = false; // the greybox thing stays the thing of the game
            foreach (Transform t in obj.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            return obj;
        }

        private static Material Glow(string name, Color c, float strength)
        {
            string path = $"{Act1Art.LitFolder}/M_Act1_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(0.02f, 0.01f, 0.01f));
            m.SetColor("_EmissionColor", c * strength);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A display face of a model (a material slot by name) glows: the save machine's LED, the filter readout.</summary>
        private static void GlowSlot(GameObject obj, string part, Material glow)
        {
            foreach (Renderer r in obj.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name.ToLowerInvariant().Contains(part)) { mats[i] = glow; changed = true; }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static void HideRenderers(Transform t)
        {
            if (t == null) return;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        // ── H1: the restraint frame ──────────────────────────────────

        private static int Restraint(DemoRoom r)
        {
            Transform frame = r.Props.transform.Find("Restraint_Frame");
            UprightRestraint restraint = frame != null ? frame.GetComponent<UprightRestraint>() : null;
            if (restraint == null || restraint.point == null) return 0;
            Vector3 f = restraint.point.position + new Vector3(0.05f, 0f, 0f); // her place in the frame (DemoHold.H1)
            // The model's front faces +Z: the greybox frame faces -x (she faces west). The backboard stands 0.37 m behind her,
            // the base 0.1 m into the floor so her feet stand on its grating.
            var root = new GameObject("Restraint_Model");
            root.transform.SetParent(frame, false);
            root.transform.SetPositionAndRotation(f + new Vector3(0.37f, -0.1f, 0f), Quaternion.Euler(0f, -90f, 0f));
            GameObject body = Spawn("restraint_frame", root.transform, "Restraint_Frame_Model");
            GameObject drain = Spawn("restraint_drain", root.transform, "Restraint_Drain_Model");
            var straps = new[] { Spawn("restraint_strap_2", root.transform, "Restraint_Strap_Wrists"), Spawn("restraint_strap_1", root.transform, "Restraint_Strap_Chest"), Spawn("restraint_strap_3", root.transform, "Restraint_Strap_Hips") };
            GameObject cage = Spawn("restraint_cage", root.transform, "Restraint_Cage_Model");
            if (body == null || drain == null || cage == null || straps.Any(s => s == null)) return 0;
            if (body != null) GlowSlot(body, "filter_display", Glow("filter_readout", new Color(1f, 0.25f, 0.08f), 2f));
            // The cage falls about its own middle: a pivot there (the model's origin is the floor of the backboard).
            Bounds cb = cage.GetComponentInChildren<Renderer>().bounds;
            var pivot = new GameObject("Restraint_Cage_Pivot");
            pivot.transform.SetParent(root.transform, false);
            pivot.transform.position = cb.center;
            cage.transform.SetParent(pivot.transform, true);
            // The beat: the model's parts in place of the greybox pieces, which stop drawing.
            foreach (string n in new[] { "Frame_Base", "Frame_Back", "Frame_Brace", "Filter_Box", "Strap_Wrists", "Strap_Chest", "Strap_Hips", "Drain_Line", "Crown_Cage" })
                HideRenderers(frame.Find(n));
            restraint.straps = straps;
            restraint.drainLine = drain;
            restraint.cage = pivot.transform;
            EditorUtility.SetDirty(restraint);
            Rooms.Add("H1");
            return 6;
        }

        // ── H2: the collar computer; H4: the security card (round 633) ──

        private static int Collar(DemoRoom r)
        {
            Transform bench = r.Props.transform.Find("Bench");
            if (bench == null) return 0;
            Bounds b = bench.GetComponentsInChildren<Renderer>(true).Select(x => x.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
            GameObject obj = Spawn("collar_computer", r.Props.transform, "Collar_Computer");
            if (obj == null) return 0;
            obj.transform.SetPositionAndRotation(new Vector3(b.center.x - b.extents.x * 0.45f, b.max.y, b.center.z), Quaternion.Euler(0f, 160f, 0f));
            Rooms.Add("H2");
            return 1;
        }

        private static int Card(DemoRoom r)
        {
            ItemPickup card = r.Props.GetComponentsInChildren<ItemPickup>(true).FirstOrDefault(p => p.name == "Security_Card");
            if (card == null) return 0;
            GameObject obj = Spawn("security_card", card.transform, "Security_Card_Model");
            if (obj == null) return 0;
            Vector3 s = card.transform.lossyScale;
            obj.transform.localPosition = new Vector3(0f, -0.5f, 0f); // its foot on the pickup's foot
            obj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // the model stands on its edge: it lies flat where she drops it
            obj.transform.localScale = new Vector3(1f / s.x, 1f / s.z, 1f / s.y); // the turn swaps y and z: the world scale is 1
            Renderer own = card.GetComponent<Renderer>();
            if (own != null) own.enabled = false;
            Rooms.Add(r.Spec.Id);
            return 1;
        }

        // ── The save machines ────────────────────────────────────────

        private static int SaveMachines(DemoRoom r)
        {
            int n = 0;
            foreach (GlorifiedBody.Saving.SavePoint save in r.Root.GetComponentsInChildren<GlorifiedBody.Saving.SavePoint>(true))
            {
                GameObject obj = Spawn("save_machine", save.transform, "Save_Machine_Model");
                if (obj == null) continue;
                obj.transform.localPosition = Vector3.zero;
                obj.transform.localRotation = Quaternion.identity; // the greybox screen faces +z, as the model's front
                foreach (Transform child in save.transform)
                    if (child.name == "Cabinet" || child.name == "Screen") HideRenderers(child);
                GlowSlot(obj, "led", Glow("save_led", new Color(0.25f, 0.02f, 0.01f), 1.2f)); // the LED face, dim: the digits glow on it
                LedClock(obj); // sweep item 17: the time on the LED face
                Rooms.Add(r.Spec.Id);
                n++;
            }
            return n;
        }

        /// <summary>The clock digits (SaveMachineClock) on the LED face: the face is a material slot of the model, so its sub-mesh bounds place them.</summary>
        private static void LedClock(GameObject machine)
        {
            foreach (MeshRenderer r in machine.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length && i < mf.sharedMesh.subMeshCount; i++)
                {
                    if (mats[i] == null || !mats[i].name.ToLowerInvariant().Contains("led")) continue;
                    Bounds lb = mf.sharedMesh.GetSubMesh(i).bounds;
                    Vector3 c = r.transform.TransformPoint(lb.center);
                    Vector3 size = Vector3.Scale(lb.size, r.transform.lossyScale);
                    Vector3 front = machine.transform.forward; // the screen faces +z (Act1Unique.SaveMachines)
                    var go = new GameObject("Led_Clock");
                    go.transform.SetParent(machine.transform, false);
                    go.transform.position = c + front * (Mathf.Abs(Vector3.Dot(size, new Vector3(Mathf.Abs(front.x), Mathf.Abs(front.y), Mathf.Abs(front.z)))) * 0.5f + 0.004f);
                    go.transform.rotation = Quaternion.LookRotation(-front, Vector3.up);
                    TextMesh tm = go.AddComponent<TextMesh>();
                    tm.text = "00:00";
                    tm.anchor = TextAnchor.MiddleCenter;
                    tm.alignment = TextAlignment.Center;
                    tm.fontSize = 64;
                    tm.color = new Color(1f, 0.12f, 0.06f);
                    tm.font = SignText.LedFont(); // CANON (rounds 221 and 348): DSEG7 Classic, the official release v0.46 (SIL OFL 1.1)
                    if (tm.font != null) go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
                    float width = Mathf.Max(size.x * Mathf.Abs(front.z) + size.z * Mathf.Abs(front.x), 0.05f);
                    tm.characterSize = width / 5f / 6.4f; // five characters across the face (a TextMesh character is about 0.64 of fontSize/10 per unit)
                    go.AddComponent<GlorifiedBody.Saving.SaveMachineClock>();
                    return;
                }
            }
            Debug.LogWarning("[Act1Unique] a save machine with no LED face: no clock");
        }

        // ── The signs ────────────────────────────────────────────────

        /// <summary>
        /// The plate of each sign (RoomKit.Sign: a Plate and its Words): the T54 plate fitted to it, the words on its face. The T59 look
        /// (Act1Signs.Finish, at the end of the build) puts the plate texture of the group on its face, or takes it away for a sign
        /// with a texture of its own.
        /// </summary>
        private static int Signs(DemoRoom r)
        {
            int n = 0;
            foreach (Transform sign in r.Root.GetComponentsInChildren<Transform>(true).Where(t => t.Find("Plate") != null && t.Find("Words") != null).ToList())
            {
                Transform plate = sign.Find("Plate");
                if (PlateModel(sign, new Vector2(plate.localScale.x, plate.localScale.y)) == null) continue;
                Rooms.Add(r.Spec.Id);
                n++;
            }
            return n;
        }

        /// <summary>The T54 plate (sign_3x1 from a ratio of 2.4, else sign_2x1) fitted to a sign of this size; the greybox plate hidden.</summary>
        public static Transform PlateModel(Transform sign, Vector2 size)
        {
            string thing = size.x / Mathf.Max(0.01f, size.y) >= 2.4f ? "sign_3x1" : "sign_2x1";
            GameObject obj = Spawn(thing, sign, "Sign_Plate_Model");
            if (obj == null) return null;
            FitPlate(sign, obj, size);
            Transform plate = sign.Find("Plate");
            if (plate != null) plate.GetComponent<Renderer>().enabled = false;
            return obj.transform;
        }

        /// <summary>Fit the face of the T54 plate to the size (its depth stays), its back on the wall, the words on the new face.</summary>
        public static void FitPlate(Transform sign, GameObject obj, Vector2 size)
        {
            obj.transform.localPosition = Vector3.zero;
            obj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // its face (+Z) to the reader's side (the sign's -z)
            obj.transform.localScale = Vector3.one;
            Bounds lb = LocalBounds(sign, obj);
            obj.transform.localScale = new Vector3(size.x / Mathf.Max(0.01f, lb.size.x), size.y / Mathf.Max(0.01f, lb.size.y), 1f);
            lb = LocalBounds(sign, obj);
            obj.transform.localPosition += new Vector3(-lb.center.x, -lb.center.y, 0.02f - lb.max.z); // its back on the wall
            lb = LocalBounds(sign, obj);
            Transform words = sign.Find("Words");
            if (words != null) words.localPosition = new Vector3(words.localPosition.x, words.localPosition.y, lb.min.z - 0.003f); // the words on the new face
        }

        private static Bounds LocalBounds(Transform space, GameObject obj)
        {
            bool first = true;
            var b = new Bounds();
            foreach (MeshFilter mf in obj.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                foreach (Vector3 v in mf.sharedMesh.vertices)
                {
                    Vector3 p = space.InverseTransformPoint(mf.transform.TransformPoint(v));
                    if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
                }
            }
            return b;
        }
    }
}
#endif
