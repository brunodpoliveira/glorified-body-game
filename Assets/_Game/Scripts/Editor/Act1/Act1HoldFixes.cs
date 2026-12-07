#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The faults of Bruno's play of 2026-12-04 (the Hold and the pickups):
    ///   1. "Fix the placards near the hold (they are behind/below the glass and some are going over the wall and floating)": the airlock H5
    ///      is a glass cell, and its west wall is two narrow glass panels beside the round door. SECURITY CARD REQUIRED ran 0.28 m past the
    ///      corner post, out of the cell; the tube warning and the SEALED panel stood behind the posts and under the ring of the round door.
    ///      Then "make the signs bigger if possible; also the 100ft drop placard is also behind the glass": SECURITY CARD REQUIRED and
    ///      SEALED go on the glass door, inside the ring's opening (they slide away with it); the tube warning takes the top of the north
    ///      panel (HoldSigns). The floor sign lies on the glass floor, and the floor frame stops at its edges (FloorSign).
    ///   2. "Have card reader accept card of hold tube (as of now I need to be in the center of the tube to see prompt)": the reach of the
    ///      glass door was measured to the middle of its leaf, and the gurney by the door (a nearer Interactable of the same priority) took
    ///      the key. Now the reach is measured to the card reader on the wall, at a higher priority (AirlockReader).
    ///   3. "Have card readers be final object": every card reader (the airlock, the coded doors W3, W10 and S1) is the stock door keypad
    ///      (P107f, round 293) with a status LED. The white placeholder box keeps its collider; its renderer goes. LockedDoor colours the LED:
    ///      red until the card works there, green after (Readers).
    ///   4. "Make interactable objects like recorders, pills etc have no illumination like the physics objects", then "the interactable
    ///      objects should have no lighting, just like the physics objects; that way they're always visible and clearly demarcated no
    ///      matter what happens": every material of a pickup is unlit (Act1Logs.PickupMaterial, UnlitPickups). Round 618: the physics props are lit.
    /// Apply runs in the build after Act1PlayFixes.World. Patch applies it to the saved scenes (Act1 and the ward slice) with no rebuild:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1HoldFixes.Patch
    /// </summary>
    public static class Act1HoldFixes
    {
        public static string StillsDir => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/act1_slice/hold_fixes_2026-12-04");

        /// <summary>The stock model of every card reader (round 293, P107f: the fire door's control panel).</summary>
        public const string ReaderThing = "door_keypad";
        public const string ReaderModelSuffix = "_Model", ReaderLedSuffix = "_Led";
        /// <summary>The airlock reader: her reach to it, and its priority over the gurney and the signs near the door.</summary>
        public const float ReaderRange = 1.4f;
        public const int ReaderPriority = 2;
        /// <summary>The gaps round a sign on the glass: from a post or the casing, and from the ring of the round door.</summary>
        public const float PostGap = 0.03f, RingGap = 0.04f, OnGlass = 0.002f;
        /// <summary>The gate on the glass door that hides its signs when the card opens it.</summary>
        public const string ShutGate = "Gate_Door_Shut";
        /// <summary>The lockdown beacons of the airlock (T51 round 14, P112a): the stock model, the base of each over the floor.</summary>
        public const string BeaconThing = "warning_beacon";
        public const float BeaconBase = 2.30f, BeaconFromCorner = 0.40f;
        public static readonly string[] BeaconNames = { "Beacon_S", "Beacon_N" };
        public const string RoundWallName = "Wall_W_Round", ShownSuffix = "_Shown", PocketName = "Door_HT_Pocket";
        public const string RoundWallAsset = "Assets/_Game/Art/Rooms/Act1_Greybox/H5_Wall_Round.asset";
        public const string RoundLeafAsset = "Assets/_Game/Art/Rooms/Act1_Greybox/H5_Door_Leaf_Round.asset";

        private static readonly List<string> changes = new List<string>();
        public static IReadOnlyList<string> Changes => changes;

        // ── Helpers ──────────────────────────────────────────────────

        private static Bounds Shown(Transform t)
        {
            Bounds b = default;
            bool any = false;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeSelf || r.bounds.size.sqrMagnitude < 1e-8f) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) b = new Bounds(t.position, Vector3.zero);
            return b;
        }

        private static Transform Find(Component root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        // ── All of it ────────────────────────────────────────────────

        /// <summary>All the fixes in the open scene (the build, or a saved scene). Returns the renderers it moved or made.</summary>
        public static List<Renderer> Apply(IEnumerable<Room> rooms)
        {
            changes.Clear();
            List<Room> list = rooms.ToList();
            var touched = new List<Renderer>();
            Room h5 = list.FirstOrDefault(r => r.id == "H5");
            if (h5 != null)
            {
                RoundDoor(h5); // first: the signs read the leaf's new shape
                touched.AddRange(HoldSigns(h5));
                touched.AddRange(FloorSign(h5));
                touched.AddRange(Beacons(h5));
                AirlockReader(h5);
            }
            touched.AddRange(Readers());
            int unlit = UnlitPickups();
            changes.Add($"pickups\t{unlit} material slots of the pickups unlit");
            return touched;
        }

        /// <summary>The build (Act1World.Build, after Act1PlayFixes.World).</summary>
        public static void World(GameObject world)
        {
            List<Renderer> touched = Apply(world.GetComponentsInChildren<Room>(true));
            foreach (string c in changes) Debug.Log("[Act1HoldFixes] change\t" + c);
            Debug.Log($"[Act1HoldFixes] {touched.Count} renderers placed or made");
        }

        /// <summary>
        /// The saved scenes (Act1, then the ward slice) with all of it, no rebuild (nothing here is in the NavMesh). Then the stills.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1HoldFixes.Patch
        /// </summary>
        public static void Patch()
        {
            Debug.Log($"[Act1HoldFixes] the torus meshes get their normals from their shape: {Act1Details.SmoothToruses()} meshes");
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                List<Renderer> touched = Apply(Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None));
                Act1PlayFixes.Unhide(touched);
                foreach (string c in changes) Debug.Log("[Act1HoldFixes] change\t" + c);
                Debug.Log($"[Act1HoldFixes] {scene.name}: {touched.Count} renderers placed or made");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
            Probe("after");
        }

        // ── 1. The signs of the airlock ──────────────────────────────

        /// <summary>
        /// The signs of the airlock (Bruno, 2026-12-04: "make the signs bigger if possible"). The two glass panels beside the round door are
        /// narrow, so SECURITY CARD REQUIRED and SEALED go on the glass door itself, as vinyl, as large as the ring's opening lets them: they
        /// slide away with the door. The tube warning takes the top of the north panel, at the largest size that fits there. The floor sign
        /// lies on the glass floor (FloorSign). Each sign keeps its shape: one scale for the whole sign (plate, face, words).
        /// </summary>
        private static List<Renderer> HoldSigns(Room h5)
        {
            var touched = new List<Renderer>();
            LockedDoor door = h5.GetComponentsInChildren<LockedDoor>(true).FirstOrDefault(d => d.name == "Door_HT");
            Transform ring = Find(h5, "Round_Door_Ring");
            if (door == null || door.leaf == null) { changes.Add("H5\tno glass door: the signs stay"); return touched; }
            float w = DemoRoom.Wall * 0.5f;
            Vector3 o = h5.transform.position;
            float glassX = o.x + h5.rect.x + w + OnGlass; // the glass of the west wall (Act1Art: the wall line plus 2 mm)
            Bounds leaf = door.leaf.GetComponent<Renderer>().bounds;
            float casing = 0.09f; // the casing of the doorway, 8 cm, and a hair
            float northLo = leaf.max.z + casing, northHi = o.z + h5.rect.w - w - 0.025f - PostGap;
            Transform head = Find(h5, "Head_W_00");
            float top = (head != null ? head.GetComponent<Renderer>().bounds.min.y : o.y + 2.84f) - 0.03f;
            // The camera that looks at this wall (from the far end of the cell) shows the whole sign: its top 5 cm under the frame's top.
            FixedCamera view = h5.GetComponentsInChildren<FixedCamera>(true).OrderByDescending(c => Vector3.Dot(c.transform.forward, Vector3.left)).FirstOrDefault();
            if (view != null && Vector3.Dot(view.transform.forward, Vector3.left) > 0.5f)
            {
                Vector3 f = view.transform.forward;
                float pitch = Mathf.Atan2(f.y, new Vector2(f.x, f.z).magnitude) * Mathf.Rad2Deg + view.fieldOfView * 0.5f;
                float frameTop = view.transform.position.y + (view.transform.position.x - glassX) * Mathf.Tan(pitch * Mathf.Deg2Rad);
                top = Mathf.Min(top, frameTop - 0.05f);
            }
            Bounds rb = ring != null ? ring.GetComponent<Renderer>().bounds : new Bounds(leaf.center, new Vector3(0.37f, 3.47f, 3.47f));
            Vector2 rc = new Vector2(rb.center.z, rb.center.y);
            float rOut = rb.extents.y + RingGap, rIn = rb.extents.y - rb.size.x - RingGap; // the ring's tube is as thick as the ring is deep

            // The door: a holder at world scale 1 on the leaf (the leaf is a scaled box), the SEALED sign under a gate of the lockdown.
            Transform holder = Holder(door.leaf, "Leaf_Signs");
            // The open door slides into the wall, but the wall does not hold the signs whole: they hide when the card opens the door (Bruno,
            // 2026-12-04: "they disappear when it is unlocked right? otherwise they'll just keep floating in mid-air").
            Transform shutT = holder.Find(ShutGate);
            if (shutT == null) { shutT = new GameObject(ShutGate).transform; shutT.SetParent(holder, false); }
            shutT.localPosition = Vector3.zero;
            shutT.localRotation = Quaternion.identity;
            shutT.localScale = Vector3.one;
            FlagGate shut = shutT.GetComponent<FlagGate>();
            if (shut == null) shut = shutT.gameObject.AddComponent<FlagGate>();
            shut.flag = string.IsNullOrEmpty(door.openedFlag) ? DemoHold.AirlockOpen : door.openedFlag;
            shut.showWhenRaised = false;
            EditorUtility.SetDirty(shut);
            holder = shutT;
            Transform card = Find(h5, "Sign_Card_Door"), sealedSign = Find(h5, "Sign_Sealed");
            float cardBottom = DoorSign(card, holder, leaf, rc, rIn, 1.98f, 1.7f, touched);
            if (sealedSign != null)
            {
                FlagGate oldGate = sealedSign.GetComponentInParent<FlagGate>(true);
                Transform gateT = Find(h5, "Gate_Lockdown_Door");
                if (gateT == null) gateT = new GameObject("Gate_Lockdown_Door").transform;
                gateT.SetParent(holder, false);
                gateT.localPosition = Vector3.zero;
                gateT.localRotation = Quaternion.identity;
                gateT.localScale = Vector3.one;
                FlagGate gate = gateT.GetComponent<FlagGate>() ?? gateT.gameObject.AddComponent<FlagGate>();
                if (oldGate != null && oldGate != gate) { gate.flag = oldGate.flag; gate.showWhenRaised = oldGate.showWhenRaised; }
                else if (oldGate == null) { gate.flag = DemoHold.Lockdown; gate.showWhenRaised = true; }
                EditorUtility.SetDirty(gate);
                DoorSign(sealedSign, gateT, leaf, rc, rIn, cardBottom - 0.08f, 1.2f, touched);
            }

            // The north panel: the tube warning, at its top (the beacons are on the side walls: Beacons).
            Transform tube = Find(h5, "Sign_Tube_Warning");
            if (tube != null)
            {
                Unscaled(tube, out float wide, out float tall);
                float k = 1f, zLo = northLo;
                for (; k > 0.3f; k -= 0.01f)
                {
                    float yLo = top - tall * k;
                    float near = Mathf.Clamp(rc.y, yLo, top) - rc.y;
                    float half = near * near < rOut * rOut ? Mathf.Sqrt(rOut * rOut - near * near) : 0f;
                    zLo = Mathf.Max(northLo, rc.x + half);
                    if (northHi - zLo >= wide * k) break;
                }
                Put(tube, Mathf.Min(1f, k), glassX - OnGlass, (zLo + northHi) * 0.5f, top, touched);
            }
            return touched;
        }

        /// <summary>A child of a scaled thing at world scale 1 (a sign on the leaf keeps its shape).</summary>
        private static Transform Holder(Transform parent, string name)
        {
            Transform h = parent.Find(name);
            if (h == null) { h = new GameObject(name).transform; h.SetParent(parent, false); }
            h.localPosition = Vector3.zero;
            h.localRotation = Quaternion.identity;
            Vector3 ls = parent.lossyScale;
            h.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
            return h;
        }

        /// <summary>The size of a sign at scale 1 (its width along z, its height), facing the room (+x).</summary>
        private static void Unscaled(Transform sign, out float wide, out float tall)
        {
            List<GameObject> shut = Wake(sign);
            sign.localScale = Vector3.one;
            Bounds b0 = Shown(sign);
            wide = b0.size.z;
            tall = b0.size.y;
            foreach (GameObject g in shut) g.SetActive(false);
        }

        /// <summary>Turns on a sign and its parents that are off (a gate of the lockdown), so its bounds are real. Returns what to turn off.</summary>
        private static List<GameObject> Wake(Transform sign)
        {
            var shut = new List<GameObject>();
            for (Transform t = sign; t != null; t = t.parent)
                if (!t.gameObject.activeSelf) { shut.Add(t.gameObject); t.gameObject.SetActive(true); }
            return shut;
        }

        /// <summary>A sign at scale k, its back on the plane x, its middle at z, its top at y.</summary>
        private static void Put(Transform sign, float k, float x, float z, float yTop, List<Renderer> touched)
        {
            List<GameObject> shut = Wake(sign);
            sign.localScale = Vector3.one * k;
            Bounds b = Shown(sign);
            sign.position += new Vector3(x + OnGlass - b.min.x, yTop - b.max.y, z - b.center.z);
            Bounds a = Shown(sign);
            changes.Add($"H5\t{sign.name}\tscale {k:0.00}: {a.size.z:0.00} x {a.size.y:0.00} m, z {a.min.z:0.00} to {a.max.z:0.00}, y {a.min.y:0.00} to {a.max.y:0.00}, on {sign.parent.name}");
            foreach (GameObject g in shut) g.SetActive(false);
            touched.AddRange(sign.GetComponentsInChildren<Renderer>(true));
            SignWords info = sign.GetComponent<SignWords>();
            if (info != null) EditorUtility.SetDirty(info);
            EditorUtility.SetDirty(sign);
        }

        /// <summary>
        /// A sign on the glass door: on the leaf's face, in the middle of the leaf, at most maxWide wide, all of it inside the ring's opening
        /// and clear of the casings. Returns its bottom.
        /// </summary>
        private static float DoorSign(Transform sign, Transform holder, Bounds leaf, Vector2 rc, float rIn, float yTop, float maxWide, List<Renderer> touched)
        {
            if (sign == null) return yTop;
            sign.SetParent(holder, true); // it keeps its turn: it faces the room, as on the wall
            Unscaled(sign, out float wide, out float tall);
            float span = leaf.size.z - 2f * 0.12f; // the casings overlap the leaf's edges
            float k = Mathf.Min(maxWide, span) / wide;
            for (; k > 0.3f; k -= 0.01f)
            {
                float hz = wide * k * 0.5f, yLo = yTop - tall * k;
                bool inside = true;
                foreach (float y in new[] { yLo, yTop })
                    if (new Vector2(hz, y - rc.y).magnitude > rIn) inside = false;
                if (inside) break;
            }
            Put(sign, k, leaf.max.x, leaf.center.z, yTop, touched);
            return yTop - tall * k;
        }

        // ── 1b. The floor sign on the glass floor ────────────────────

        /// <summary>
        /// "The 100ft drop placard is also behind the glass" (Bruno, 2026-12-04): the decal lay 2 mm over the floor, and the glass floor of the
        /// cell lies at 3 mm: the glass was over it, and two white bars of the floor frame crossed it. Now it lies 2 mm on the glass, and the
        /// bars stop at its edges (vinyl on the glass between the frames).
        /// </summary>
        private static List<Renderer> FloorSign(Room h5)
        {
            var touched = new List<Renderer>();
            Transform sign = Find(h5, "Sign_Gap");
            Transform glass = Find(h5, "Glass_Floor");
            Renderer face = sign != null ? sign.Find("Face")?.GetComponent<Renderer>() : null;
            if (face == null || glass == null) { changes.Add("H5\tSign_Gap\tno floor sign or no glass floor"); return touched; }
            float y = glass.GetComponent<Renderer>().bounds.max.y + OnGlass;
            sign.position += Vector3.up * (y - face.bounds.center.y);
            Bounds fp = face.bounds;
            fp.Expand(new Vector3(0.01f, 0f, 0.01f));
            int cut = 0;
            foreach (Renderer bar in h5.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Floor_Frame_") && !r.name.EndsWith("_b")).ToList())
            {
                Bounds b = bar.bounds;
                if (b.max.x <= fp.min.x || b.min.x >= fp.max.x || b.max.z <= fp.min.z || b.min.z >= fp.max.z) continue;
                bool alongX = b.size.x >= b.size.z;
                float a0 = alongX ? b.min.x : b.min.z, a1 = alongX ? b.max.x : b.max.z, c0 = alongX ? fp.min.x : fp.min.z, c1 = alongX ? fp.max.x : fp.max.z;
                Transform t = bar.transform;
                Vector3 scale = t.localScale, centre = b.center;
                float ratio = (alongX ? scale.x : scale.z) / (a1 - a0); // local scale per metre
                void Piece(Transform p, float from, float to)
                {
                    float len = to - from, mid = (from + to) * 0.5f;
                    p.localScale = alongX ? new Vector3(len * ratio, scale.y, scale.z) : new Vector3(scale.x, scale.y, len * ratio);
                    p.position = alongX ? new Vector3(mid, centre.y, centre.z) : new Vector3(centre.x, centre.y, mid);
                    EditorUtility.SetDirty(p);
                }
                bool first = c0 - a0 > 0.02f, second = a1 - c1 > 0.02f;
                if (first && second)
                {
                    GameObject b2 = Object.Instantiate(bar.gameObject, t.parent);
                    b2.name = t.name + "_b";
                    Piece(b2.transform, c1, a1);
                    touched.Add(b2.GetComponent<Renderer>());
                }
                if (first) Piece(t, a0, c0);
                else if (second) Piece(t, c1, a1);
                else bar.enabled = false;
                touched.Add(bar);
                cut++;
            }
            touched.AddRange(sign.GetComponentsInChildren<Renderer>(true));
            changes.Add($"H5\tSign_Gap\t2 mm on the glass floor (y {y:0.000}), {cut} floor frame bars stop at its edges");
            return touched;
        }

        // ── 1c. The round door: no casings, a round leaf ─────────────

        /// <summary>
        /// The round door of the airlock (Bruno, 2026-12-04: "is there a final object for the placeholder red alarm + vertical struts?", then
        /// "both"). The struts are the casings every doorway gets (Act1Art): the round door has its own ring, so they go. The glass leaf was a
        /// box 2.4 x 2.9 m, taller than the ring's opening: its corners showed when the casings went. Now the leaf is a disc 8 cm larger
        /// than the opening, cut at the floor, so its edge is behind the ring. Its box collider stays (the doorway stays shut).
        /// </summary>
        private static void RoundDoor(Room h5)
        {
            LockedDoor door = h5.GetComponentsInChildren<LockedDoor>(true).FirstOrDefault(d => d.name == "Door_HT");
            Transform ring = Find(h5, "Round_Door_Ring");
            if (door == null || door.leaf == null || ring == null) { changes.Add("H5\tno round door"); return; }
            Bounds rb = ring.GetComponent<Renderer>().bounds;
            Bounds near = rb;
            near.Expand(new Vector3(0.6f, 0f, 0.2f));
            int gone = 0;
            foreach (Transform t in h5.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Casing_")).ToList())
            {
                Renderer r = t.GetComponent<Renderer>();
                if (r == null || !near.Intersects(r.bounds)) continue;
                Object.DestroyImmediate(t.gameObject);
                gone++;
            }
            changes.Add("H5\tWall_W_Round\t" + RoundWall(h5, rb, rb.extents.y - rb.size.x + 0.04f));

            Transform leaf = door.leaf;
            if (leaf.GetComponent<LockedDoor>() == null && leaf.GetComponent<MeshFilter>() is MeshFilter mf)
            {
                float radius = rb.extents.y - rb.size.x + 0.08f, floor = h5.BaseY + 0.005f;
                Vector3 c = new Vector3(leaf.position.x, rb.center.y, rb.center.z);
                const int n = 64;
                var v = new List<Vector3>();
                var uv = new List<Vector2>();
                var nrm = new List<Vector3>();
                var tri = new List<int>();
                Vector3 Local(float z, float y, float side) { Vector3 q = leaf.InverseTransformPoint(new Vector3(c.x, y, z)); q.x = side; return q; }
                Vector3[] rim = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2f / n;
                    rim[i] = new Vector3(0f, Mathf.Max(floor, c.y + Mathf.Sin(a) * radius), c.z + Mathf.Cos(a) * radius);
                }
                foreach (float side in new[] { 0.5f, -0.5f }) // the faces: +x (the room) and -x (the tube)
                {
                    int centre = v.Count;
                    v.Add(Local(c.z, c.y, side)); uv.Add(new Vector2(0.5f, 0.5f)); nrm.Add(new Vector3(Mathf.Sign(side), 0f, 0f));
                    for (int i = 0; i < n; i++)
                    {
                        v.Add(Local(rim[i].z, rim[i].y, side));
                        uv.Add(new Vector2(0.5f + (rim[i].z - c.z) / (2f * radius), 0.5f + (rim[i].y - c.y) / (2f * radius)));
                        nrm.Add(new Vector3(Mathf.Sign(side), 0f, 0f));
                    }
                    for (int i = 0; i < n; i++)
                    {
                        int a0 = centre + 1 + i, a1 = centre + 1 + (i + 1) % n;
                        if (side > 0f) tri.AddRange(new[] { centre, a1, a0 }); else tri.AddRange(new[] { centre, a0, a1 });
                    }
                }
                for (int i = 0; i < n; i++) // the edge
                {
                    int b = v.Count;
                    Vector3 p0 = rim[i], p1 = rim[(i + 1) % n];
                    Vector3 out0 = new Vector3(0f, p0.y - c.y, p0.z - c.z).normalized, out1 = new Vector3(0f, p1.y - c.y, p1.z - c.z).normalized;
                    v.Add(Local(p0.z, p0.y, 0.5f)); v.Add(Local(p1.z, p1.y, 0.5f)); v.Add(Local(p1.z, p1.y, -0.5f)); v.Add(Local(p0.z, p0.y, -0.5f));
                    nrm.Add(out0); nrm.Add(out1); nrm.Add(out1); nrm.Add(out0);
                    uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
                    tri.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                }
                Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(RoundLeafAsset);
                bool fresh = mesh == null;
                if (fresh) mesh = new Mesh();
                mesh.Clear();
                mesh.name = "H5_Door_Leaf_Round";
                mesh.SetVertices(v);
                mesh.SetNormals(nrm);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(tri, 0);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                if (fresh) AssetDatabase.CreateAsset(mesh, RoundLeafAsset); else EditorUtility.SetDirty(mesh);
                mf.sharedMesh = mesh;
                EditorUtility.SetDirty(mf);
                Bounds lb = leaf.GetComponent<Renderer>().bounds;
                changes.Add($"H5\tDoor_HT\tthe leaf is a disc of radius {radius:0.00} m (z {lb.min.z:0.00} to {lb.max.z:0.00}, y {lb.min.y:0.00} to {lb.max.y:0.00}); {gone} casings gone");

                // The open leaf: the 2.5 m slide of the square leaf left a crescent of the disc in the hole, and the disc stood out of the
                // wall past the cell, in the air (seen through the north glass). Now it slides past the hole by 11 cm, into a steel pocket
                // outside the cell.
                float hole = rb.extents.y - rb.size.x + 0.04f;
                float dir = door.openOffset.z < 0f ? -1f : 1f;
                float slide = radius + hole + 0.11f;
                door.openOffset = new Vector3(0f, 0f, dir * slide);
                EditorUtility.SetDirty(door);
                float w = DemoRoom.Wall * 0.5f;
                Vector3 o = h5.transform.position;
                float zEnd = dir > 0f ? o.z + h5.rect.w + w : o.z + h5.rect.y - w;
                float zFar = c.z + dir * (slide + radius + 0.06f);
                Transform room = Find(h5, "[Room]") ?? h5.transform;
                Transform oldPocket = Find(h5, PocketName);
                if (oldPocket != null) Object.DestroyImmediate(oldPocket.gameObject);
                Renderer wall = h5.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.StartsWith("Wall_W_"));
                float x0 = wall != null ? wall.bounds.min.x : leaf.position.x - w, x1 = wall != null ? wall.bounds.max.x : leaf.position.x + w;
                float top = lb.max.y + 0.06f;
                Vector3 mid = room.InverseTransformPoint(new Vector3((x0 + x1) * 0.5f, (h5.BaseY + top) * 0.5f, (zEnd + zFar) * 0.5f));
                GameObject pocket = RoomKit.Box(room.gameObject, PocketName, mid, new Vector3(x1 - x0, top - h5.BaseY, Mathf.Abs(zFar - zEnd)));
                Object.DestroyImmediate(pocket.GetComponent<Collider>());
                if (wall != null) pocket.GetComponent<Renderer>().sharedMaterial = wall.sharedMaterial;
                changes.Add($"H5\tDoor_HT\tthe leaf slides {dir * slide:0.00} m (its edge clears the hole by 11 cm) into {PocketName}, z {Mathf.Min(zEnd, zFar):0.00} to {Mathf.Max(zEnd, zFar):0.00}, outside the cell");
            }
        }

        /// <summary>
        /// The west wall had a square gap (z 34.30 to 36.70), narrower than the ring's opening (z 34.14 to 36.86): its two dark end
        /// faces and the two white glass posts on them stood in the circle as struts (Bruno: "the edge of the wall has this black
        /// material and that's what we're seeing"). Now one wall piece with a round hole fills the square of the ring. Its hole is 4 cm
        /// wider than the ring's opening (the ring hides its edge) and 4 cm smaller than the leaf (the wall hides the leaf's rim). The old
        /// wall boxes keep their colliders, with their renderers off, and a visual box shows each part outside the ring.
        /// </summary>
        private static string RoundWall(Room h5, Bounds rb, float hole)
        {
            Renderer first = h5.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.StartsWith("Wall_W_") && !r.name.EndsWith(ShownSuffix) && r.name != RoundWallName);
            if (first == null) return "no west wall";
            Transform parent = first.transform.parent;
            foreach (Transform old in parent.Cast<Transform>().Where(t => t.name == RoundWallName || t.name.EndsWith(ShownSuffix)).ToList())
                Object.DestroyImmediate(old.gameObject);
            float z0 = rb.min.z, z1 = rb.max.z;
            bool InRing(Bounds b) => b.max.z > z0 + 0.01f && b.min.z < z1 - 0.01f;
            List<Renderer> walls = parent.Cast<Transform>().Select(t => t.GetComponent<Renderer>())
                .Where(r => r != null && r.name.StartsWith("Wall_W_") && InRing(r.bounds)).ToList();
            if (walls.Count == 0) return "no west wall in the ring";
            Material mat = walls[0].sharedMaterial;
            float x0 = walls.Min(r => r.bounds.min.x), x1 = walls.Max(r => r.bounds.max.x);
            float y0 = walls.Min(r => r.bounds.min.y), y1 = walls.Max(r => r.bounds.max.y);
            int off = 0;
            void Shown(Renderer w, float za, float zb)
            {
                if (zb - za < 0.005f) return;
                Bounds b = w.bounds;
                Vector3 mid = parent.InverseTransformPoint(new Vector3(b.center.x, b.center.y, (za + zb) * 0.5f));
                GameObject box = RoomKit.Box(parent.gameObject, w.name + ShownSuffix, mid, new Vector3(b.size.x, b.size.y, zb - za));
                Object.DestroyImmediate(box.GetComponent<Collider>());
                box.GetComponent<Renderer>().sharedMaterial = w.sharedMaterial;
            }
            foreach (Renderer w in walls)
            {
                Bounds b = w.bounds;
                w.enabled = false; off++;
                Shown(w, b.min.z, Mathf.Min(b.max.z, z0));
                Shown(w, Mathf.Max(b.min.z, z1), b.max.z);
            }
            // The lintel and the white face over the old gap, and the glass posts on its edges: all in the circle.
            foreach (Renderer r in h5.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && InRing(r.bounds) && r.bounds.max.x > x0 - 0.01f && r.bounds.min.x < x1 + 0.08f
                && (r.name.StartsWith("Lintel_W_") || r.name.StartsWith("Face_Over_W_") || r.name.StartsWith("Post_W_"))).ToList())
            { r.enabled = false; off++; }

            // The mesh: a ring of quads from the circle to the square, the rays through the four corners added.
            Vector2 c = new Vector2(rb.center.z, rb.center.y);
            var angles = new List<float>();
            const int n = 64;
            for (int i = 0; i < n; i++) angles.Add(i * Mathf.PI * 2f / n);
            foreach (Vector2 k in new[] { new Vector2(z0, y0), new Vector2(z1, y0), new Vector2(z1, y1), new Vector2(z0, y1) })
                angles.Add(Mathf.Repeat(Mathf.Atan2(k.y - c.y, k.x - c.x), Mathf.PI * 2f));
            angles.Sort();
            int m = angles.Count;
            var inner = new Vector2[m];
            var outer = new Vector2[m];
            for (int i = 0; i < m; i++)
            {
                Vector2 d = new Vector2(Mathf.Cos(angles[i]), Mathf.Sin(angles[i]));
                float t = float.MaxValue;
                if (d.x > 1e-5f) t = Mathf.Min(t, (z1 - c.x) / d.x);
                if (d.x < -1e-5f) t = Mathf.Min(t, (z0 - c.x) / d.x);
                if (d.y > 1e-5f) t = Mathf.Min(t, (y1 - c.y) / d.y);
                if (d.y < -1e-5f) t = Mathf.Min(t, (y0 - c.y) / d.y);
                outer[i] = c + d * t;
                inner[i] = c + d * Mathf.Min(hole, t);
                inner[i].y = Mathf.Max(y0, inner[i].y);
            }
            var v = new List<Vector3>();
            var nrm = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            Vector3 P(float x, Vector2 zy) => parent.InverseTransformPoint(new Vector3(x, zy.y, zy.x));
            foreach (float x in new[] { x1, x0 }) // the room face (+x), then the tube face (-x)
            {
                Vector3 nx = parent.InverseTransformDirection(new Vector3(x == x1 ? 1f : -1f, 0f, 0f));
                for (int i = 0; i < m; i++)
                {
                    int j = (i + 1) % m, b = v.Count;
                    foreach (Vector2 q in new[] { inner[i], inner[j], outer[j], outer[i] }) { v.Add(P(x, q)); nrm.Add(nx); uv.Add(new Vector2(q.x, q.y)); }
                    // Clockwise from the +x side: (in_i, out_j, out_i) and (in_i, in_j, out_j).
                    if (x == x1) tri.AddRange(new[] { b, b + 2, b + 3, b, b + 1, b + 2 });
                    else tri.AddRange(new[] { b, b + 3, b + 2, b, b + 2, b + 1 });
                }
            }
            for (int i = 0; i < m; i++) // the hole's edge, its face to the centre
            {
                int j = (i + 1) % m, b = v.Count;
                if ((inner[i] - inner[j]).sqrMagnitude < 1e-8f) continue;
                Vector3 in0 = parent.InverseTransformDirection(new Vector3(0f, c.y - inner[i].y, c.x - inner[i].x).normalized);
                Vector3 in1 = parent.InverseTransformDirection(new Vector3(0f, c.y - inner[j].y, c.x - inner[j].x).normalized);
                v.Add(P(x1, inner[i])); v.Add(P(x1, inner[j])); v.Add(P(x0, inner[j])); v.Add(P(x0, inner[i]));
                nrm.Add(in0); nrm.Add(in1); nrm.Add(in1); nrm.Add(in0);
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
                tri.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(RoundWallAsset);
            bool fresh = mesh == null;
            if (fresh) mesh = new Mesh();
            mesh.Clear();
            mesh.name = RoundWallName;
            mesh.SetVertices(v);
            mesh.SetNormals(nrm);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            if (fresh) AssetDatabase.CreateAsset(mesh, RoundWallAsset); else EditorUtility.SetDirty(mesh);
            var go = new GameObject(RoundWallName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return $"a wall with a round hole of radius {hole:0.00} m fills z {z0:0.00} to {z1:0.00}, y {y0:0.00} to {y1:0.00}; {off} renderers off (the old wall boxes in the ring, the lintel, the face and the posts over the gap)";
        }

        // ── 1d. The lockdown beacons ─────────────────────────────────

        /// <summary>
        /// The red bar over the round door was a greybox (DemoHold: Lockdown_Lamp). Now two stock beacons (T51 round 14, P112a, its dome
        /// painted red) stand on steel brackets on the side walls (south and north), 40 cm from the west corners, always there. On the west
        /// wall the north one pushed the tube warning down to 0.61 m (Bruno, 2026-12-04: "move them to the side walls"). In the lockdown
        /// the gate lights each lamp and turns a red beam round it (Spinner); the red room light of the lockdown stays (Lockdown_Light).
        /// </summary>
        private static List<Renderer> Beacons(Room h5)
        {
            var touched = new List<Renderer>();
            Transform ring = Find(h5, "Round_Door_Ring");
            Transform gate = Find(h5, "Gate_Lockdown");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Act1Art.PropsFolder}/{BeaconThing}/PF_Shared_{BeaconThing}.prefab");
            if (ring == null || gate == null || prefab == null) { changes.Add($"H5\tbeacons\tnot placed (ring {ring != null}, gate {gate != null}, prefab {prefab != null})"); return touched; }
            Transform bar = Find(h5, "Lockdown_Lamp");
            if (bar != null) Object.DestroyImmediate(bar.gameObject);
            float w = DemoRoom.Wall * 0.5f;
            Vector3 o = h5.transform.position;
            float glassX = o.x + h5.rect.x + w + OnGlass;
            float baseY = h5.BaseY + BeaconBase;
            float southFace = o.z + h5.rect.y + w + OnGlass, northFace = o.z + h5.rect.w - w - OnGlass;
            Transform props = Find(h5, "[Props]") ?? h5.transform;
            Transform head = Find(h5, "Head_W_00");
            Material steel = head != null ? head.GetComponent<Renderer>().sharedMaterial : null;
            Material lampOn = Act1Art.Emissive("beacon_lamp_on", new Color(1f, 0.04f, 0.02f), 1.2f);
            foreach (string n in BeaconNames)
            {
                foreach (Transform old in h5.GetComponentsInChildren<Transform>(true).Where(t => t.name == n || t.name == n + "_Bracket" || t.name == n + "_On").ToList())
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                bool south = n.EndsWith("_S");
                float face = south ? southFace : northFace, into = south ? 1f : -1f;
                float x = glassX + BeaconFromCorner, z = face + into * 0.13f;
                // The bracket: a steel shelf 20 x 20 cm, 2 cm thick, and its plate on the side wall.
                var bracket = new GameObject(n + "_Bracket");
                bracket.transform.SetParent(props, false);
                bracket.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // its parts at world places
                GameObject shelf = RoomKit.Box(bracket, "Shelf", new Vector3(x, baseY - 0.01f, face + into * 0.1f), new Vector3(0.2f, 0.02f, 0.2f));
                GameObject plate = RoomKit.Box(bracket, "Plate", new Vector3(x, baseY - 0.08f, face + into * 0.006f), new Vector3(0.12f, 0.14f, 0.012f));
                foreach (GameObject g in new[] { shelf, plate })
                {
                    Object.DestroyImmediate(g.GetComponent<Collider>());
                    Renderer r = g.GetComponent<Renderer>();
                    if (steel != null) r.sharedMaterial = steel;
                    touched.Add(r);
                }
                var beacon = (GameObject)PrefabUtility.InstantiatePrefab(prefab, props);
                beacon.name = n;
                beacon.transform.SetPositionAndRotation(new Vector3(x, baseY, z), Quaternion.Euler(0f, south ? 30f : -30f, 0f));
                foreach (Collider col in beacon.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                touched.AddRange(beacon.GetComponentsInChildren<Renderer>(true));
                // On in the lockdown: the lamp in the dome, and a beam that turns.
                Bounds bb = Shown(beacon.transform);
                var on = new GameObject(n + "_On");
                on.transform.SetParent(gate, false);
                on.transform.position = new Vector3(bb.center.x, bb.min.y + bb.size.y * 0.55f, bb.center.z);
                GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                lamp.name = "Lamp";
                Object.DestroyImmediate(lamp.GetComponent<Collider>());
                lamp.transform.SetParent(on.transform, false);
                lamp.transform.localScale = Vector3.one * 0.07f;
                Renderer lr = lamp.GetComponent<Renderer>();
                lr.sharedMaterial = lampOn;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                touched.Add(lr);
                var turn = new GameObject("Beam");
                turn.transform.SetParent(on.transform, false);
                var spin = turn.AddComponent<GlorifiedBody.Rendering.Spinner>();
                spin.axis = Vector3.up;
                spin.degreesPerSecond = south ? 240f : -240f;
                var beamT = new GameObject("Light");
                beamT.transform.SetParent(turn.transform, false);
                beamT.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
                Light beam = beamT.AddComponent<Light>();
                beam.type = LightType.Spot;
                beam.color = new Color(1f, 0.1f, 0.05f);
                beam.range = 7f;
                beam.spotAngle = 45f;
                beam.intensity = 4f;
                beam.shadows = LightShadows.None;
                changes.Add($"H5\t{n}\tthe stock beacon at ({x:0.00}, {baseY:0.00}, {z:0.00}), {bb.size.x:0.00} x {bb.size.y:0.00} m, on its bracket; its lamp and beam in the lockdown");
            }
            changes.Add("H5\tLockdown_Lamp\t" + (bar != null ? "the greybox bar is gone" : "no bar"));
            return touched;
        }

        // ── 2. The airlock's reader takes the card ───────────────────

        private static void AirlockReader(Room h5)
        {
            LockedDoor door = h5.GetComponentsInChildren<LockedDoor>(true).FirstOrDefault(d => d.name == "Door_HT");
            Transform reader = Find(h5, "Card_Reader_Airlock");
            if (door == null || reader == null) { changes.Add("H5\tno airlock door or reader"); return; }
            door.point = reader;
            door.range = ReaderRange;
            door.priority = ReaderPriority;
            EditorUtility.SetDirty(door);
            changes.Add($"H5\tDoor_HT\tthe key reaches the door at its reader {reader.position}, {ReaderRange} m, priority {ReaderPriority}");
        }

        // ── 3. The readers are the stock keypad ──────────────────────

        /// <summary>Every card reader of the scene: the stock keypad on its wall, a status LED, the placeholder box hidden.</summary>
        private static List<Renderer> Readers()
        {
            var touched = new List<Renderer>();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Act1Art.PropsFolder}/{ReaderThing}/PF_Shared_{ReaderThing}.prefab");
            if (prefab == null) { changes.Add("readers\tno keypad prefab"); return touched; }
            Material led = ItemAssets.UnlitMaterial("reader_led", LockedDoor.ReaderRed);
            Physics.SyncTransforms();
            Transform[] boxes = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name.StartsWith("Card_Reader_") && !t.name.EndsWith(ReaderModelSuffix) && !t.name.EndsWith(ReaderLedSuffix) && t.GetComponent<MeshRenderer>() != null).ToArray();
            foreach (Transform box in boxes)
            {
                Transform parent = box.parent;
                MeshRenderer boxR = box.GetComponent<MeshRenderer>();
                Transform oldLed = parent.Find(box.name + ReaderLedSuffix);
                Renderer oldLedR = oldLed != null ? oldLed.GetComponent<Renderer>() : null;
                List<LockedDoor> owners = Object.FindObjectsByType<LockedDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(d => (d.reader != null && (d.reader == boxR || d.reader == oldLedR)) || (box.name == "Card_Reader_Airlock" && d.name == "Door_HT")).ToList();
                foreach (string old in new[] { box.name + ReaderModelSuffix, box.name + ReaderLedSuffix })
                {
                    Transform was = parent.Find(old);
                    if (was != null) Object.DestroyImmediate(was.gameObject);
                }
                // Its wall: the thin side of the box, the back where a solid stands within 10 cm.
                Vector3 s = box.lossyScale;
                Vector3 axis = Mathf.Abs(s.x) < Mathf.Abs(s.z) ? box.right : box.forward;
                float thick = Mathf.Min(Mathf.Abs(s.x), Mathf.Abs(s.z));
                Vector3 face = Facing(box, axis, thick);
                Vector3 wall = box.position - face * thick * 0.5f;
                // The keypad: its front (+z) out of the wall, its back on the wall, its middle where the box was.
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                model.name = box.name + ReaderModelSuffix;
                model.transform.SetParent(parent, false);
                model.transform.SetPositionAndRotation(box.position, Quaternion.LookRotation(face, Vector3.up));
                model.transform.localScale = new Vector3(1f / parent.lossyScale.x, 1f / parent.lossyScale.y, 1f / parent.lossyScale.z);
                foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                Bounds mb = Shown(model.transform);
                float back = Vector3.Dot(mb.center, face) - Mathf.Abs(Vector3.Dot(mb.extents, Abs(face)));
                Vector3 lateral = Vector3.ProjectOnPlane(box.position - mb.center, face);
                lateral.y = 0f;
                model.transform.position += face * (Vector3.Dot(wall, face) + 0.002f - back) + Vector3.up * (box.position.y - mb.center.y) + lateral;
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = false;
                mb = Shown(model.transform);
                float front = Vector3.Dot(mb.center, face) + Mathf.Abs(Vector3.Dot(mb.extents, Abs(face)));
                // The LED: a small lamp over the keypad's face, near its top.
                GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(lamp.GetComponent<Collider>());
                lamp.name = box.name + ReaderLedSuffix;
                lamp.transform.SetParent(parent, false);
                Vector3 at = new Vector3(mb.center.x, mb.max.y - 0.025f, mb.center.z);
                at += face * (front + 0.003f - Vector3.Dot(at, face));
                lamp.transform.SetPositionAndRotation(at, Quaternion.LookRotation(face, Vector3.up));
                lamp.transform.localScale = new Vector3(0.035f / parent.lossyScale.x, 0.012f / parent.lossyScale.y, 0.006f / parent.lossyScale.z);
                Renderer lampR = lamp.GetComponent<Renderer>();
                lampR.sharedMaterial = led;
                lampR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lamp.isStatic = false;
                // The placeholder box: its collider stays (the scan and the tests find it by name), it no longer shows.
                boxR.enabled = false;
                foreach (LockedDoor d in owners)
                {
                    d.reader = lampR;
                    EditorUtility.SetDirty(d);
                }
                touched.AddRange(model.GetComponentsInChildren<Renderer>(true));
                touched.Add(lampR);
                changes.Add($"reader\t{box.name}\tthe stock keypad, {mb.size.x:0.00} x {mb.size.y:0.00} x {mb.size.z:0.00} m, facing {face}, and its LED");
            }
            return touched;
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>The way the reader faces: away from the solid behind it; with none found, toward the middle of its room.</summary>
        private static Vector3 Facing(Transform box, Vector3 axis, float thick)
        {
            axis.y = 0f;
            axis.Normalize();
            foreach (Vector3 dir in new[] { axis, -axis })
            {
                RaycastHit[] hits = Physics.RaycastAll(box.position, -dir, thick * 0.5f + 0.1f, ~0, QueryTriggerInteraction.Ignore);
                if (hits.Any(h => h.collider.transform != box && h.collider.GetComponentInParent<LockedDoor>() == null)) return dir;
            }
            Room room = box.GetComponentInParent<Room>(true);
            if (room != null && Vector3.Dot(room.Centre - box.position, axis) < 0f) axis = -axis;
            return axis;
        }

        // ── 4. The pickups are unlit ─────────────────────────────────

        /// <summary>
        /// Every material slot of every pickup (the model, a capsule's colour, a recorder's lamp, a note's paper) takes its unlit copy
        /// (Act1Logs.PickupMaterial): the texture and the colour at full value, no light or shadow on it. Screens and text stay.
        /// </summary>
        public static int UnlitPickups()
        {
            int n = 0;
            foreach (ItemPickup p in Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (Renderer r in p.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is TMPro.TMP_SubMesh || r.GetComponent<TMPro.TMP_Text>() != null) continue;
                    Material[] mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (!Lit(mats[i])) continue;
                        Material u = Act1Logs.PickupMaterial(mats[i]);
                        if (u == mats[i] && Lit(u)) continue;
                        mats[i] = u;
                        changed = true;
                        n++;
                    }
                    if (changed) { r.sharedMaterials = mats; EditorUtility.SetDirty(r); }
                }
            AssetDatabase.SaveAssets();
            return n;
        }

        /// <summary>A material the scene's light shades (not unlit, not a screen, not text).</summary>
        public static bool Lit(Material m) => m != null && m.shader != null && m.shader.name != ItemAssets.UnlitShaderName && !m.shader.name.StartsWith("TextMeshPro")
                                              && !m.name.ToLowerInvariant().Contains("screen");

        // ── The probe and the stills ─────────────────────────────────

        public static void Probe() => Probe("probe");

        /// <summary>The probe and the stills of the saved scene, as "after" (the "probe" stills are the state before the fixes).</summary>
        public static void After() => Probe("after");

        /// <summary>Every renderer in the Act1 scene near the round door of H5, with its path and bounds: it finds the struts.</summary>
        public static void ProbeRing()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            var sb = new StringBuilder();
            GameObject ring = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(t => t.gameObject).FirstOrDefault(g => g.name == "Round_Door_Ring");
            if (ring == null) { Debug.Log("[Act1HoldFixes] probe ring: no ring"); return; }
            Bounds near = ring.GetComponent<Renderer>().bounds;
            near.Expand(new Vector3(1.2f, 0.4f, 0.6f));
            sb.AppendLine($"ring {ring.GetComponent<Renderer>().bounds.min.ToString("F2")} {ring.GetComponent<Renderer>().bounds.max.ToString("F2")}");
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!near.Intersects(r.bounds)) continue;
                string path = r.name;
                for (Transform p = r.transform.parent; p != null; p = p.parent) path = p.name + "/" + path;
                string mat = r.sharedMaterial != null ? r.sharedMaterial.name : "-";
                sb.AppendLine($"{path}\t{(r.gameObject.activeInHierarchy ? "on" : "off")}\t{r.bounds.min.ToString("F2")}\t{r.bounds.max.ToString("F2")}\t{mat}");
            }
            File.WriteAllText(Path.Combine(StillsDir, "probe_ring.txt"), sb.ToString());
            Debug.Log("[Act1HoldFixes] probe ring written");
        }

        /// <summary>The shaders of the physics props (MovableProp, a lock target prop) and of the pickups in Act1: a count by shader, and examples.</summary>
        public static void ProbeShaders()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            var sb = new StringBuilder();
            void Count(string what, IEnumerable<Component> owners)
            {
                var by = new Dictionary<string, List<string>>();
                int n = 0;
                foreach (Component o in owners)
                {
                    n++;
                    foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true))
                        foreach (Material m in r.sharedMaterials)
                        {
                            string key = (m == null || m.shader == null ? "none" : m.shader.name) + (m != null && m.IsKeywordEnabled("_EMISSION") ? " +emission" : "") + (r.enabled ? "" : " (off)");
                            if (!by.TryGetValue(key, out List<string> list)) by[key] = list = new List<string>();
                            if (list.Count < 6) list.Add($"{o.name}/{r.name}:{(m != null ? m.name : "-")}");
                        }
                }
                sb.AppendLine($"{what}: {n}");
                foreach (var kv in by) sb.AppendLine($"  {kv.Key}: {kv.Value.Count}+ e.g. {string.Join(", ", kv.Value)}");
            }
            Count("MovableProp", Object.FindObjectsByType<MovableProp>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            Count("LockOn prop", Object.FindObjectsByType<GlorifiedBody.Combat.LockOnTargetable>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.IsProp));
            Count("ItemPickup", Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            Directory.CreateDirectory(StillsDir);
            File.WriteAllText(Path.Combine(StillsDir, "shaders.txt"), sb.ToString());
            Debug.Log("[Act1HoldFixes] shaders\n" + sb);
        }

        /// <summary>The places of the airlock's things and the readers (a text file), then the stills. Never saves.</summary>
        public static void Probe(string tag)
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            var sb = new StringBuilder();
            foreach (Room room in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.id == "H5"))
            {
                sb.AppendLine($"ROOM {room.id} pos {room.transform.position} rect {room.rect}");
                foreach (Transform t in room.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Sign_") || t.name.StartsWith("Card_Reader")))
                {
                    Bounds b = Shown(t);
                    sb.AppendLine($"  {t.name} scale {t.localScale.x:0.00} bounds min {b.min.ToString("F3")} max {b.max.ToString("F3")}");
                }
                foreach (LockedDoor d in room.GetComponentsInChildren<LockedDoor>(true))
                    sb.AppendLine($"  LOCKED {d.name} point {d.Point.ToString("F2")} range {d.range} priority {d.Priority} reader {(d.reader != null ? d.reader.name : "-")}");
            }
            foreach (ItemPickup p in Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (Renderer r in p.GetComponentsInChildren<Renderer>(true))
                    foreach (Material m in r.sharedMaterials)
                        if (Lit(m) && r.enabled)
                            sb.AppendLine($"  LIT {p.name}/{r.name}: {m.name} ({m.shader.name})");
            Directory.CreateDirectory(StillsDir);
            File.WriteAllText(Path.Combine(StillsDir, tag + ".txt"), sb.ToString());
            Debug.Log("[Act1HoldFixes] probe\n" + sb);
            Stills(tag);
        }

        /// <summary>The H5 cameras, the end wall, each sign and reader close, and three pickups.</summary>
        public static void Stills(string tag)
        {
            Room h5 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "H5");
            if (h5 == null) { Debug.LogError("[Act1HoldFixes] no H5"); return; }
            foreach (Transform gate in h5.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Gate_Lockdown"))) gate.gameObject.SetActive(true); // the SEALED sign shows
            Camera cam = new GameObject("Still_Camera").AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            void Shot(string n, int wpx = 1280, int hpx = 720) => GlorifiedBody.Automation.ShotRenderer.Render(cam, Path.Combine(StillsDir, $"{tag}_{n}.png"), wpx, hpx, useTargetTexture: true);
            foreach (FixedCamera fc in h5.GetComponentsInChildren<FixedCamera>(true))
            {
                cam.transform.SetPositionAndRotation(fc.transform.position, fc.transform.rotation);
                cam.fieldOfView = fc.fieldOfView;
                Shot(fc.name);
            }
            Transform door = h5.GetComponentsInChildren<LockedDoor>(true).FirstOrDefault(d => d.name == "Door_HT")?.transform;
            if (door != null)
            {
                Vector3 c = door.position + Vector3.up * 1.4f;
                cam.fieldOfView = 60f;
                foreach ((string n, Vector3 off) in new[] { ("end_wall", new Vector3(3.2f, 0.3f, 0f)), ("end_wall_left", new Vector3(2.6f, 0.2f, -1.6f)), ("end_wall_right", new Vector3(2.6f, 0.2f, 1.6f)) })
                {
                    cam.transform.position = c + off;
                    cam.transform.LookAt(c);
                    Shot(n);
                }
                // The door open: the signs ride the leaf into the wall (Bruno: "they disappear when it is unlocked right?").
                LockedDoor ld = door.GetComponent<LockedDoor>();
                if (ld != null && ld.leaf != null)
                {
                    ld.leaf.position += ld.openOffset;
                    Transform shutGate = ld.leaf.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == ShutGate);
                    if (shutGate != null) shutGate.gameObject.SetActive(false); // the flag is up: the gate hides the signs
                    foreach ((string n, Vector3 off) in new[] { ("open_end_wall", new Vector3(3.2f, 0.3f, 0f)), ("open_end_wall_right", new Vector3(2.6f, 0.2f, 1.6f)) })
                    {
                        cam.transform.position = c + off;
                        cam.transform.LookAt(c);
                        Shot(n);
                    }
                    ld.leaf.position -= ld.openOffset;
                    if (shutGate != null) shutGate.gameObject.SetActive(true);
                }
            }
            foreach (string n in new[] { "Sign_Card_Door", "Sign_Tube_Warning", "Sign_Sealed" })
            {
                Transform t = Find(h5, n);
                if (t == null) continue;
                Vector3 c = Shown(t).center;
                cam.fieldOfView = 50f;
                cam.transform.position = new Vector3(c.x + 1.4f, 1.6f, c.z + (c.z < 35.5f ? 0.5f : -0.5f));
                cam.transform.LookAt(c);
                Shot("close_" + n);
            }
            // The beacons: close, on (the lockdown); the end wall calm (the lockdown off: the beacons dark, no red light).
            foreach (string n in BeaconNames)
            {
                Transform b = Find(h5, n);
                if (b == null) continue;
                Vector3 c = Shown(b).center;
                cam.fieldOfView = 40f;
                cam.transform.position = c + new Vector3(1.3f, -0.35f, n.EndsWith("_S") ? 0.6f : -0.6f);
                cam.transform.LookAt(c);
                Shot("close_" + n + "_on");
            }
            Transform lockdown = h5.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Gate_Lockdown");
            if (lockdown != null && door != null)
            {
                lockdown.gameObject.SetActive(false);
                Vector3 c = door.position + Vector3.up * 1.4f;
                cam.fieldOfView = 60f;
                cam.transform.position = c + new Vector3(3.2f, 0.3f, 0f);
                cam.transform.LookAt(c);
                Shot("end_wall_calm");
                foreach (string n in BeaconNames)
                {
                    Transform b = Find(h5, n);
                    if (b == null) continue;
                    Vector3 bc = Shown(b).center;
                    cam.fieldOfView = 40f;
                    cam.transform.position = bc + new Vector3(1.3f, -0.35f, n.EndsWith("_S") ? 0.6f : -0.6f);
                    cam.transform.LookAt(bc);
                    Shot("close_" + n + "_off");
                }
                lockdown.gameObject.SetActive(true);
            }
            Transform gap = Find(h5, "Sign_Gap");
            if (gap != null)
            {
                Vector3 c = Shown(gap).center;
                cam.fieldOfView = 50f;
                cam.transform.position = c + new Vector3(1.6f, 1.5f, 0f);
                cam.transform.LookAt(c);
                Shot("close_Sign_Gap");
            }
            foreach (Transform model in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name.StartsWith("Card_Reader_")))
            {
                bool isModel = model.name.EndsWith(ReaderModelSuffix);
                if (!isModel && model.parent.Find(model.name + ReaderModelSuffix) != null) continue; // after the fix: the model, not the box
                if (model.name.EndsWith(ReaderLedSuffix)) continue;
                Bounds b = Shown(model);
                Vector3 f = isModel ? model.forward : -model.forward;
                cam.fieldOfView = 40f;
                cam.transform.position = b.center + f * 0.8f + Vector3.up * 0.15f + Vector3.Cross(Vector3.up, f) * 0.25f;
                cam.transform.LookAt(b.center);
                Shot("reader_" + model.name, 960, 540);
            }
            foreach (string n in new[] { "L20_Recorder", "L19_Dictaphone", "L2_Chart" })
            {
                ItemPickup p = Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x.name == n);
                if (p == null) continue;
                Bounds b = Shown(p.transform);
                cam.fieldOfView = 45f;
                cam.transform.position = b.center + new Vector3(0.5f, 0.6f, 0.5f);
                cam.transform.LookAt(b.center);
                Shot("pickup_" + n, 960, 540);
            }
            ItemPickup capsule = Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x.item != null && x.item.kind == ItemKind.Drug);
            if (capsule != null)
            {
                Bounds b = Shown(capsule.transform);
                cam.fieldOfView = 45f;
                cam.transform.position = b.center + new Vector3(0.4f, 0.5f, 0.4f);
                cam.transform.LookAt(b.center);
                Shot("pickup_capsule_" + capsule.name, 960, 540);
            }
            Object.DestroyImmediate(cam.gameObject);
            Debug.Log("[Act1HoldFixes] stills in " + StillsDir);
        }
    }
}
#endif
