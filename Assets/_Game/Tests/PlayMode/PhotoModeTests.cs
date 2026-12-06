#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rendering;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The photo mode of the store shots (RULINGS round 578, PhotoMode) in the training room: the time stops, no game key passes, the pause
    /// waits, the camera flies free with the highest settings, the save is a supersampled PNG of the asked size, and the stop puts back the
    /// time, the game camera, the URP asset, the quality settings and the camera sight. Batch: tools/unity.sh test playmode PhotoModeTests.
    /// </summary>
    public class PhotoModeTests
    {
        private string dir;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            dir = Path.Combine(Application.temporaryCachePath, "gb_photo_tests");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying, 60f);
            yield return new WaitForSeconds(0.5f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (PhotoMode.Active) PhotoMode.Exit();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator ThePhotoMode_StopsTheTime_FreesTheCamera_SavesASupersampledFrame_AndPutsAllBack()
        {
            Assert.IsNotNull(PhotoMode.Instance, "the editor makes the photo mode (GameBuild.Dev)");
            Camera cam = Camera.main;
            FixedCameraDirector director = FixedCameraDirector.Instance;
            Assert.IsNotNull(cam, "the main camera");
            Assert.IsNotNull(director, "the camera director of the room");
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Assert.IsNotNull(asset, "the URP asset");
            float scale0 = asset.renderScale;
            int main0 = asset.mainLightShadowmapResolution, atlas0 = asset.additionalLightsShadowmapResolution, mip0 = QualitySettings.globalTextureMipmapLimit;
            float lod0 = QualitySettings.lodBias;
            bool sight0 = CameraSight.Enabled;
            Vector3 cam0 = cam.transform.position;
            float fov0 = cam.fieldOfView;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");

            // A falling box: the proof that the world stops.
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.position = lucy.transform.position + lucy.transform.forward * 2f + Vector3.up * 2.5f;
            box.transform.localScale = Vector3.one * 0.3f;
            box.AddComponent<Rigidbody>();
            yield return new WaitForSeconds(0.2f);

            Assert.IsTrue(PhotoMode.Enter(), "the photo mode starts in play");
            Assert.IsTrue(PhotoMode.Active);
            Assert.AreEqual(0f, Time.timeScale, "the time stops");
            Assert.IsFalse(director.enabled, "the fixed cameras let the camera go");
            Assert.IsFalse(CameraSight.Enabled, "no baked sight takes lamps or props away");
            Assert.AreEqual(1f, asset.renderScale, 1e-4f, "render scale 1");
            Assert.AreEqual(4096, asset.mainLightShadowmapResolution, "the 4096 sun map");
            Assert.AreEqual(4096, asset.additionalLightsShadowmapResolution, "the 4096 spot atlas (8192 does not fit the 2 GB card)");
            Assert.AreEqual(0, QualitySettings.globalTextureMipmapLimit, "full textures");
            Assert.IsFalse(GameManager.Instance.AllowsAction(InputManager.GameAction.Forward), "no game key passes");
            Assert.IsFalse(GameManager.Instance.AllowsAction(InputManager.GameAction.Dodge), "no game key passes");
            GameManager.Instance.Pause();
            Assert.IsFalse(GameManager.Instance.IsPaused, "no pause over the frozen frame");

            Vector3 box0 = box.transform.position;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 0.5f) yield return null;
            Assert.AreEqual(box0.y, box.transform.position.y, 1e-4f, "the box hangs in the air");

            Vector3 at = cam0 + Vector3.up * 0.4f, target = lucy.transform.position + Vector3.up * 1.2f;
            PhotoMode.SetCamera(at, target, 40f);
            yield return null;
            Assert.Less(Vector3.Distance(at, cam.transform.position), 1e-3f, "the camera stands where it was put");
            Assert.AreEqual(40f, cam.fieldOfView, 0.01f, "its lens");
            Assert.Greater(Vector3.Dot(cam.transform.forward, (target - at).normalized), 0.999f, "it looks at her");

            string file = Path.Combine(dir, "photo.png");
            Assert.IsTrue(PhotoMode.Capture(file, 640, 360, 2), "the save");
            Assert.IsTrue(File.Exists(file), "the file");
            var tex = new Texture2D(2, 2);
            Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(file)), "a PNG");
            Assert.AreEqual(640, tex.width, "the asked width");
            Assert.AreEqual(360, tex.height, "the asked height");
            Color32[] px = tex.GetPixels32();
            double sum = 0, sum2 = 0;
            foreach (Color32 c in px) { double l = (c.r + c.g + c.b) / 765.0; sum += l; sum2 += l * l; }
            double mean = sum / px.Length, spread = Math.Sqrt(Math.Max(0, sum2 / px.Length - mean * mean));
            Debug.Log($"[PhotoModeTests] {file}: mean {mean:0.000}, spread {spread:0.000}");
            Assert.Greater(mean, 0.02, "not a black frame");
            Assert.Greater(spread, 0.01, "not a flat frame");
            UnityEngine.Object.Destroy(tex);
            Assert.IsTrue(File.Exists(Path.Combine(dir, "shots.log")), "the pose goes to shots.log");
            // The cap of the render size: a 4K frame with 2 x 2 samples renders at 4K only (one sample), and still saves at 4K.
            string big = Path.Combine(dir, "big.png");
            LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex(@"\[PhotoMode\] saved .*big\.png \(3840 x 2160, 1x1 samples\)"));
            Assert.IsTrue(PhotoMode.Capture(big, 3840, 2160, 2), "the 4K save");
            StringAssert.Contains("photo.png", File.ReadAllText(Path.Combine(dir, "shots.log")));

            PhotoMode.Exit();
            yield return null;
            Assert.IsFalse(PhotoMode.Active);
            Assert.AreEqual(1f, Time.timeScale, "the time runs again");
            Assert.IsTrue(director.enabled, "the fixed cameras take the camera back");
            Assert.AreEqual(sight0, CameraSight.Enabled, "the sight as it was");
            Assert.AreEqual(scale0, asset.renderScale, 1e-4f, "the render scale back");
            Assert.AreEqual(main0, asset.mainLightShadowmapResolution, "the sun map back");
            Assert.AreEqual(atlas0, asset.additionalLightsShadowmapResolution, "the atlas back");
            Assert.AreEqual(mip0, QualitySettings.globalTextureMipmapLimit, "the textures back");
            Assert.AreEqual(lod0, QualitySettings.lodBias, 1e-4f, "the LOD bias back");
            Assert.IsTrue(GameManager.Instance.AllowsAction(InputManager.GameAction.Forward), "the keys pass again");
            Assert.IsNotNull(director.Current, "a game camera");
            Assert.Less(Vector3.Distance(director.Current.transform.position, cam.transform.position), 1e-3f, "the camera at the game camera's place");
            Assert.AreEqual(director.Current.fieldOfView, cam.fieldOfView, 0.01f, "the game camera's lens");
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 0.5f) yield return null;
            Assert.Less(box.transform.position.y, box0.y - 0.05f, "the box falls again");
            UnityEngine.Object.Destroy(box);
            Debug.Log($"[PhotoModeTests] the camera before {cam0.ToString("F2")} lens {fov0:0.0}, after {cam.transform.position.ToString("F2")} lens {cam.fieldOfView:0.0}");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
