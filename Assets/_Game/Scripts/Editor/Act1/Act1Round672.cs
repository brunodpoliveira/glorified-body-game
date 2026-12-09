#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Rendering;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Round 672 (Bruno, 2026-12-09, CANON: "Yes, go ahead"): three new ceilings from T52 N28 to N30, made with Nano Banana Pro. G4, the
    /// chapel: black granite coffers (chapel_ceiling); the light well over the altar is the one of round 399 (Act1Rooms399.G4: the white
    /// rim and the lit disc), with no lamp change (the light of the shaft stays OPEN, round 655). G9, the security office: dark slate tiles
    /// (ceiling_tile_dark). G9b, the comms closet: gunmetal perforated steel (server_ceiling). The other 16 stand-ins are the picks now
    /// (Act1Art.LookOf, the comments only).
    /// The build takes the ceilings from Act1Art.LookOf (Act1Art.Shell). Patch puts them on the saved scenes with no rebuild: the material
    /// and the tile size of [Surfaces]/Face_Ceiling of each room, as the build makes them. Safe to run again. The zone light, the lamps, the
    /// colliders and the camera sight do not change (the same renderer, a new material).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round672.Patch
    /// </summary>
    public static class Act1Round672
    {
        public static readonly string[] Rooms = { "G4", "G9", "G9b" };
        public static readonly string[] Things = { "chapel_ceiling", "ceiling_tile_dark", "server_ceiling" };

        public static void Patch()
        {
            AssetDatabase.Refresh();
            foreach (string thing in Things)
                if (SharedSurfaces.BuildOne(thing) == null)
                {
                    Debug.LogError($"[Act1Round672] no maps for {thing} in {SharedSurfaces.Folder} (tools/shared_surfaces.py copies them)");
                    if (Application.isBatchMode) EditorApplication.Exit(1);
                    return;
                }
            AssetDatabase.SaveAssets();
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var log = new List<string>();
                int n = Apply(log);
                Debug.Log($"[Act1Round672] {scene.name}: {n} ceilings\n  " + string.Join("\n  ", log));
                if (n == 0) continue;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>The ceilings of the rooms on the open scene, from Act1Art.LookOf. Returns the number of faces set.</summary>
        public static int Apply(List<string> log)
        {
            int n = 0;
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (string id in Rooms)
            {
                Room room = rooms.FirstOrDefault(r => r.id == id);
                if (room == null) { log.Add($"{id}: not in this scene"); continue; }
                Act1Art.Look look = Act1Art.LookOf(id);
                RoomFace face = room.GetComponentsInChildren<RoomFace>(true).FirstOrDefault(f => f.name == "Face_Ceiling" && f.transform.parent != null && f.transform.parent.name == "[Surfaces]");
                if (face == null) { log.Add($"{id}: no [Surfaces]/Face_Ceiling"); continue; }
                MeshRenderer renderer = face.GetComponent<MeshRenderer>();
                Material before = renderer.sharedMaterial;
                float tileBefore = face.tileMetres;
                Material m = Act1Art.Surface(look.Ceiling, id, look.CeilingTint == Color.white ? (Color?)null : look.CeilingTint);
                renderer.sharedMaterial = m;
                face.tileMetres = Act1Art.Tiles.TryGetValue(look.Ceiling, out float t) ? t : 2f;
                face.Build();
                EditorUtility.SetDirty(renderer);
                EditorUtility.SetDirty(face);
                log.Add($"{id}: Face_Ceiling {(before != null ? before.name : "none")} -> {m.name}, tile {tileBefore:0.##} -> {face.tileMetres:0.##} m, {face.width:0.##} x {face.height:0.##} m");
                n++;
            }
            return n;
        }

        // ── The proof: edit renders of the ceilings (NOT game cameras: every game camera of these rooms looks down) ──

        /// <summary>
        /// One or two edit renders a room from inside, the eye 1.5 m over the floor, looking up at the ceiling (the post-processing of the
        /// scene on; the RoomTint of the play mode is not in it). Nothing is saved. PNGs in GB_R672_DIR (default runs/stills/r672).
        /// Batch: GB_R672_DIR=... tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round672.Stills
        /// </summary>
        public static void Stills()
        {
            string dir = System.Environment.GetEnvironmentVariable("GB_R672_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("runs/stills/r672");
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int n = 0;
            foreach (string id in Rooms)
            {
                Room room = rooms.FirstOrDefault(r => r.id == id);
                RoomFace face = room == null ? null : room.GetComponentsInChildren<RoomFace>(true).FirstOrDefault(f => f.name == "Face_Ceiling" && f.transform.parent != null && f.transform.parent.name == "[Surfaces]");
                if (face == null) { Debug.LogWarning("[Act1Round672] no ceiling in " + id); continue; }
                var near = new HashSet<string> { id };
                if (room.neighbours != null) near.UnionWith(room.neighbours);
                var off = new List<Light>();
                foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    Room lr = l.GetComponentInParent<Room>(true);
                    if (lr != null && !near.Contains(lr.id) && l.enabled) { l.enabled = false; off.Add(l); }
                }
                // The renderers of the other rooms off, as the room cull of the play mode (RoomTracker): the outside of another floor
                // stands in this room's place in the edit scene (the first renders showed snowy branches in G9).
                var hidden = new List<Renderer>();
                foreach (Renderer x in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    Room xr = x.GetComponentInParent<Room>(true);
                    if (x.enabled && (xr == null || !near.Contains(xr.id))) { x.enabled = false; hidden.Add(x); }
                }
                Vector3 c = face.transform.position;
                float y0 = room.BaseY, sx = face.width, sz = face.height;
                Vector3 floorC = new Vector3(c.x, y0, c.z);
                if (id == "G4")
                {
                    // The light well (Act1Rooms399.G4): the lit disc over the altar.
                    Renderer sky = room.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.StartsWith("R399_G4_sky"));
                    Vector3 well = sky != null ? sky.bounds.center : c;
                    Vector3 wellFloor = new Vector3(well.x, y0, well.z);
                    Shot(Path.Combine(dir, "G4_up_well.png"), wellFloor + new Vector3(-3.4f, 1.5f, -2.6f), well + Vector3.up * -0.6f, 74f); n++;
                    Shot(Path.Combine(dir, "G4_up_side.png"), wellFloor + new Vector3(3.2f, 1.5f, 2.4f), wellFloor + new Vector3(-2.2f, c.y - y0 - 0.4f, -1.6f), 74f); n++;
                }
                else
                {
                    Shot(Path.Combine(dir, id + "_up_a.png"), floorC + new Vector3(-0.3f * sx, 1.5f, -0.3f * sz), floorC + new Vector3(0.2f * sx, c.y - y0 + 0.4f, 0.2f * sz), 74f); n++;
                    Shot(Path.Combine(dir, id + "_up_b.png"), floorC + new Vector3(0.3f * sx, 1.5f, 0.3f * sz), floorC + new Vector3(-0.2f * sx, c.y - y0 + 0.4f, -0.2f * sz), 74f); n++;
                }
                foreach (Light l in off) l.enabled = true;
                foreach (Renderer x in hidden) x.enabled = true;
            }
            Debug.Log($"[Act1Round672] {n} edit renders in {dir}");
        }

        private static void Shot(string file, Vector3 eye, Vector3 at, float fov, int w = 1600, int h = 900)
        {
            var go = new GameObject("[Still]");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            cam.fieldOfView = fov; cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render(); // the first render warms the shaders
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
