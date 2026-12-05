#if UNITY_INCLUDE_TESTS
using System;
using System.IO;
using UnityEngine;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The in-game stills of rounds 569 and 570 (the H7 flight, the G18 shutters, the W8 chair): a 960 x 540 frame of the game camera
    /// (the fixed camera she is under), or of a camera at a point. Only when GB_R569_STILLS=1, so a normal test run writes nothing.
    /// The folder: ~/MEGA/glorified/renders/game/act1_slice/round569 (renders, not the repo).
    /// </summary>
    internal static class Round569Stills
    {
        public static bool On => Environment.GetEnvironmentVariable("GB_R569_STILLS") == "1";

        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/act1_slice/round569");

        /// <summary>The frame of the game camera.</summary>
        public static void Game(string name)
        {
            if (!On || Camera.main == null) return;
            Write(Camera.main, name);
        }

        /// <summary>A frame from a camera at this point, looking at the target, with the game camera's settings.</summary>
        public static void From(Vector3 at, Vector3 target, string name, float fov = 55f)
        {
            if (!On) return;
            var obj = new GameObject("[R569Still]");
            Camera cam = obj.AddComponent<Camera>();
            if (Camera.main != null) cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.fieldOfView = fov;
            obj.transform.SetPositionAndRotation(at, Quaternion.LookRotation(target - at));
            Write(cam, name);
            UnityEngine.Object.Destroy(obj);
        }

        private static void Write(Camera cam, string name)
        {
            const int w = 960, h = 540;
            RenderTexture keep = cam.targetTexture;
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = keep;
            Directory.CreateDirectory(Folder);
            string file = Path.Combine(Folder, name + ".png");
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            rt.Release();
            Debug.Log("[Round569Stills] " + file);
        }
    }
}
#endif
