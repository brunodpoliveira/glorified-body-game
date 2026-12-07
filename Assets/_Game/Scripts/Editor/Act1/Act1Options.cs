#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The options for the open placed-art items (Bruno, 2026-12-06: "gonna need to see the options for the other ones"). Each option
    /// changes the open Act1 scene, the fixed cameras of its room shoot it, and the change goes back. The scene is not saved.
    /// Writes runs/stills/options/&lt;item&gt;_&lt;option&gt;_&lt;camera&gt;.png and runs/stills/options/options.txt.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Options.Shoot
    /// </summary>
    public static class Act1Options
    {
        private sealed class Change
        {
            public readonly List<GameObject> made = new List<GameObject>();
            public readonly List<Renderer> off = new List<Renderer>();
            public readonly List<(Transform t, Vector3 p, Quaternion q, Vector3 s)> moved = new List<(Transform, Vector3, Quaternion, Vector3)>();
            public string note = "";

            public void Hide(Transform t)
            {
                if (t == null) return;
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; off.Add(r); }
            }

            public void Move(Transform t) => moved.Add((t, t.position, t.rotation, t.localScale));

            public void Undo()
            {
                foreach (GameObject g in made) if (g != null) Object.DestroyImmediate(g);
                foreach (Renderer r in off) if (r != null) r.enabled = true;
                foreach (var m in moved) { m.t.SetPositionAndRotation(m.p, m.q); m.t.localScale = m.s; }
            }
        }

        private static readonly List<string> log = new List<string>();

        public static void Shoot()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            string dir = Path.GetFullPath("runs/stills/options");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            log.Clear();

            // G12: the projector screen P15a (1.09 m wide) and the CANON slide (2.4 x 1.3 m on the west wall).
            Run(dir, "G12", "A_now", new[] { "Cam_G12_00", "Cam_G12_side" }, c => c.note = "the slide on the wall, no projector screen");
            Run(dir, "G12", "B_corner", new[] { "Cam_G12_00", "Cam_G12_side" }, c =>
            {
                Bounds s = Bound("G12", "Screen_Slide");
                c.made.Add(Place("projector_screen", "Opt_Screen", new Vector3(s.max.x + 0.55f, s.min.y - 1.1f, s.min.z - 0.95f), 90f, Vector3.one));
                c.note = "the P15a tripod screen at its true size in the corner beside the wall slide (dressing); the slide stays on the wall";
            });
            Run(dir, "G12", "C_slide_on_tripod", new[] { "Cam_G12_00", "Cam_G12_side" }, c =>
            {
                Transform slide = Find("G12", "Screen_Slide");
                Bounds s = Bound("G12", "Screen_Slide");
                GameObject screen = Place("projector_screen", "Opt_Screen_Big", new Vector3(s.max.x + 0.55f, s.min.y - 1.1f, s.center.z), 90f, new Vector3(2.25f, 1.45f, 1f));
                c.made.Add(screen);
                Bounds b = Act1Audit.Bounds(screen);
                c.Move(slide);
                // The slide plate rides the screen of the tripod: its middle at the top part of the stand.
                slide.position += new Vector3(b.max.x + 0.03f - s.min.x, b.max.y - 0.12f - s.max.y, 0f);
                c.note = "P15a scaled to the 2.4 m slide (x 2.25, y 1.45), in front of the west wall; the CANON slide on its screen";
            });

            // G17: the strapped wall of archive boxes (Archive_Boxes, a built wall 3.6 x 2.2 m: it burns, the cage is behind).
            Run(dir, "G17", "A_now", new[] { "Cam_G17_03", "Cam_G17_00" }, c => c.note = "the built box wall");
            Run(dir, "G17", "B_piles_in_front", new[] { "Cam_G17_03", "Cam_G17_00" }, c =>
            {
                Bounds w = Bound("G17", "Archive_Boxes");
                c.made.Add(Place("archive_boxes", "Opt_Pile_W", new Vector3(w.min.x + 0.75f, w.min.y, w.max.z + 0.55f), 0f, Vector3.one));
                c.made.Add(Place("archive_boxes", "Opt_Pile_E", new Vector3(w.max.x - 0.75f, w.min.y, w.max.z + 0.55f), 180f, Vector3.one));
                c.note = "the built wall stays; two P66a piles on their pallets on the floor in front of it, at its ends (overflow)";
            });
            Run(dir, "G17", "C_piles_for_wall", new[] { "Cam_G17_03", "Cam_G17_00" }, c =>
            {
                Bounds w = Bound("G17", "Archive_Boxes");
                c.Hide(Find("G17", "Archive_Boxes"));
                for (int i = 0; i < 3; i++)
                    c.made.Add(Place("archive_boxes", "Opt_Pile_" + i, new Vector3(w.min.x + 0.62f + i * 1.18f, w.min.y, w.center.z), i * 90f, new Vector3(0.82f, 1f, 0.82f)));
                c.note = "LOOK ONLY: three P66a piles in place of the wall (0.85 m high: the cage behind shows, the burn puzzle needs the wall)";
            });

            // G16: the riser crates (1.12 m boxes of the gap puzzle) and the crate P1a (0.51 x 0.25 x 0.41 m).
            Run(dir, "G16", "A_now", new[] { "Cam_G16_00" }, c => c.note = "the built slatted crates, 1.12 m");
            Run(dir, "G16", "B_stacks", new[] { "Cam_G16_00" }, c =>
            {
                foreach (string n in new[] { "Riser_Crate_A", "Riser_Crate_B" })
                {
                    Bounds b = Bound("G16", n);
                    c.Hide(Find("G16", n));
                    // 2 along x, 3 along z, 4 high, each crate scaled a little to fill the 1.12 m block.
                    Vector3 k = new Vector3(b.size.x / (2f * 0.506f), b.size.y / (4f * 0.254f), b.size.z / (3f * 0.406f));
                    for (int ix = 0; ix < 2; ix++)
                        for (int iz = 0; iz < 3; iz++)
                            for (int iy = 0; iy < 4; iy++)
                                c.made.Add(Place("plastic_crate", $"Opt_{n}_{ix}{iz}{iy}", new Vector3(b.min.x + (ix + 0.5f) * b.size.x / 2f, b.min.y + iy * b.size.y / 4f, b.min.z + (iz + 0.5f) * b.size.z / 3f), 0f, k));
                }
                c.note = "each riser a block of 24 P1a crates (2 x 3 x 4), the same 1.12 m size and collider";
            });
            Run(dir, "G16", "C_one_big", new[] { "Cam_G16_00" }, c =>
            {
                foreach (string n in new[] { "Riser_Crate_A", "Riser_Crate_B" })
                {
                    Bounds b = Bound("G16", n);
                    c.Hide(Find("G16", n));
                    c.made.Add(Place("plastic_crate", "Opt_" + n, new Vector3(b.center.x, b.min.y, b.center.z), 0f, new Vector3(b.size.x / 0.506f, b.size.y / 0.254f, b.size.z / 0.406f)));
                }
                c.note = "one P1a crate stretched to the 1.12 m block (x 2.2, y 4.3, z 2.8)";
            });

            // G9b: the long desk of round 399 under the three PCs, and the plain desk P99d (1.4 x 0.6 m).
            Run(dir, "G9b", "A_now", new[] { "Cam_G9b_00" }, c => c.note = "the long desk built in round 399");
            Run(dir, "G9b", "B_two_desks", new[] { "Cam_G9b_00" }, c =>
            {
                Transform desk = Find("G9b", "R399_G9b_desk_Model");
                Bounds d = Bound("G9b", "R399_G9b_desk_Model");
                c.Hide(desk);
                for (int i = 0; i < 2; i++)
                    c.made.Add(Place("plain_desk", "Opt_Desk_" + i, new Vector3(d.center.x + (i - 0.5f) * 1.42f, d.min.y, d.max.z - 0.3f), 0f, Vector3.one));
                c.note = "two P99d desks side by side (2.84 m) in place of the long desk; the PCs stay at 0.75 m";
            });

            // The string of lights P52a (5.48 m): not placed. The tree with its eight bulbs is in W15.
            Run(dir, "W15", "A_now", new[] { "Cam_W15_00", "Cam_W15_01", "Cam_W15_add0" }, c => c.note = "no string of lights");
            Run(dir, "W15", "B_over_banner", new[] { "Cam_W15_00", "Cam_W15_01", "Cam_W15_add0" }, c =>
            {
                Bounds b = Bound("W15", "Sign_Banner");
                c.made.Add(Lit(Place("string_lights", "Opt_String", new Vector3(b.min.x - 0.08f, b.max.y + 0.04f, b.center.z), 90f, new Vector3(0.82f, 1f, 1f))));
                c.note = "on the east wall over the HAPPY BIRTHDAY GENE banner (4.5 m, scaled to the wall)";
            });
            Run(dir, "W15", "C_over_counter", new[] { "Cam_W15_00", "Cam_W15_01", "Cam_W15_add0" }, c =>
            {
                Bounds k = Bound("W15", "Counter");
                c.made.Add(Lit(Place("string_lights", "Opt_String", new Vector3(k.center.x, 2.35f, k.max.z - 0.02f), 0f, Vector3.one)));
                c.note = "along the north wall over the counter, at its true 5.5 m";
            });
            Run(dir, "G10", "A_now", new[] { "Cam_G10_01" }, c => c.note = "no string of lights");
            Run(dir, "G10", "B_over_menu", new[] { "Cam_G10_01" }, c =>
            {
                Bounds m = Bound("G10", "Sign_Menu");
                c.made.Add(Lit(Place("string_lights", "Opt_String", new Vector3(m.min.x - 0.06f, m.max.y + 0.18f, m.center.z), 90f, new Vector3(0.9f, 1f, 1f))));
                c.note = "in the cafeteria G10, on the east wall over TONIGHT: SOUP. BREAD. TEA.";
            });

            // R1: the ice freezer (1.2 x 1.65 x 0.84 m), not placed: the shop is full.
            Run(dir, "R1", "A_now", new[] { "Cam_R1_01", "Cam_R1_add1" }, c => c.note = "two drinks fridges on the east wall, no ice freezer");
            Run(dir, "R1", "B_freezer_for_fridge2", new[] { "Cam_R1_01", "Cam_R1_add1" }, c =>
            {
                Transform f2 = Find("R1", "Drinks_Fridge_Model_2");
                Bounds b = Bound("R1", "Drinks_Fridge_Model_2");
                c.Hide(f2);
                c.made.Add(Place("ice_freezer", "Opt_Freezer", new Vector3(b.max.x - 0.44f, b.min.y, b.max.z - 0.62f), -90f, Vector3.one));
                c.note = "the ice freezer in place of the second fridge, its front to the shop";
            });

            File.WriteAllLines(Path.Combine(dir, "options.txt"), log);
            Debug.Log("[Act1Options] " + log.Count + " options in " + dir);
        }

        /// <summary>The renderers that are not in a room (GB_ROOM) but cross its space: path, material, bounds. To the log.
        /// Batch: GB_ROOM=G12 tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Options.Intruders</summary>
        /// <summary>A probe (2026-12-06): Act1.unity without the G16 crate models of round 596, to test the gap as before. The patch puts them back.</summary>
        public static void G16Without()
        {
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            int n = 0;
            foreach (string name in new[] { "Riser_Crate_A", "Riser_Crate_B" })
            {
                Transform crate = RoomOf("G16").GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
                if (crate == null) continue;
                Transform block = crate.Find("Crates_Model");
                if (block != null) { Object.DestroyImmediate(block.gameObject); n++; }
                foreach (Renderer x in crate.GetComponentsInChildren<Renderer>(true)) x.enabled = true;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Act1Options] G16 without the crate models: {n} blocks removed");
        }

        public static void Intruders()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room room = RoomOf(Environment.GetEnvironmentVariable("GB_ROOM") ?? "G12");
            Bounds box = new Bounds(room.Centre, Vector3.zero);
            foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true)) if (r.bounds.size.sqrMagnitude > 0f && r.name.StartsWith("Face_")) box.Encapsulate(r.bounds);
            box.Expand(-0.05f);
            foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true))
                Debug.Log($"[Act1Options] {fc.name} sees: {string.Join(",", fc.sees ?? new string[0])}");
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r.enabled || r.transform.IsChildOf(room.transform) || !r.bounds.Intersects(box)) continue;
                string path = r.name;
                for (Transform t = r.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                Debug.Log($"[Act1Options] in {room.id}: {path} | {string.Join("+", r.sharedMaterials.Where(m => m != null).Select(m => m.name))} | {r.bounds.min} {r.bounds.max}");
            }
        }

        private static void Run(string dir, string room, string option, string[] cams, Action<Change> apply)
        {
            var c = new Change();
            try
            {
                apply(c);
                foreach (string cam in cams)
                {
                    FixedCamera fc = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x.name == cam);
                    if (fc == null) { log.Add($"{room}\t{option}\t{cam}\tno camera"); continue; }
                    Shot(Path.Combine(dir, $"{room}_{option}_{cam}.png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView);
                }
                log.Add($"{room}\t{option}\t{c.note}\t" + string.Join(" ", c.made.Where(g => g != null).Select(g => g.name + " " + Size(g))));
            }
            catch (Exception e)
            {
                log.Add($"{room}\t{option}\tFAILED {e.Message}");
                Debug.LogWarning($"[Act1Options] {room} {option}: {e}");
            }
            finally { c.Undo(); }
        }

        private static Room RoomOf(string id) =>
            Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == id);

        private static Transform Find(string room, string name)
        {
            Transform t = RoomOf(room).GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
            if (t == null) throw new Exception($"no {name} in {room}");
            return t;
        }

        /// <summary>The world bounds of a thing: its renderers, else its colliders (a box whose renderer is off).</summary>
        private static Bounds Bound(string room, string name)
        {
            Transform t = Find(room, name);
            Collider col = t.GetComponent<Collider>();
            if (col != null) return col.bounds;
            return Act1Audit.Bounds(t.gameObject);
        }

        /// <summary>A stock prefab: its foot (the bottom middle of its bounds) at foot, turned by yaw, scaled.</summary>
        private static GameObject Place(string thing, string name, Vector3 foot, float yaw, Vector3 scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Act1Art.PropsFolder}/{thing}/PF_Shared_{thing}.prefab");
            if (prefab == null) throw new Exception("no prefab " + thing);
            var m = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            m.name = name;
            m.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            m.transform.localScale = scale;
            Bounds b = Act1Audit.Bounds(m);
            m.transform.position += new Vector3(foot.x - b.center.x, foot.y - b.min.y, foot.z - b.center.z);
            foreach (Collider col in m.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            return m;
        }

        /// <summary>The bulbs of the string P52a lit, as the tree's bulbs are in play (copies of its materials: the asset stays as it is).</summary>
        private static GameObject Lit(GameObject g)
        {
            var names = new List<string>();
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials.Select(m => m == null ? null : new Material(m)).ToArray();
                foreach (Material m in mats)
                {
                    if (m == null) continue;
                    Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                    // The wire is dark and grey; a bulb has a colour.
                    Color.RGBToHSV(c, out float h, out float sat, out float v);
                    if (sat < 0.25f) continue;
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.HSVToRGB(h, Mathf.Max(sat, 0.6f), 1f) * 3f);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    names.Add(m.name);
                }
                r.sharedMaterials = mats;
            }
            Debug.Log("[Act1Options] lit: " + string.Join(", ", names));
            return g;
        }

        private static string Size(GameObject g)
        {
            Bounds b = Act1Audit.Bounds(g);
            return $"{b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m at {b.center.x:0.00},{b.min.y:0.00},{b.center.z:0.00}";
        }

        private static void Shot(string file, Vector3 at, Quaternion rot, float fov, int w = 960, int h = 540)
        {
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
