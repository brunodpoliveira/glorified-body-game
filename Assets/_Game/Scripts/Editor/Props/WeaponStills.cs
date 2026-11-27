#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GlorifiedBody.Editor.Props
{
    /// <summary>
    /// The check stills of one stock weapon (round 481, the grenade launcher atlas): PF_Weapon_&lt;thing&gt; in an empty scene,
    /// a key light and a fill, the same seven views each time, 1200 x 700, to OUT/&lt;thing&gt;_&lt;view&gt;.png. Run it before and after a
    /// change of the model or the maps, then compare the pairs. It also writes OUT/&lt;thing&gt;_stills.tsv: the renderer, the
    /// materials, the textures with their sizes, and the hold points of the prefab (root space, metres).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Props.WeaponStills.Run -gbWeapon grenade_launcher -gbOut /abs/dir
    /// </summary>
    public static class WeaponStills
    {
        public static void Run()
        {
            string thing = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbWeapon", "grenade_launcher");
            string dir = Path.GetFullPath(GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbOut", "runs/weapon_stills"));
            Directory.CreateDirectory(dir);
            GameObject prefab = StockWeapons.Load(thing);
            if (prefab == null) throw new FileNotFoundException("no weapon prefab", StockWeapons.PrefabPath(thing));

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.30f, 0.30f, 0.32f);
            var key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.4f;
            key.shadows = LightShadows.Hard;
            key.transform.rotation = Quaternion.Euler(45f, 120f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.45f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(20f, -70f, 0f);

            GameObject gun = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            gun.transform.SetPositionAndRotation(Vector3.up, Quaternion.identity);
            Renderer[] renderers = gun.GetComponentsInChildren<Renderer>();
            Bounds b = renderers.Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
            float len = Mathf.Max(b.size.x, b.size.y, b.size.z);
            Vector3 c0 = b.center;

            // The views: the name, the eye direction from the centre, the distance in gun lengths, the look point, the field of view.
            var views = new List<(string name, Vector3 dir, float dist, Vector3 look, float fov)>
            {
                ("right", Vector3.right, 1.6f, c0, 35f),
                ("left", Vector3.left, 1.6f, c0, 35f),
                ("q34_front", new Vector3(0.8f, 0.45f, 1f), 1.5f, c0, 35f),
                ("q34_back", new Vector3(-0.8f, 0.55f, -1f), 1.5f, c0, 35f),
                ("top", new Vector3(0.05f, 1f, 0.02f), 1.6f, c0, 35f),
                ("close_receiver", new Vector3(1f, 0.25f, 0.15f), 0.55f, gun.transform.position + gun.transform.forward * 0.05f, 30f),
                ("game_distance", new Vector3(0.6f, 0.5f, 0.6f), 5.5f, c0, 40f),
            };
            foreach (var v in views)
            {
                Vector3 eye = v.look + v.dir.normalized * (len * v.dist);
                Shot(Path.Combine(dir, $"{thing}_{v.name}.png"), eye, Quaternion.LookRotation(v.look - eye), v.fov, 1200, 700);
            }

            var sb = new StringBuilder("kind\tname\tvalue\n");
            var textures = new HashSet<Texture>();
            foreach (Renderer r in renderers)
            {
                Mesh mesh = r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
                sb.Append($"renderer\t{r.name}\t{(mesh != null ? $"{mesh.name} {mesh.vertexCount} verts {mesh.triangles.Length / 3} tris {mesh.subMeshCount} submeshes" : "-")}\n");
                foreach (Material m in r.sharedMaterials)
                {
                    sb.Append($"material\t{(m != null ? m.name : "none")}\t{(m != null ? AssetDatabase.GetAssetPath(m) : "-")}\n");
                    if (m == null) continue;
                    foreach (string p in m.GetTexturePropertyNames())
                    {
                        Texture t = m.GetTexture(p);
                        if (t != null) textures.Add(t);
                    }
                }
            }
            foreach (Texture t in textures)
                sb.Append($"texture\t{t.name}\t{t.width}x{t.height} {(t is Texture2D t2 ? t2.format.ToString() : "-")}\n");
            foreach (Transform child in gun.transform)
                if (child.name != "model")
                    sb.Append(string.Format(CultureInfo.InvariantCulture, "point\t{0}\t{1:0.0000} {2:0.0000} {3:0.0000}\n", child.name, child.localPosition.x, child.localPosition.y, child.localPosition.z));
            sb.Append(string.Format(CultureInfo.InvariantCulture, "bounds\tsize\t{0:0.0000} {1:0.0000} {2:0.0000}\n", b.size.x, b.size.y, b.size.z));
            File.WriteAllText(Path.Combine(dir, $"{thing}_stills.tsv"), sb.ToString());
            Object.DestroyImmediate(gun);
            Debug.Log($"[WeaponStills] {thing}: {views.Count} views, {textures.Count} textures, in {dir}");
        }

        private static void Shot(string file, Vector3 at, Quaternion rot, float fov, int w, int h)
        {
            var go = new GameObject("[Still]");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(at, rot);
            cam.fieldOfView = fov; cam.nearClipPlane = 0.02f; cam.farClipPlane = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.16f, 0.16f, 0.17f);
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
