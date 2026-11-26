#if UNITY_EDITOR
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rooms;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Stills of the tube of the Hold (round 401): its three cameras with the tube out, two views of the hall as the references frame it
    /// (the tube out, the tube folded). The scene is not saved. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1TubeStills.Run
    /// </summary>
    public static class Act1TubeStills
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string dir = Path.GetFullPath("runs/stills/tube");
            Directory.CreateDirectory(dir);
            Room ht = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == "HT");
            Transform story = ht.transform.Find("[Story]");
            GameObject gate = story.Find("Gate_Tube").gameObject, folded = story.Find("Gate_Tube_Folded").gameObject;
            GameObject lucy = GameObject.FindGameObjectsWithTag("Player").FirstOrDefault();
            if (lucy != null) lucy.transform.position = new Vector3(ht.Centre.x, ht.BaseY + 0.02f, ht.Centre.z);
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                Room lr = l.GetComponentInParent<Room>(true);
                if (lr != null && lr.id != "HT" && !lr.id.StartsWith("H")) l.enabled = false;
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(GlorifiedBody.Story.Act1WalkMode.Ambient);
            RenderSettings.ambientProbe = sh;
            Vector3 c = ht.Centre;
            gate.SetActive(true);
            folded.SetActive(false);
            foreach (FixedCamera fc in ht.GetComponentsInChildren<FixedCamera>(true))
                Shot(dir, "out_" + fc.name, fc.transform.position, fc.transform.rotation, fc.fieldOfView);
            Vector3 eye = c + new Vector3(-3f, 3.2f, 11f), eye2 = c + new Vector3(2f, 1.2f, 7.5f);
            Shot(dir, "out_hall", eye, Quaternion.LookRotation(c + new Vector3(3f, 1f, 0f) - eye), 55f);
            Shot(dir, "out_near", eye2, Quaternion.LookRotation(c + Vector3.up * 1.2f - eye2), 60f);
            gate.SetActive(false);
            folded.SetActive(true);
            Shot(dir, "in_hall", eye, Quaternion.LookRotation(c + new Vector3(3f, 1f, 0f) - eye), 55f);
            Debug.Log("[Act1TubeStills] stills in " + dir);
        }

        private static void Shot(string dir, string name, Vector3 at, Quaternion turn, float fov)
        {
            var go = new GameObject("[Still]");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(at, turn);
            cam.fieldOfView = fov;
            cam.nearClipPlane = FixedCamera.NearClip;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
        }
    }
}
#endif
