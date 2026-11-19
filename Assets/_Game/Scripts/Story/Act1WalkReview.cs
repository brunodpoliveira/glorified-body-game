using System;
using System.IO;
using UnityEngine;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The review aids of the walk mode (Bruno, round 281: he walks the slice and writes his notes room by room): a label at
    /// the top right (round 286) with the room and the camera ("W9  Cam_W9_01"), and the Insert key, which saves the frame to
    /// ~/MEGA/glorified/renders/game/act1_slice/review/&lt;Id&gt;_&lt;camera&gt;_&lt;time&gt;.png and writes the room, the camera and her
    /// place to review/notes.log there. Act1WalkMode adds it; nothing else uses it.
    /// </summary>
    public sealed class Act1WalkReview : MonoBehaviour
    {
        public const KeyCode ShotKey = KeyCode.Insert;
        private GUIStyle style, shadow, small, smallShadow;
        private string lastSaved = "";
        private float savedAt = -10f;

        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MEGA", "glorified", "renders", "game", "act1_slice", "review");

        private static string RoomId => GlorifiedBody.Rooms.RoomTracker.CurrentId ?? "-";
        private static string CameraId => GlorifiedBody.Cameras.FixedCameraDirector.Instance != null && GlorifiedBody.Cameras.FixedCameraDirector.Instance.Current != null
            ? GlorifiedBody.Cameras.FixedCameraDirector.Instance.Current.cameraName : "-";

        private void Update()
        {
            if (Input.GetKeyDown(ShotKey)) Save();
        }

        /// <summary>Saves the frame and a line of notes: the time, the room, the camera, her place and her facing.</summary>
        public string Save()
        {
            Directory.CreateDirectory(Folder);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string file = Path.Combine(Folder, $"{RoomId}_{CameraId}_{stamp}.png");
            if (Application.isBatchMode) RenderTo(file); // a batch run has no screen: the camera renders to the file
            else ScreenCapture.CaptureScreenshot(file);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Vector3 p = lucy != null ? lucy.transform.position : Vector3.zero;
            float yaw = lucy != null ? lucy.transform.eulerAngles.y : 0f;
            string line = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3:0.00} {4:0.00} {5:0.00}\tyaw {6:0}\t{7}",
                stamp, RoomId, CameraId, p.x, p.y, p.z, yaw, Path.GetFileName(file));
            File.AppendAllText(Path.Combine(Folder, "notes.log"), line + Environment.NewLine);
            Debug.Log("[Act1Walk] review shot: " + line);
            lastSaved = Path.GetFileName(file);
            savedAt = Time.unscaledTime;
            return file;
        }

        private static void RenderTo(string file)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            var rt = new RenderTexture(1920, 1080, 24);
            RenderTexture old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            cam.targetTexture = old;
            RenderTexture.active = null;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Destroy(tex);
            rt.Release();
        }

        private void OnGUI()
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
                style.normal.textColor = Color.white;
                shadow = new GUIStyle(style);
                shadow.normal.textColor = Color.black;
            }
            // Round 286: the room and the camera at the top RIGHT (at the top left they covered the dev line "CAM ... LOCK ... IDLE",
            // and the map opens under that); the prompt at the bottom left, smaller.
            string text = $"{RoomId}  {CameraId}";
            GUI.Label(new Rect(Screen.width - 1214, 12, 1200, 30), text, shadow);
            GUI.Label(new Rect(Screen.width - 1216, 10, 1200, 30), text, style);
            if (small == null)
            {
                small = new GUIStyle(style) { fontSize = 13, fontStyle = FontStyle.Normal, alignment = TextAnchor.UpperLeft };
                smallShadow = new GUIStyle(small);
                smallShadow.normal.textColor = Color.black;
            }
            string prompt = Time.unscaledTime - savedAt < 2.5f ? $"saved {lastSaved}" : "[Insert] save the frame";
            GUI.Label(new Rect(13, Screen.height - 27, 1200, 22), prompt, smallShadow);
            GUI.Label(new Rect(12, Screen.height - 28, 1200, 22), prompt, small);
        }
    }
}
