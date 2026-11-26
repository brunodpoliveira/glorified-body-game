#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Characters;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// A quick look at the rooms of round 399 with no build of the level: the rooms alone in an unsaved scene, dressed, a still from every
    /// camera. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Rooms399Preview.Run -gbRooms G3,G4 (runs/stills/r399).
    /// </summary>
    public static class Act1Rooms399Preview
    {
        public static void Run()
        {
            string want = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbRooms", "G3,G4,G9b,G13b,G18,H6");
            var ids = new HashSet<string>(want.Split(','));
            string dir = Path.GetFullPath("runs/stills/r399");
            Directory.CreateDirectory(dir);
            GlorifiedBody.Editor.Destruction.BreakableAssets.EnsureAll();
            foreach (string id in ids)
            {
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                CharacterCatalog catalog = MenuLoopSetup.LoadCatalog();
                var world = new GameObject("[World]");
                world.AddComponent<RoomTracker>();
                DemoRoom.Lucy = MenuLoopSetup.EnsureLucy(catalog, Vector3.zero, 0f);
                DemoRoom.Lucy.SetActive(false);
                Act1Art.Begin();
                DemoRoom.Warp = null;
                DemoRoom.CameraInset = 0.35f;
                bool upper = id.StartsWith("H");
                List<RoomSpec> all = upper ? DemoWard.Rooms() : Act1World.LowerRooms();
                var keep = upper ? new HashSet<string> { "H6", "H7", "HT" } : new HashSet<string> { id };
                List<RoomSpec> specs = all.Where(s => keep.Contains(s.Id)).ToList();
                var ledger = new WallLedger(all);
                var rooms = new Dictionary<string, DemoRoom>();
                foreach (RoomSpec s in specs) rooms[s.Id] = DemoWorld.BuildOne(scene, world, s, catalog, ledger);
                foreach (DemoRoom r in rooms.Values) r.Root.SetActive(true);
                Physics.SyncTransforms();
                var dict = specs.ToDictionary(s => s.Id, s => s);
                Act1Art.DressRooms(rooms, dict);
                if (upper) { try { Act1Details.Build(rooms, all.ToDictionary(s => s.Id, s => s)); } catch (System.Exception e) { Debug.LogWarning("[R399] details: " + e.Message); } Act1Rooms399.Upper(rooms); }
                else
                {
                    try { Act1Lower.Build(rooms, dict); } catch (System.Exception e) { Debug.LogWarning("[R399] lower: " + e.Message); }
                    Act1Rooms399.Lower(rooms);
                    Act1Art.SolidProps(rooms);
                }
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Act1Art.Act1Ambient;
                var sh = new SphericalHarmonicsL2();
                sh.AddAmbientLight(Act1Art.Act1Ambient);
                RenderSettings.ambientProbe = sh;
                var cube = new Cubemap(16, TextureFormat.RGBAHalf, true);
                foreach (CubemapFace f in new[] { CubemapFace.NegativeX, CubemapFace.PositiveX, CubemapFace.NegativeY, CubemapFace.PositiveY, CubemapFace.NegativeZ, CubemapFace.PositiveZ })
                    cube.SetPixels(Enumerable.Repeat(f == CubemapFace.PositiveY ? Color.white * 0.35f : Color.white * 0.12f, 256).ToArray(), f);
                cube.Apply();
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = cube;
                foreach (ReflectionProbe p in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None)) p.enabled = false;
                if (rooms.TryGetValue(id, out DemoRoom mine))
                {
                    GlorifiedBody.Rendering.CameraBackdrop cb = mine.Root.GetComponentInChildren<GlorifiedBody.Rendering.CameraBackdrop>(true);
                    if (cb != null) cb.backdrop.SetActive(true);
                    foreach (FixedCamera fc in mine.Root.GetComponentsInChildren<FixedCamera>(true).OrderBy(c => c.name))
                        Shot(Path.Combine(dir, $"{id}_{fc.name}.png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView);
                    int tris = mine.Root.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh != null && m.GetComponent<Renderer>() != null && m.GetComponent<Renderer>().enabled).Sum(m => Enumerable.Range(0, m.sharedMesh.subMeshCount).Sum(k => (int)m.sharedMesh.GetIndexCount(k)) / 3);
                    Debug.Log($"[R399] {id}: {tris} triangles drawn, {mine.Root.GetComponentsInChildren<Light>().Count(l => l.enabled)} lights");
                }
                Object.DestroyImmediate(cube);
            }
        }

        private static void Shot(string path, Vector3 at, Quaternion turn, float fov)
        {
            var go = new GameObject("Shot");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(at, turn);
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.1f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            for (int i = 0; i < 3; i++) cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
        }
    }
}
#endif
