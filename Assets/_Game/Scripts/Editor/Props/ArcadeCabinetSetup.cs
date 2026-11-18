using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Video;
using GlorifiedBody.Interaction;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// Builds PF_Machina_cabinet: the stock cabinet P84a (PF_Shared_arcade_machine, nested, so a new stock import reaches
    /// it), a face on its CRT that shows the attract loop (T56 take B, RULINGS round 273), and ArcadeCabinet (Interact shows
    /// the attract mode full screen). The level builder places the prefab and turns it: nothing else to wire.
    /// The CRT is found on the mesh by its UVs: the triangles whose three corners sit on the bright part of the emission map
    /// (the screen island). So the face follows the model if the stock import changes its scale or pivot.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.ArcadeCabinetSetup.Build
    /// </summary>
    public static class ArcadeCabinetSetup
    {
        public const string CabinetPath = "Assets/_Game/Art/Shared/Props/arcade_machine/PF_Shared_arcade_machine.prefab";
        public const string ClipPath = "Assets/_Game/Screens/machina_attract.webm";
        public const string PrefabFolder = "Assets/_Game/Prefabs/Props";
        public const string PrefabPath = PrefabFolder + "/PF_Machina_cabinet.prefab";
        public const string FaceName = "ScreenFace", PointName = "InteractPoint";
        // The CRT is the one bright part of the emission map (the pale screen island). The red lamps stay under the bar.
        public const string EmissionPath = "Assets/_Game/Art/Shared/Props/arcade_machine/T_Shared_arcade_machine_Emission.png";
        private const float Bright = 0.6f;
        private const float Inset = 0.94f;   // the face stays inside the curved bezel
        private const float Lift = 0.003f;   // metres in front of the most forward point of the CRT

        [MenuItem("GlorifiedBody/Props/Build the Machina Ex Deus cabinet (attract mode)", priority = 220)]
        public static void Build()
        {
            var cabinet = AssetDatabase.LoadAssetAtPath<GameObject>(CabinetPath);
            var clip = AssetDatabase.LoadAssetAtPath<VideoClip>(ClipPath);
            if (cabinet == null) { Debug.LogError($"[ArcadeCabinetSetup] no cabinet at {CabinetPath}: run tools/props_stock.sh"); return; }
            if (clip == null) { Debug.LogError($"[ArcadeCabinetSetup] no clip at {ClipPath}"); return; }
            Directory.CreateDirectory(PrefabFolder);
            AssetDatabase.Refresh();

            var root = new GameObject("PF_Machina_cabinet");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(cabinet);
            model.transform.SetParent(root.transform, false);
            var emission = new Texture2D(2, 2);
            emission.LoadImage(File.ReadAllBytes(EmissionPath)); // the file itself: the import stays unreadable
            bool found = FindScreen(root.transform, emission, out Vector3 centre, out Vector3 normal, out Vector3 up, out Vector2 size);
            Object.DestroyImmediate(emission);
            if (!found || size.x > 0.8f || size.y > 0.8f)
            {
                Object.DestroyImmediate(root);
                Debug.LogError($"[ArcadeCabinetSetup] no CRT on the mesh (found {found}, {size.x:0.000} x {size.y:0.000} m): check the emission map");
                return;
            }

            // The face: a 4:3 quad on the CRT. Unity's quad shows its front to -z, so -z looks out of the screen.
            float height = Mathf.Min(size.y, size.x * 3f / 4f) * Inset;
            var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name = FaceName;
            Object.DestroyImmediate(face.GetComponent<Collider>());
            face.transform.SetParent(root.transform, false);
            face.transform.localPosition = centre;
            face.transform.localRotation = Quaternion.LookRotation(-normal, up);
            face.transform.localScale = new Vector3(height * 4f / 3f, height, 1f);
            var faceRenderer = face.GetComponent<MeshRenderer>();
            faceRenderer.sharedMaterial = ItemAssets.UnlitMaterial("machina_screen_off", new Color(0.02f, 0.03f, 0.03f));
            faceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            faceRenderer.receiveShadows = false;

            // The reach is measured on the floor plane to this point: the front of the cabinet, under the screen.
            Vector3 outward = Vector3.ProjectOnPlane(normal, Vector3.up).normalized;
            var point = new GameObject(PointName).transform;
            point.SetParent(root.transform, false);
            point.localPosition = new Vector3(centre.x, 1f, centre.z) + outward * 0.15f;

            var arcade = root.AddComponent<ArcadeCabinet>();
            arcade.clip = clip;
            arcade.face = faceRenderer;
            arcade.point = point;
            arcade.range = 1.3f;
            // Her words (RULINGS round 275, RFab takes in ~/MEGA/glorified/dialogue/takes/p84a_machina_ex_deus_*): the
            // comment on the game after view 1 (take 3), the quarters after view 2 (take 2, #2), nothing after a later view.
            arcade.afterViews = new[]
            {
                "This is late nineties, four players on a ruined street, three waves of robots out of the one doorway, and one of your fighters is a nun named Julia, which I respect more than I should. The edges are too clean, though, cleaner than any board of that decade could draw, so this is probably a little computer running RetroArch, not the original. I'd still play it.",
                "Of course it takes quarters, and of course I don't have a single one on me.",
            };
            // Beat 3 (take 4): she asks the attendant across the shop for free play. The room sets arcade.counter (R1: the
            // attendant). Before cutscene 11 only.
            arcade.askCounter = new[]
            {
                new ArcadeCabinet.Line { speaker = "LUCY", text = "Any chance you could set this one to free play? There's usually a little switch inside, behind the coin door." },
                new ArcadeCabinet.Line { speaker = "ATTENDANT", text = "Oh, uh, I honestly wouldn't know where to start with that, ma'am. My cousin set it up, he's the one who knows all the, I just run the register." },
                new ArcadeCabinet.Line { speaker = "LUCY", text = "Well, he picked a good one." },
                new ArcadeCabinet.Line { speaker = "ATTENDANT", text = "I'll tell him you said so." },
            };

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[ArcadeCabinetSetup] built {PrefabPath}: the face {height * 4f / 3f:0.000} x {height:0.000} m at {centre} facing {normal} (screen box {size.x:0.000} x {size.y:0.000} m), the clip {clip.name} {clip.length:0.0} s. {(saved != null ? "saved" : "NOT SAVED")}");
        }

        /// <summary>The CRT of the cabinet, in the space of root: its centre (lifted in front of the glass), its outward
        /// normal, its up direction, and its width and height on the glass plane.</summary>
        public static bool FindScreen(Transform root, Texture2D emission, out Vector3 centre, out Vector3 normal, out Vector3 up, out Vector2 size)
        {
            var points = new List<Vector3>();
            normal = Vector3.zero;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null) continue;
                Matrix4x4 toRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                Vector3[] vertices = mesh.vertices;
                Vector3[] normals = mesh.normals;
                Vector2[] uv = mesh.uv;
                if (uv.Length != vertices.Length) continue;
                int[] tris = mesh.triangles;
                for (int t = 0; t < tris.Length; t += 3)
                {
                    bool inside = true;
                    for (int k = 0; k < 3; k++)
                    {
                        Color c = emission.GetPixelBilinear(uv[tris[t + k]].x, uv[tris[t + k]].y);
                        inside &= Mathf.Min(c.r, c.g) > Bright;
                    }
                    if (!inside) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int i = tris[t + k];
                        points.Add(toRoot.MultiplyPoint3x4(vertices[i]));
                        if (normals.Length == vertices.Length) normal += toRoot.MultiplyVector(normals[i]);
                    }
                }
            }
            centre = Vector3.zero; up = Vector3.up; size = Vector2.zero;
            if (points.Count < 3 || normal.sqrMagnitude < 1e-8f) return false;
            normal.Normalize();
            up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
            Vector3 right = Vector3.Cross(up, normal).normalized;
            Vector3 origin = points[0];
            float minR = float.MaxValue, maxR = float.MinValue, minU = float.MaxValue, maxU = float.MinValue, maxN = float.MinValue;
            foreach (Vector3 p in points)
            {
                Vector3 d = p - origin;
                float r = Vector3.Dot(d, right), u = Vector3.Dot(d, up), n = Vector3.Dot(d, normal);
                minR = Mathf.Min(minR, r); maxR = Mathf.Max(maxR, r);
                minU = Mathf.Min(minU, u); maxU = Mathf.Max(maxU, u);
                maxN = Mathf.Max(maxN, n);
            }
            centre = origin + right * ((minR + maxR) * 0.5f) + up * ((minU + maxU) * 0.5f) + normal * (maxN + Lift);
            size = new Vector2(maxR - minR, maxU - minU);
            return true;
        }
    }
}
