#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Cameras;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Automation;
using GlorifiedBody.Player;
using GlorifiedBody.Rendering;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The practice beach of a load (round 533). A save of the training room, then LOAD with the beach: the beach plays while the
    /// room loads (one camera, four walls, four dummies, her bars full, no pause), a dummy that dies comes back, her Blast reaches a
    /// dummy. Round 558: no READY and no key; when the load is done the game goes into the saved room by itself, with the save
    /// applied. PracticeBeach.Hold keeps her on the beach for the checks (a small room loads in about a second).
    /// Batch: tools/unity.sh test playmode PracticeBeachTests.
    /// </summary>
    public class PracticeBeachTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_practice_beach_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying, 15f);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Never leave the beach waiting: its level blocks every other scene load until it starts.
            PracticeBeach.Hold = false;
            if (LoadingScreen.Practicing || LoadingScreen.Busy)
                yield return WaitUntil(() => !LoadingScreen.Busy && !LoadingScreen.Practicing, 60f);
            SaveSystem.Folder = null;
        }

        [UnityTest]
        public IEnumerator Load_OpensTheBeach_ThePlayerPractises_TheKeyLeavesToTheSave()
        {
            SavePoint point = UnityEngine.Object.FindFirstObjectByType<SavePoint>();
            Assert.IsTrue(SaveSystem.SaveManual(1, point.SpotId), "saved in slot 1");
            int applied = SaveSystem.Applies;
            PracticeBeach.Hold = true; // the checks below need time on the beach
            Assert.IsTrue(SaveSystem.Load(1, practice: true), "the load starts");

            yield return WaitUntil(() => SceneManager.GetActiveScene().name == PracticeBeach.SceneName && GameManager.Instance.IsPlaying, 20f);
            Assert.AreEqual(PracticeBeach.SceneName, SceneManager.GetActiveScene().name, "the beach first");
            Assert.IsTrue(LoadingScreen.Practicing, "the level reads behind the beach");
            Assert.IsTrue(GameManager.Instance.IsPlaying, "she plays on the beach");
            yield return new WaitForSeconds(0.6f);

            // One camera, the walls, four dummies, her bars full, no pause.
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).Length, "one camera");
            BoxCollider[] walls = GameObject.Find("[Walls]").GetComponentsInChildren<BoxCollider>();
            Assert.AreEqual(4, walls.Length, "four walls");
            Assert.IsTrue(walls.All(w => w.gameObject.layer == LayerMask.NameToLayer("Ignore Raycast")), "no wall mark finds the unseen walls (round 541)");
            Assert.IsFalse(Physics.Raycast(new Vector3(0f, 1f, 0f), Vector3.forward, 20f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore),
                "a mark's ray toward the sea finds no wall");
            Health[] dummies = UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None).Where(h => h.name.StartsWith("Dummy_")).ToArray();
            Assert.AreEqual(4, dummies.Length, "four dummies");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Assert.AreEqual(Vector3.zero.x, lucy.transform.position.x, 0.5f, "she stands in the middle");
            GameManager.Instance.Pause();
            Assert.IsTrue(GameManager.Instance.IsPlaying, "no pause on the beach");

            // Her Blast reaches a dummy; a dummy that dies comes back.
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            powers.Select(PowerKind.Blast);
            Health b = dummies.First(h => h.name == "Dummy_B");
            float before = b.CurrentHealth;
            powers.FireAt(powers.Selected, 1f, b.GetComponent<LockOnTargetable>());
            yield return new WaitForSeconds(0.8f);
            Debug.Log($"[PracticeBeachTests] the Blast: Dummy_B {before:0} to {(b != null ? b.CurrentHealth : -1f):0}, result {powers.LastResult}");
            Assert.IsTrue(b == null || b.CurrentHealth < before || b.IsDead, "the Blast hurts the dummy");
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(PsychicStats.MaxNalcon, stats.Mk(PowerKind.Blast), 0.01f, "practice costs nothing: the bar is full again");

            // The sand takes prints (round 541): the standing feet, then her walk across the strip.
            Assert.AreEqual(1, DeformableGround.All.Count, "one print ground");
            Assert.Greater(DeformableGround.Prints, 0, "the feet print the sand");
            int printsBefore = DeformableGround.Prints;
            TankController tank = lucy.GetComponent<TankController>();
            tank.Teleport(new Vector3(-4.2f, 0.02f, -2.4f), 70f);
            yield return new WaitForSeconds(0.3f);
            var pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            var driver = new GameObject("[Pad]").AddComponent<PadDriver>();
            driver.pad = pad;
            pad.SetHeld(InputManager.GameAction.Forward, true);
            yield return new WaitForSeconds(2.6f);
            pad.SetHeld(InputManager.GameAction.Forward, false);
            yield return null;
            GameInput.ClearBotSource(pad);
            UnityEngine.Object.Destroy(driver.gameObject);
            Vector3 end = lucy.transform.position;
            int walked = DeformableGround.Prints - printsBefore;
            float deepest = 0f;
            DeformableGround ground = DeformableGround.All[0];
            for (float k = 0.1f; k <= 0.9f; k += 0.02f)
                for (float side = -0.25f; side <= 0.25f; side += 0.05f)
                {
                    Vector3 q = Vector3.Lerp(new Vector3(-4.2f, 0f, -2.4f), end, k) + Vector3.Cross(Vector3.up, (end - new Vector3(-4.2f, 0f, -2.4f)).normalized) * side;
                    deepest = Mathf.Min(deepest, ground.HeightAt(q));
                }
            Debug.Log($"[PracticeBeachTests] the walk: {Vector3.Distance(end, new Vector3(-4.2f, 0f, -2.4f)):0.0} m, {walked} prints, the deepest {deepest * 100f:0.0} cm");
            Assert.Greater(walked, 3, "her steps print the sand");
            Assert.Less(deepest, -0.1f, "a print sinks the sand deep (rounds 541 and 542: exaggerated)");
            // Her feet stand in the sand (round 543): her model sinks while her body stays on the floor.
            Transform model = lucy.transform.Find("Model");
            Assert.IsNotNull(model, "her model");
            Assert.Less(model.localPosition.y, -0.08f, "her model sinks into the sand");
            string shots = System.Environment.GetEnvironmentVariable("GB_TEST_SHOTS");
            if (!string.IsNullOrEmpty(shots))
            {
                yield return new WaitForSeconds(0.2f);
                GlorifiedBody.Automation.ShotRenderer.Render(Camera.main, Path.Combine(shots, "practice_beach_prints.png"));
                // A close look at her feet, low, as the reference.
                var close = new GameObject("[FeetCam]").AddComponent<Camera>();
                Vector3 feet = lucy.transform.position;
                close.transform.position = feet + new Vector3(0.9f, 0.45f, -1.3f);
                close.transform.LookAt(feet + Vector3.up * 0.3f);
                close.fieldOfView = 45f;
                close.clearFlags = CameraClearFlags.SolidColor;
                close.backgroundColor = RenderSettings.fogColor;
                GlorifiedBody.Automation.ShotRenderer.Render(close, Path.Combine(shots, "practice_beach_feet.png"));
                UnityEngine.Object.Destroy(close.gameObject);
            }

            int returns = PracticeDummy.Returns;
            Health a = UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None).First(h => h.name == "Dummy_A" && !h.IsDead);
            a.Kill();
            yield return new WaitForSeconds(PracticeDummy.BackAfter + 1f);
            Assert.GreaterOrEqual(PracticeDummy.Returns, returns + 1, "the dead dummy comes back (the Blast's dummy may come back too)");
            Assert.IsTrue(UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None).Any(h => h.name == "Dummy_A" && !h.IsDead), "a new Dummy_A stands");

            // The load ends under the beach (the share at 95 %: only the switch is left), then the game goes by itself into the saved
            // room, with the save. No key.
            yield return WaitUntil(() => PracticeBeach.Progress >= 0.95f, 60f);
            Assert.GreaterOrEqual(PracticeBeach.Progress, 0.95f, "the level loaded under the beach");
            Assert.AreEqual(PracticeBeach.SceneName, SceneManager.GetActiveScene().name, "the beach is still the active scene: the level waits, held");
            Scene held = SceneManager.GetSceneByName("TrainingRoom");
            Assert.IsTrue(held.isLoaded, "the room is loaded under the beach");
            Assert.IsTrue(held.GetRootGameObjects().All(r => !r.activeSelf), "its roots are held inactive (no Start, no second Lucy)");
            Assert.AreEqual(1, GameObject.FindGameObjectsWithTag("Player").Length, "one Lucy");
            PracticeBeach.Hold = false;
            float t0 = Time.realtimeSinceStartup;
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying && !LoadingScreen.Busy, 60f);
            Debug.Log($"[PracticeBeachTests] the switch by itself in {Time.realtimeSinceStartup - t0:0.00} s (black {LoadingScreen.LastSwitchMs:0} ms)");
            Assert.AreEqual("TrainingRoom", SceneManager.GetActiveScene().name, "the saved room");
            Assert.IsFalse(LoadingScreen.Practicing);
            Assert.IsFalse(SceneManager.GetSceneByName(PracticeBeach.SceneName).isLoaded, "the beach is gone");
            Assert.AreEqual(1, GameObject.FindGameObjectsWithTag("Player").Length, "one Lucy in the room");
            yield return WaitUntil(() => SaveSystem.Applies > applied, 5f);
            Assert.Greater(SaveSystem.Applies, applied, "the save applied in its room");
        }

        [UnityTest]
        public IEnumerator APrint_ShowsOnTheScreen_DarkerThanTheSandAround()
        {
            SavePoint point = UnityEngine.Object.FindFirstObjectByType<SavePoint>();
            Assert.IsTrue(SaveSystem.SaveManual(1, point.SpotId));
            PracticeBeach.Hold = true;
            Assert.IsTrue(SaveSystem.Load(1, practice: true));
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == PracticeBeach.SceneName && GameManager.Instance.IsPlaying, 20f);
            yield return new WaitForSeconds(0.5f);
            Camera cam = Camera.main;
            DeformableGround ground = DeformableGround.All[0];
            var filter = ground.GetComponent<MeshFilter>();
            var mr = ground.GetComponent<MeshRenderer>();
            Vector3 at = new Vector3(2.2f, 0f, -0.2f);
            float before = Brightness(cam, at);
            int uploads = DeformableGround.Uploads;
            for (int i = 0; i < 3; i++) DeformableGround.Press(at + new Vector3(0.12f * i, 0f, 0f), 0.5f, 0.35f, 0f, 1f);
            DeformableGround.Press(at, 2f, 2f, 0f, 1f); // a big print too, for the brightness
            yield return null;
            yield return null;
            float after = Brightness(cam, at);
            Vector3 local = ground.transform.InverseTransformPoint(at);
            Vector3[] mv = filter.sharedMesh.vertices;
            Color[] mc = filter.sharedMesh.colors;
            int near = 0;
            for (int i = 1; i < mv.Length; i++) if ((mv[i] - local).sqrMagnitude < (mv[near] - local).sqrMagnitude) near = i;
            Debug.Log($"[PracticeBeachTests] the mesh at the print: y {mv[near].y * 100f:0.0} cm, colour {mc[near]}, uploads {uploads} to {DeformableGround.Uploads}, " +
                $"static batch {mr.isPartOfStaticBatch}, mesh id {filter.sharedMesh.GetInstanceID()}");
            Debug.Log($"[PracticeBeachTests] a print on the screen: {before:0.000} to {after:0.000}; mesh {filter.sharedMesh?.name} ({filter.sharedMesh?.vertexCount} verts, " +
                $"colours {filter.sharedMesh?.colors?.Length}), the press {ground.HeightAt(at) * 100f:0.0} cm, shader {mr.sharedMaterial?.shader?.name}, enabled {mr.enabled}, visible {mr.isVisible}");
            Assert.Less(after, before * 0.85f, "the print shows darker than the sand around (round 542: pushed; black sand is near the floor of dark)");
        }

        /// <summary>The mean brightness of a 9 x 9 pixel patch of the camera's frame round a world point.</summary>
        private static float Brightness(Camera cam, Vector3 world)
        {
            var rt = RenderTexture.GetTemporary(640, 360, 24);
            RenderTexture keep = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = keep;
            Vector3 sp = cam.WorldToViewportPoint(world);
            var tex = new Texture2D(9, 9, TextureFormat.RGB24, false);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(sp.x * 640f - 4f, sp.y * 360f - 4f, 9f, 9f), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            float sum = 0f;
            foreach (Color c in tex.GetPixels()) sum += c.grayscale;
            UnityEngine.Object.Destroy(tex);
            return sum / 81f;
        }

        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
